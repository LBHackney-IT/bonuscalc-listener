using Amazon.Lambda.SQSEvents;
using BonusCalcListener.Boundary;
using BonusCalcListener.Domain;
using BonusCalcListener.Gateway;
using BonusCalcListener.Infrastructure;
using BonusCalcListener.Infrastructure.Exceptions;
using BonusCalcListener.UseCase;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using NUnit.Framework;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;

namespace BonusCalcListener.Tests.Integration
{
    /// <summary>
    /// Processes raw SQS messages through the use case with the real gateways, mapper and test database.
    /// Message bodies are deserialised the same way as in SqsFunction.
    /// </summary>
    public class ProcessWorkOrderEventIntegrationTests : DatabaseTests
    {
        private const string WorkOrderId = "10003773";
        private const string OperativeId = "123456"; // Seeded in DatabaseTests
        private const string TimesheetId = "123456/2021-11-08";

        // Tuesday of the week that has a timesheet for the operative
        private static readonly DateTime ClosedTimeWithTimesheet = new DateTime(2021, 11, 9, 12, 0, 0, DateTimeKind.Utc);

        // Tuesday of the week that has no timesheet for the operative
        private static readonly DateTime ClosedTimeWithoutTimesheet = new DateTime(2021, 11, 16, 12, 0, 0, DateTimeKind.Utc);

        private readonly JsonSerializerOptions _jsonOptions = JsonOptions.CreateJsonOptions();
        private UpdateExistingWorkOrderPayElementsUseCase _useCase;

        [SetUp]
        public async Task Setup()
        {
            await SeedWeeksAfterBonusSchemeStart();

            _useCase = new UpdateExistingWorkOrderPayElementsUseCase(
                new TimesheetGateway(BonusCalcContext, NullLogger<TimesheetGateway>.Instance),
                new PayElementMapper(),
                new DbSaver(BonusCalcContext),
                NullLogger<UpdateExistingWorkOrderPayElementsUseCase>.Instance,
                new OperativesGateway(BonusCalcContext, NullLogger<OperativesGateway>.Instance),
                new ProcessedWorkOrdersGateway(BonusCalcContext),
                new FailedWorkOrderEventsGateway(BonusCalcContext));
        }

        [Test]
        public async Task CompletedWorkOrderAddsPayElementAndRecordsProcessedEvent()
        {
            // Arrange
            var sqsMessage = SqsMessage(EventBody(eventId: Guid.NewGuid(), operativePrn: OperativeId, closedTime: ClosedTimeWithTimesheet));

            // Act
            await Process(sqsMessage);

            // Assert
            var payElement = await BonusCalcContext.PayElements.AsNoTracking().SingleAsync(pe => pe.WorkOrder == WorkOrderId);
            payElement.TimesheetId.Should().Be(TimesheetId);
            payElement.PayElementTypeId.Should().Be(PayElementTypeIds.Reactive);
            payElement.Value.Should().Be(50); // 100 SMV x 50%
            payElement.Tuesday.Should().Be(payElement.Duration);

            var processed = await BonusCalcContext.ProcessedWorkOrders.AsNoTracking().SingleAsync();
            processed.WorkOrderId.Should().Be(WorkOrderId);
            processed.OperativeId.Should().Be(OperativeId);

            (await BonusCalcContext.FailedWorkOrderEvents.AsNoTracking().ToListAsync()).Should().BeEmpty();
        }

        [Test]
        public async Task CancelledWorkOrderRemovesPayElementAddedByEarlierEvent()
        {
            // Arrange
            var eventTime = DateTime.UtcNow;
            await Process(SqsMessage(EventBody(Guid.NewGuid(), OperativeId, ClosedTimeWithTimesheet, eventTime: eventTime)));

            var cancelledEventId = Guid.NewGuid();
            var cancelled = SqsMessage(EventBody(cancelledEventId, OperativeId, ClosedTimeWithTimesheet,
                statusCode: RepairsStatusCodes.Cancelled, eventTime: eventTime.AddMinutes(5)));

            // Act
            await Process(cancelled);

            // Assert
            (await BonusCalcContext.PayElements.AsNoTracking().Where(pe => pe.WorkOrder == WorkOrderId).ToListAsync()).Should().BeEmpty();

            var processed = await BonusCalcContext.ProcessedWorkOrders.AsNoTracking().SingleAsync();
            processed.LastEventId.Should().Be(cancelledEventId);
        }

