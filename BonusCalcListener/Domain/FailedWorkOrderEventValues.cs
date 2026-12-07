namespace BonusCalcListener.Domain
{
    // Values stored in failed_work_order_events.status
    public static class FailedWorkOrderEventStatus
    {
        public const string Pending = "Pending";
        public const string Resolved = "Resolved";
        public const string Skipped = "Skipped";
    }

    // Values stored in failed_work_order_events.failure_reason
    public static class FailedWorkOrderEventReason
    {
        public const string OperativeNotFound = "OperativeNotFound";
        public const string TimesheetNotFound = "TimesheetNotFound";
        public const string OperativeArchived = "OperativeArchived";
    }
}
