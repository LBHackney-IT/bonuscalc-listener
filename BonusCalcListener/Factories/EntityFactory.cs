using BonusCalcListener.Boundary;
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
    }
}
