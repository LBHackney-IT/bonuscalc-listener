using BonusCalcListener.Factories;
using BonusCalcListener.Tests.UseCase;
using FluentAssertions;
using NUnit.Framework;
using System;

namespace BonusCalcListener.Tests.Factories
{
    public class EntityFactoryTest
    {
        [Test]
        public void CanMapAnEventToAProcessedWorkOrder()
        {
            // Arrange
            var message = BonusCalcTestDataFactory.ValidMessage();

            // Act
            var result = message.ToProcessedWorkOrder();

            // Assert
            result.WorkOrderId.Should().Be(message.EventData.WorkOrderId);
            result.OperativeId.Should().Be(message.EventData.OperativePrn);
            result.LastEventId.Should().Be(message.Id);
            result.LastEventTime.Should().Be(message.DateTime);
            result.LastProcessedAt.Should().BeCloseTo(DateTime.UtcNow, TimeSpan.FromSeconds(5));
        }
    }
}
