using BonusCalcListener.Boundary;
using BonusCalcListener.Infrastructure;
using System.Threading.Tasks;

namespace BonusCalcListener.Gateway.Interfaces
{
    public interface IProcessedWorkOrdersGateway
    {
        Task<ProcessedWorkOrder> GetProcessedWorkOrder(string workOrderId, string operativeId);

        /// <summary>
        /// Adds or updates the record of the last event processed for the event's work order and operative.
        /// Changes are not saved - they are saved with the pay element changes so both succeed or fail together.
        /// </summary>
        Task RecordProcessedEvent(EntityEventSns message);
    }
}
