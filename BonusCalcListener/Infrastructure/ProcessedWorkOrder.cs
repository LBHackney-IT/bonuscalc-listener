using System;
using System.ComponentModel.DataAnnotations;

namespace BonusCalcListener.Infrastructure
{
    /// <summary>
    /// The most recent work order event that bonuscalc-listener successfully processed
    /// for a work order and operative. Used to ignore events that are older than one
    /// already applied (e.g. a failed event being replayed after a later update succeeded).
    /// </summary>
    public class ProcessedWorkOrder
    {
        [Required]
        [StringLength(10)]
        public string WorkOrderId { get; set; }

        // Payroll number - not a foreign key, to match failed_work_order_events
        [Required]
        [StringLength(6)]
        public string OperativeId { get; set; }

        // EntityEventSns.Id of the last processed event
        public Guid LastEventId { get; set; }

        // EntityEventSns.DateTime of the last processed event - set by repairs-api when it was published
        public DateTime LastEventTime { get; set; }

        // When bonuscalc-listener processed it
        public DateTime LastProcessedAt { get; set; }
    }
}
