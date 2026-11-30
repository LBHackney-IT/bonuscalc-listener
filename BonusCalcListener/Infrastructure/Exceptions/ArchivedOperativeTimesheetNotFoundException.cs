using BonusCalcListener.Boundary;

namespace BonusCalcListener.Infrastructure.Exceptions
{
    /// <summary>
    /// Thrown when the operative is archived and has no timesheet for the week the work order was closed in.
    /// This usually means the operative was archived when the bonus period was created, so no timesheets were generated for them.
    /// Once the operative is unarchived and their timesheets exist the message can be redriven from the DLQ.
    /// </summary>
    public class ArchivedOperativeTimesheetNotFoundException : OperativeTimesheetNotFoundException
    {
        public ArchivedOperativeTimesheetNotFoundException(EntityEventSns entityEvent, string messageId)
            : base("Operative is archived and has no timesheet to add work elements to.", entityEvent, messageId)
        {
        }
    }
}
