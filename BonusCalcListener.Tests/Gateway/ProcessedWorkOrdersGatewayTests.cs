using BonusCalcListener.Boundary;
using BonusCalcListener.Factories;
using BonusCalcListener.Gateway;
using BonusCalcListener.Infrastructure;
using BonusCalcListener.Tests.UseCase;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using NUnit.Framework;
using System;
using System.Threading.Tasks;

namespace BonusCalcListener.Tests.Gateway
{
    public class ProcessedWorkOrdersGatewayTests : DatabaseTests
    {
        private const string WorkOrderId = "10003773";
        private const string OperativeId = "123456";

        private ProcessedWorkOrdersGateway _classUnderTest;

        [SetUp]
        public void Setup()
        {
            _classUnderTest = new ProcessedWorkOrdersGateway(BonusCalcContext);
        }

        [Test]
        public async Task GetProcessedWorkOrderReturnsNullIfNotFound()
        {
            // Act
            var result = await _classUnderTest.GetProcessedWorkOrder(WorkOrderId, OperativeId);

            // Assert
            result.Should().BeNull();
        }

        [Test]
        public async Task GetProcessedWorkOrderReturnsMatchingRecord()
        {
            // Arrange
            var expected = Message(new DateTime(2026, 12, 1, 9, 0, 0, DateTimeKind.Utc));
            await SaveRecord(expected);

            // Act
            var result = await _classUnderTest.GetProcessedWorkOrder(WorkOrderId, OperativeId);

            // Assert
            result.Should().NotBeNull();
            result.WorkOrderId.Should().Be(WorkOrderId);
            result.OperativeId.Should().Be(OperativeId);
            result.LastEventId.Should().Be(expected.Id);
            result.LastEventTime.Should().Be(expected.DateTime);
        }

        [TestCase(WorkOrderId, "654321", Description = "Same work order, different operative")]
        [TestCase("99999999", OperativeId, Description = "Same operative, different work order")]
        public async Task GetProcessedWorkOrderDoesNotReturnRecordForADifferentWorkOrderOrOperative(string workOrderId, string operativeId)
        {
            // Arrange
            await SaveRecord(Message(new DateTime(2026, 12, 1, 9, 0, 0, DateTimeKind.Utc)));

            // Act
            var result = await _classUnderTest.GetProcessedWorkOrder(workOrderId, operativeId);

            // Assert
            result.Should().BeNull();
        }

        [Test]
        public async Task RecordProcessedEventAddsRecordIfNoneExists()
        {
            // Arrange
            var message = Message(new DateTime(2026, 12, 1, 9, 0, 0, DateTimeKind.Utc));

            // Act
            await _classUnderTest.RecordProcessedEvent(message);
            await BonusCalcContext.SaveChangesAsync();

            // Assert
            var result = await GetSavedRecord();
            result.Should().NotBeNull();
            result.LastEventId.Should().Be(message.Id);
            result.LastEventTime.Should().Be(message.DateTime);
        }

        [Test]
        public async Task RecordProcessedEventUpdatesRecordForNewerEvent()
        {
            // Arrange
            var olderMessage = Message(new DateTime(2026, 12, 1, 9, 0, 0, DateTimeKind.Utc));
            var newerMessage = Message(olderMessage.DateTime.AddMinutes(5));

            await _classUnderTest.RecordProcessedEvent(olderMessage);
            await BonusCalcContext.SaveChangesAsync();

            // Act
            await _classUnderTest.RecordProcessedEvent(newerMessage);
            await BonusCalcContext.SaveChangesAsync();

            // Assert
            var result = await GetSavedRecord();
            result.LastEventId.Should().Be(newerMessage.Id);
            result.LastEventTime.Should().Be(newerMessage.DateTime);
        }

        [Test]
        public async Task RecordProcessedEventDoesNotMoveLastEventTimeBackwards()
        {
            // Arrange
            var newerMessage = Message(new DateTime(2026, 12, 1, 9, 0, 0, DateTimeKind.Utc));
            var olderMessage = Message(newerMessage.DateTime.AddMinutes(-5));

            await _classUnderTest.RecordProcessedEvent(newerMessage);
            await BonusCalcContext.SaveChangesAsync();

            // Act
            await _classUnderTest.RecordProcessedEvent(olderMessage);
            await BonusCalcContext.SaveChangesAsync();

            // Assert
            var result = await GetSavedRecord();
            result.LastEventId.Should().Be(newerMessage.Id);
            result.LastEventTime.Should().Be(newerMessage.DateTime);
        }

        private async Task SaveRecord(EntityEventSns message)
        {
            BonusCalcContext.ProcessedWorkOrders.Add(message.ToProcessedWorkOrder());
            await BonusCalcContext.SaveChangesAsync();
            BonusCalcContext.ChangeTracker.Clear(); // Make sure the gateway reads from the database
        }

        private static EntityEventSns Message(DateTime eventTime)
        {
            var message = BonusCalcTestDataFactory.ValidMessage();
            message.DateTime = eventTime;
            message.EventData.WorkOrderId = WorkOrderId;
            message.EventData.OperativePrn = OperativeId;
            return message;
        }

        private async Task<ProcessedWorkOrder> GetSavedRecord()
        {
            return await BonusCalcContext.ProcessedWorkOrders
                .AsNoTracking()
                .SingleOrDefaultAsync(p => p.WorkOrderId == WorkOrderId && p.OperativeId == OperativeId);
        }
    }
}
