using BonusCalcListener.Boundary;

namespace BonusCalcListener.Infrastructure.Exceptions
{
    /// <summary>
    /// Thrown when the operative was archived and has no timesheet for the week the work order was closed in.
    /// This usually means the operative was archived when the bonus period was created, so no timesheets were generated for them.
    /// The listener attempts to unarchive them, but their timesheets for the current bonus period still need creating before the message can be redriven from the DLQ.
    /// </summary>
    public class ArchivedOperativeTimesheetNotFoundException : OperativeTimesheetNotFoundException
    {
        public ArchivedOperativeTimesheetNotFoundException(EntityEventSns entityEvent, string messageId)
            : base("Operative was archived and has no timesheet to add work elements to.", entityEvent, messageId)
        {
        }
    }
}
