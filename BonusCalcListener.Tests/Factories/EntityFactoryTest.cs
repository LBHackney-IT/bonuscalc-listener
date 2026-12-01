using Amazon.Lambda.SQSEvents;
using BonusCalcListener.Domain;
using BonusCalcListener.Factories;
using BonusCalcListener.Tests.UseCase;
using FluentAssertions;
using NUnit.Framework;
using System;
using System.Collections.Generic;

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

        [Test]
        public void CanMapAnEventToAFailedWorkOrderEvent()
        {
            // Arrange
            var message = BonusCalcTestDataFactory.ValidMessage();
            var sqsMessage = new SQSEvent.SQSMessage
            {
                MessageId = "sqs-message-id",
                Body = "{\"id\":\"raw body\"}",
                Attributes = new Dictionary<string, string> { { "MessageGroupId", "fake" } }
            };

            // Act
            var result = message.ToFailedWorkOrderEvent(sqsMessage, FailedWorkOrderEventReason.OperativeNotFound, "Operative does not exist");

            // Assert
            result.WorkOrderId.Should().Be(message.EventData.WorkOrderId);
            result.OperativeId.Should().Be(message.EventData.OperativePrn);
            result.FailureReason.Should().Be(FailedWorkOrderEventReason.OperativeNotFound);
            result.ErrorMessage.Should().Be("Operative does not exist");
            result.ClosedAt.Should().Be(message.EventData.ClosedTime);
            result.EventId.Should().Be(message.Id);
            result.EventTime.Should().Be(message.DateTime);
            result.SqsMessageId.Should().Be("sqs-message-id");
            result.MessageGroupId.Should().Be("fake");
            result.MessageBody.Should().Be(sqsMessage.Body);
            result.Status.Should().Be(FailedWorkOrderEventStatus.Pending);
            result.AttemptCount.Should().Be(1);
            result.FirstFailedAt.Should().BeCloseTo(DateTime.UtcNow, TimeSpan.FromSeconds(5));
            result.LastFailedAt.Should().Be(result.FirstFailedAt);
        }
    }
}
