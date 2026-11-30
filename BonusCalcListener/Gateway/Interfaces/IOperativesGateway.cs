using BonusCalcListener.Infrastructure;
using System.Threading.Tasks;

namespace BonusCalcListener.Gateway.Interfaces
{
    public interface IOperativesGateway
    {
        Task<Operative> GetOperative(string operativePayrollId);
        Task ActivateOperative(string operativePayrollId);
    }
}
