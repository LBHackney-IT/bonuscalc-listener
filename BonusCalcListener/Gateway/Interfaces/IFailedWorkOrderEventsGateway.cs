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
    }
}