        [Test]
        public async Task MissingWorkOrderIdThrowsAndSavesNothing()
        {
            // Arrange
            var sqsMessage = SqsMessage(EventBody(Guid.NewGuid(), OperativeId, ClosedTimeWithTimesheet, workOrderId: null));

            // Act
            Func<Task> act = () => Process(sqsMessage);

            // Assert
            await act.Should().ThrowAsync<MissingWorkOrderIdException>();

            (await BonusCalcContext.PayElements.AsNoTracking().ToListAsync()).Should().BeEmpty();
            (await BonusCalcContext.ProcessedWorkOrders.AsNoTracking().ToListAsync()).Should().BeEmpty();
            (await BonusCalcContext.FailedWorkOrderEvents.AsNoTracking().ToListAsync()).Should().BeEmpty();
        }

        [Test]
        public async Task UnknownOperativeRecordsFailureWithMessageForReplay()
        {
            // Arrange
            var eventId = Guid.NewGuid();
            var sqsMessage = SqsMessage(EventBody(eventId, operativePrn: "999999", closedTime: ClosedTimeWithTimesheet));

            // Act
            await Process(sqsMessage);

            // Assert
            var failure = await BonusCalcContext.FailedWorkOrderEvents.AsNoTracking().SingleAsync();
            failure.WorkOrderId.Should().Be(WorkOrderId);
            failure.OperativeId.Should().Be("999999");
            failure.FailureReason.Should().Be(FailedWorkOrderEventReason.OperativeNotFound);
            failure.Status.Should().Be(FailedWorkOrderEventStatus.Pending);
            failure.EventId.Should().Be(eventId);
            failure.SqsMessageId.Should().Be(sqsMessage.MessageId);
            failure.MessageGroupId.Should().Be("fake");

            // The stored body can be deserialised back into the same event for replay
            var storedEvent = JsonSerializer.Deserialize<EntityEventSns>(failure.MessageBody, _jsonOptions);
            storedEvent.Id.Should().Be(eventId);
            storedEvent.EventData.OperativePrn.Should().Be("999999");

            (await BonusCalcContext.PayElements.AsNoTracking().ToListAsync()).Should().BeEmpty();
            (await BonusCalcContext.ProcessedWorkOrders.AsNoTracking().ToListAsync()).Should().BeEmpty();
        }

        [Test]
        public async Task MissingTimesheetRecordsFailure()
        {
            // Arrange
            var sqsMessage = SqsMessage(EventBody(Guid.NewGuid(), OperativeId, ClosedTimeWithoutTimesheet));

            // Act
            await Process(sqsMessage);

            // Assert
            var failure = await BonusCalcContext.FailedWorkOrderEvents.AsNoTracking().SingleAsync();
            failure.OperativeId.Should().Be(OperativeId);
            failure.FailureReason.Should().Be(FailedWorkOrderEventReason.TimesheetNotFound);

            (await BonusCalcContext.PayElements.AsNoTracking().ToListAsync()).Should().BeEmpty();
            (await BonusCalcContext.ProcessedWorkOrders.AsNoTracking().ToListAsync()).Should().BeEmpty();
        }

