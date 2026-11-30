using BonusCalcListener.Boundary;

namespace BonusCalcListener.Infrastructure.Exceptions
{
    /// <summary>
    /// Thrown when the operative on the work order does not exist in bonuscalc (e.g. a new starter who has not been set up yet).
    /// Once the operative has been created (which also creates their timesheets) the message can be redriven from the DLQ.
    /// </summary>
    public class OperativeNotFoundException : WorkOrderEventException
    {
        public OperativeNotFoundException(EntityEventSns entityEvent, string messageId)
            : base("Operative does not exist in bonuscalc.", entityEvent, messageId)
        {
        }
    }
}
