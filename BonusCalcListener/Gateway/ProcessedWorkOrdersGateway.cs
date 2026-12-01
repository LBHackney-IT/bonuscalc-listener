using BonusCalcListener.Boundary;
using BonusCalcListener.Factories;
using BonusCalcListener.Gateway.Interfaces;
using BonusCalcListener.Infrastructure;
using System;
using System.Threading.Tasks;

namespace BonusCalcListener.Gateway
{
    public class ProcessedWorkOrdersGateway : IProcessedWorkOrdersGateway
    {
        private readonly BonusCalcContext _context;

        public ProcessedWorkOrdersGateway(BonusCalcContext context)
        {
            _context = context;
        }

        public async Task<ProcessedWorkOrder> GetProcessedWorkOrder(string workOrderId, string operativeId)
        {
            return await _context.ProcessedWorkOrders
                .FindAsync(workOrderId, operativeId)
                .ConfigureAwait(false);
        }

        public async Task RecordProcessedEvent(EntityEventSns message)
        {
            var existing = await GetProcessedWorkOrder(message.EventData.WorkOrderId, message.EventData.OperativePrn)
                .ConfigureAwait(false);

            if (existing == null)
            {
                _context.ProcessedWorkOrders.Add(message.ToProcessedWorkOrder());
                return;
            }

            // Keep the newest event time - an older event can only arrive here if redriven from the dead letter queue
            if (message.DateTime < existing.LastEventTime)
            {
                return;
            }

            existing.LastEventId = message.Id;
            existing.LastEventTime = message.DateTime;
            existing.LastProcessedAt = DateTime.UtcNow;
        }
    }
}
