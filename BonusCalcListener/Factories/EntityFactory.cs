using Amazon.Lambda.SQSEvents;
using BonusCalcListener.Boundary;
using BonusCalcListener.Domain;
using BonusCalcListener.Infrastructure;
using System;

namespace BonusCalcListener.Factories
{
    public static class EntityFactory
    {
        public static ProcessedWorkOrder ToProcessedWorkOrder(this EntityEventSns message)
        {
            return new ProcessedWorkOrder
            {
                WorkOrderId = message.EventData.WorkOrderId,
                OperativeId = message.EventData.OperativePrn,
                LastEventId = message.Id,
                LastEventTime = message.DateTime,
                LastProcessedAt = DateTime.UtcNow
            };
        }

        public static FailedWorkOrderEvent ToFailedWorkOrderEvent(this EntityEventSns message, SQSEvent.SQSMessage sqsMessage, string failureReason, string errorMessage)
        {
            var now = DateTime.UtcNow;
            sqsMessage.Attributes.TryGetValue("MessageGroupId", out var messageGroupId);

            return new FailedWorkOrderEvent
            {
                WorkOrderId = message.EventData.WorkOrderId,
                OperativeId = message.EventData.OperativePrn,
                FailureReason = failureReason,
                ErrorMessage = errorMessage,
                ClosedAt = message.EventData.ClosedTime,
                EventId = message.Id,
                EventTime = message.DateTime,
                SqsMessageId = sqsMessage.MessageId,
                MessageGroupId = messageGroupId,
                MessageBody = sqsMessage.Body,
                Status = FailedWorkOrderEventStatus.Pending,
                AttemptCount = 1,
                FirstFailedAt = now,
                LastFailedAt = now
            };
        }
    }
}
