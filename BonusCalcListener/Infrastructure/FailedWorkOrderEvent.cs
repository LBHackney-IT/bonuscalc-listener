using System;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace BonusCalcListener.Infrastructure
{
    /// <summary>
    /// A work order event that bonuscalc-listener could not process for a known reason
    /// (e.g. the operative or their timesheet does not exist). There is at most one row
    /// per work order and operative - repeated failures update the existing row.
    /// </summary>
    public class FailedWorkOrderEvent
    {
        [Key]
        public int Id { get; set; }

        [Required]
        [StringLength(10)]
        public string WorkOrderId { get; set; }

        // Payroll number - deliberately not a foreign key as the operative may not exist yet
        [Required]
        [StringLength(6)]
        public string OperativeId { get; set; }

        [Required]
        [StringLength(50)]
        public string FailureReason { get; set; }

        public string ErrorMessage { get; set; }

        public DateTime? ClosedAt { get; set; }

        // EntityEventSns.Id
        public Guid EventId { get; set; }

        // EntityEventSns.DateTime - when the change happened in repairs
        public DateTime EventTime { get; set; }

        [StringLength(100)]
        public string SqsMessageId { get; set; }

        // Required to republish the event onto the FIFO queue
        [StringLength(128)]
        public string MessageGroupId { get; set; }

        // The raw SQS message body, stored verbatim so it can be republished
        [Required]
        [Column(TypeName = "jsonb")]
        public string MessageBody { get; set; }

        [Required]
        [StringLength(20)]
        public string Status { get; set; }

        public int AttemptCount { get; set; }

        public DateTime FirstFailedAt { get; set; }

        public DateTime LastFailedAt { get; set; }

        public DateTime? ResolvedAt { get; set; }

        [StringLength(100)]
        public string ResolvedBy { get; set; }
    }
}
