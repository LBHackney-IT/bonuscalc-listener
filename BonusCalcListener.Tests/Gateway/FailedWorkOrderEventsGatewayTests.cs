using Amazon.Lambda.SQSEvents;
using BonusCalcListener.Domain;
using BonusCalcListener.Factories;
using BonusCalcListener.Gateway;
using BonusCalcListener.Infrastructure;
using BonusCalcListener.Tests.UseCase;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using NUnit.Framework;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;

namespace BonusCalcListener.Tests.Gateway
{
    public class FailedWorkOrderEventsGatewayTests : DatabaseTests
    {
        private const string WorkOrderId = "10003773";
        private const string OperativeId = "999999";

        private FailedWorkOrderEventsGateway _classUnderTest;

        [SetUp]
        public void Setup()
        {
            _classUnderTest = new FailedWorkOrderEventsGateway(BonusCalcContext);
        }

        [Test]
        public async Task RecordFailureAddsRecordIfNoneExists()
        {
            // Arrange
            var failure = Failure(FailedWorkOrderEventReason.OperativeNotFound);

            // Act
            await _classUnderTest.RecordFailure(failure);

            // Assert
            var result = (await GetSavedRecords()).Single();
            result.FailureReason.Should().Be(FailedWorkOrderEventReason.OperativeNotFound);
            result.EventId.Should().Be(failure.EventId);
            result.Status.Should().Be(FailedWorkOrderEventStatus.Pending);
            result.AttemptCount.Should().Be(1);
            JsonDocument.Parse(result.MessageBody).RootElement.GetProperty("id").GetGuid().Should().Be(failure.EventId);
        }

        [TestCase(2)]
        [TestCase(3)]
        public async Task RecordFailureIncrementsAttemptCountForEachRepeatedFailure(int failures)
        {
            // Act
            for (var i = 0; i < failures; i++)
            {
                await _classUnderTest.RecordFailure(Failure(FailedWorkOrderEventReason.OperativeNotFound));
            }

            // Assert
            var result = (await GetSavedRecords()).Single();
            result.AttemptCount.Should().Be(failures);
        }

        [Test]
        public async Task RecordFailureUpdatesExistingRecordWithLatestEvent()
        {
            // Arrange
            var firstFailure = Failure(FailedWorkOrderEventReason.OperativeNotFound);
            await _classUnderTest.RecordFailure(firstFailure);

            var secondFailure = Failure(FailedWorkOrderEventReason.TimesheetNotFound);

            // Act
            await _classUnderTest.RecordFailure(secondFailure);

            // Assert
            var result = (await GetSavedRecords()).Single();
            result.FailureReason.Should().Be(FailedWorkOrderEventReason.TimesheetNotFound);
            result.EventId.Should().Be(secondFailure.EventId);
            result.MessageBody.Should().Contain(secondFailure.EventId.ToString());
            result.FirstFailedAt.Should().BeCloseTo(firstFailure.FirstFailedAt, TimeSpan.FromMilliseconds(1));
            result.LastFailedAt.Should().BeCloseTo(secondFailure.LastFailedAt, TimeSpan.FromMilliseconds(1));
        }

        [TestCase(FailedWorkOrderEventStatus.Resolved)]
        [TestCase(FailedWorkOrderEventStatus.Dismissed)]
        public async Task RecordFailureReopensResolvedOrDismissedRecord(string status)
        {
            // Arrange
            await _classUnderTest.RecordFailure(Failure(FailedWorkOrderEventReason.OperativeNotFound));

            var existing = await BonusCalcContext.FailedWorkOrderEvents.SingleAsync();
            existing.Status = status;
            existing.ResolvedAt = DateTime.UtcNow;
            existing.ResolvedBy = "someone@hackney.gov.uk";
            await BonusCalcContext.SaveChangesAsync();

            // Act
            await _classUnderTest.RecordFailure(Failure(FailedWorkOrderEventReason.OperativeNotFound));

            // Assert
            var result = (await GetSavedRecords()).Single();
            result.Status.Should().Be(FailedWorkOrderEventStatus.Pending);
            result.ResolvedAt.Should().BeNull();
            result.ResolvedBy.Should().BeNull();
        }

