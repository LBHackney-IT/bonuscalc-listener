using BonusCalcListener.Infrastructure;
using System.Threading.Tasks;

namespace BonusCalcListener.Gateway.Interfaces
{
    public interface IFailedWorkOrderEventsGateway
    {
        /// <summary>
        /// Adds the failure, or updates the existing record for the same work order and operative, and saves it.
        /// </summary>
        Task RecordFailure(FailedWorkOrderEvent failure);

        /// <summary>
        /// Marks the pending failure for the work order and operative as resolved, if there is one.
        /// Not saved here, so it is saved with the pay element changes.
        /// </summary>
        /// <returns>Whether there was a pending failure to resolve</returns>
        Task<bool> ResolveFailure(string workOrderId, string operativeId);
    }
}