        [Test]
        public async Task SuccessfullyProcessedEventResolvesPendingFailure()
        {
            // Arrange - the first event fails as the operative has no timesheet for that week
            await Process(SqsMessage(EventBody(Guid.NewGuid(), OperativeId, ClosedTimeWithoutTimesheet)));
            (await BonusCalcContext.FailedWorkOrderEvents.AsNoTracking().SingleAsync()).Status.Should().Be(FailedWorkOrderEventStatus.Pending);

            // Act - a later event for the same work order and operative succeeds
            await Process(SqsMessage(EventBody(Guid.NewGuid(), OperativeId, ClosedTimeWithTimesheet)));

            // Assert
            var failure = await BonusCalcContext.FailedWorkOrderEvents.AsNoTracking().SingleAsync();
            failure.Status.Should().Be(FailedWorkOrderEventStatus.Resolved);
            failure.ResolvedAt.Should().BeCloseTo(DateTime.UtcNow, TimeSpan.FromMinutes(1));
            failure.ResolvedBy.Should().Be(FailedWorkOrderEventsGateway.ResolvedByListener);

            (await BonusCalcContext.PayElements.AsNoTracking().SingleAsync(pe => pe.WorkOrder == WorkOrderId)).TimesheetId.Should().Be(TimesheetId);
            var processed = await BonusCalcContext.ProcessedWorkOrders.AsNoTracking().SingleAsync();
            processed.WorkOrderId.Should().Be(WorkOrderId);
            processed.OperativeId.Should().Be(OperativeId);
        }

        private async Task Process(SQSEvent.SQSMessage sqsMessage)
        {
            // Deserialise the same way as SqsFunction
            var entityEvent = JsonSerializer.Deserialize<EntityEventSns>(sqsMessage.Body, _jsonOptions);
            await _useCase.ProcessMessageAsync(entityEvent, sqsMessage);
        }

        private static SQSEvent.SQSMessage SqsMessage(string body)
        {
            return new SQSEvent.SQSMessage
            {
                MessageId = Guid.NewGuid().ToString(),
                Body = body,
                Attributes = new Dictionary<string, string> { { "MessageGroupId", "fake" } }
            };
        }

        // Builds a message body in the shape published by the repairs API
        private static string EventBody(
            Guid eventId,
            string operativePrn,
            DateTime closedTime,
            string workOrderId = WorkOrderId,
            int statusCode = RepairsStatusCodes.Completed,
            DateTime? eventTime = null)
        {
            var body = new
            {
                id = eventId,
                eventType = RepairsEventTypes.WorkOrderUpdatedEvent,
                sourceDomain = "Repairs",
                sourceSystem = "RepairsApi",
                version = "v2",
                correlationId = Guid.NewGuid(),
                dateTime = eventTime ?? DateTime.UtcNow,
                user = new { name = "Test User", email = "test.user@hackney.gov.uk" },
                entityId = Guid.NewGuid(),
                eventData = new
                {
                    workOrderId,
                    workOrderStatusCode = statusCode,
                    address = "34 DeBeauvoir Square, London, N4 2FL",
                    description = "Fix the tap",
                    standardMinuteValue = 100,
                    operativePrn,
                    jobPercentage = 50,
                    closedTime,
                    isOutOfHours = false,
                    operativeCost = 0,
                    isOvertime = false,
                    paymentType = (string) null,
                    contractorReference = (string) null
                }
            };

            return JsonSerializer.Serialize(body);
        }

        private async Task SeedWeeksAfterBonusSchemeStart()
        {
            // The weeks seeded in DatabaseTests are before the bonus scheme start date, so events in them are ignored
            BonusCalcContext.PayElementTypes.Add(new PayElementType
            {
                Id = PayElementTypeIds.Reactive,
                Description = "Reactive repairs",
                Productive = true
            });

            BonusCalcContext.Weeks.AddRange(
                new Week
                {
                    Id = "2021-11-08",
                    BonusPeriodId = "2021-08-02",
                    StartAt = new DateTime(2021, 11, 8, 0, 0, 0, DateTimeKind.Utc),
                    Number = 14
                },
                new Week
                {
                    Id = "2021-11-15",
                    BonusPeriodId = "2021-08-02",
                    StartAt = new DateTime(2021, 11, 15, 0, 0, 0, DateTimeKind.Utc),
                    Number = 15
                });

            BonusCalcContext.Timesheets.Add(new Timesheet
            {
                Id = TimesheetId,
                OperativeId = OperativeId,
                WeekId = "2021-11-08"
            });

            await BonusCalcContext.SaveChangesAsync();
        }
    }
}
