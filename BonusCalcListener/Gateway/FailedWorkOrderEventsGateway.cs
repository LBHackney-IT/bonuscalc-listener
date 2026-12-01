using BonusCalcListener.Domain;
using BonusCalcListener.Gateway.Interfaces;
using BonusCalcListener.Infrastructure;
using Microsoft.EntityFrameworkCore;
using System;
using System.Threading.Tasks;

namespace BonusCalcListener.Gateway
{
    public class FailedWorkOrderEventsGateway : IFailedWorkOrderEventsGateway
    {
        // Recorded as who resolved a failure when a later event for the work order succeeds
        public const string ResolvedByListener = "bonuscalc-listener";

        private readonly BonusCalcContext _context;

        public FailedWorkOrderEventsGateway(BonusCalcContext context)
        {
            _context = context;
        }

        public async Task RecordFailure(FailedWorkOrderEvent failure)
        {
            // There should only exist a sinlge failure record for a given workorder+operative
            var existing = await _context.FailedWorkOrderEvents
                .SingleOrDefaultAsync(f => f.WorkOrderId == failure.WorkOrderId && f.OperativeId == failure.OperativeId)
                .ConfigureAwait(false);

            if (existing == null)
            {
                _context.FailedWorkOrderEvents.Add(failure);
            }
            else
            {
                // Keep the latest event so it is the one reprocessed, and reopen the record if it had been resolved or dismissed
                existing.FailureReason = failure.FailureReason;
                existing.ErrorMessage = failure.ErrorMessage;
                existing.ClosedAt = failure.ClosedAt;
                existing.EventId = failure.EventId;
                existing.EventTime = failure.EventTime;
                existing.SqsMessageId = failure.SqsMessageId;
                existing.MessageGroupId = failure.MessageGroupId;
                existing.MessageBody = failure.MessageBody;
                existing.Status = FailedWorkOrderEventStatus.Pending;
                // Not currently 
                existing.AttemptCount++;
                existing.LastFailedAt = failure.LastFailedAt;
                existing.ResolvedAt = null;
                existing.ResolvedBy = null;
            }

            await _context.SaveChangesAsync().ConfigureAwait(false);
        }

        public async Task<bool> ResolveFailure(string workOrderId, string operativeId)
        {
            var pending = await _context.FailedWorkOrderEvents
                .SingleOrDefaultAsync(f => f.WorkOrderId == workOrderId && f.OperativeId == operativeId && f.Status == FailedWorkOrderEventStatus.Pending)
                .ConfigureAwait(false);

            if (pending == null) return false;

            pending.Status = FailedWorkOrderEventStatus.Resolved;
            pending.ResolvedAt = DateTime.UtcNow;
            pending.ResolvedBy = ResolvedByListener;

            return true;
        }
    }
}