        [Test]
        public async Task RecordFailureAddsSeparateRecordsForDifferentOperatives()
        {
            // Arrange
            var otherOperativeFailure = Failure(FailedWorkOrderEventReason.OperativeNotFound);
            otherOperativeFailure.OperativeId = "888888";

            // Act
            await _classUnderTest.RecordFailure(Failure(FailedWorkOrderEventReason.OperativeNotFound));
            await _classUnderTest.RecordFailure(otherOperativeFailure);

            // Assert
            (await GetSavedRecords()).Should().HaveCount(2);
        }

        [Test]
        public async Task ResolveFailureResolvesPendingFailure()
        {
            // Arrange
            await _classUnderTest.RecordFailure(Failure(FailedWorkOrderEventReason.TimesheetNotFound));

            // Act
            var resolved = await _classUnderTest.ResolveFailure(WorkOrderId, OperativeId);
            await BonusCalcContext.SaveChangesAsync();

            // Assert
            resolved.Should().BeTrue();

            var result = (await GetSavedRecords()).Single();
            result.Status.Should().Be(FailedWorkOrderEventStatus.Resolved);
            result.ResolvedAt.Should().BeCloseTo(DateTime.UtcNow, TimeSpan.FromMinutes(1));
            result.ResolvedBy.Should().Be(FailedWorkOrderEventsGateway.ResolvedByListener);
        }

        [Test]
        public async Task ResolveFailureReturnsFalseIfThereIsNoFailure()
        {
            // Act
            var resolved = await _classUnderTest.ResolveFailure(WorkOrderId, OperativeId);

            // Assert
            resolved.Should().BeFalse();
            (await GetSavedRecords()).Should().BeEmpty();
        }

        [TestCase(FailedWorkOrderEventStatus.Resolved)]
        [TestCase(FailedWorkOrderEventStatus.Dismissed)]
        public async Task ResolveFailureDoesNotChangeFailureThatIsNotPending(string status)
        {
            // Arrange
            await _classUnderTest.RecordFailure(Failure(FailedWorkOrderEventReason.TimesheetNotFound));

            var existing = await BonusCalcContext.FailedWorkOrderEvents.SingleAsync();
            existing.Status = status;
            existing.ResolvedAt = new DateTime(2026, 11, 1, 9, 0, 0, DateTimeKind.Utc);
            existing.ResolvedBy = "someone@hackney.gov.uk";
            await BonusCalcContext.SaveChangesAsync();

            // Act
            var resolved = await _classUnderTest.ResolveFailure(WorkOrderId, OperativeId);
            await BonusCalcContext.SaveChangesAsync();

            // Assert
            resolved.Should().BeFalse();

            var result = (await GetSavedRecords()).Single();
            result.Status.Should().Be(status);
            result.ResolvedBy.Should().Be("someone@hackney.gov.uk");
        }

        [Test]
        public async Task ResolveFailureDoesNotResolveFailureForAnotherOperative()
        {
            // Arrange
            await _classUnderTest.RecordFailure(Failure(FailedWorkOrderEventReason.TimesheetNotFound));

            // Act
            var resolved = await _classUnderTest.ResolveFailure(WorkOrderId, "888888");
            await BonusCalcContext.SaveChangesAsync();

            // Assert
            resolved.Should().BeFalse();
            (await GetSavedRecords()).Single().Status.Should().Be(FailedWorkOrderEventStatus.Pending);
        }

        private static FailedWorkOrderEvent Failure(string failureReason)
        {
            var message = BonusCalcTestDataFactory.ValidMessage();
            message.EventData.WorkOrderId = WorkOrderId;
            message.EventData.OperativePrn = OperativeId;

            var sqsMessage = new SQSEvent.SQSMessage
            {
                MessageId = Guid.NewGuid().ToString(),
                Body = JsonSerializer.Serialize(message, new JsonSerializerOptions { PropertyNamingPolicy = JsonNamingPolicy.CamelCase }),
                Attributes = new Dictionary<string, string> { { "MessageGroupId", "fake" } }
            };

            return message.ToFailedWorkOrderEvent(sqsMessage, failureReason, "Error message");
        }

        private async Task<List<FailedWorkOrderEvent>> GetSavedRecords()
        {
            return await BonusCalcContext.FailedWorkOrderEvents
                .AsNoTracking()
                .Where(f => f.WorkOrderId == WorkOrderId)
                .ToListAsync();
        }
    }
}
