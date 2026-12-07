using Amazon.Lambda.SQSEvents;
using BonusCalcListener.Boundary;
using BonusCalcListener.Domain;
using BonusCalcListener.Factories;
using BonusCalcListener.Gateway.Interfaces;
using BonusCalcListener.Infrastructure;
using BonusCalcListener.Infrastructure.Exceptions;
using BonusCalcListener.UseCase.Interfaces;
using Microsoft.Extensions.Logging;
using System;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace BonusCalcListener.UseCase
{
    public class UpdateExistingWorkOrderPayElementsUseCase : IUpdateExistingWorkOrderPayElements
    {
        private readonly ITimesheetGateway _timesheetGateway;
        private readonly IMapPayElements _payElementMapper;
        private readonly IDbSaver _dbSaver;
        private readonly ILogger<UpdateExistingWorkOrderPayElementsUseCase> _logger;
        private readonly IOperativesGateway _operativesGateway;
        private readonly IProcessedWorkOrdersGateway _processedWorkOrdersGateway;
        private readonly IFailedWorkOrderEventsGateway _failedWorkOrderEventsGateway;

        private static DateTime BonusSchemeStartTime()
        {
            return new DateTime(2021, 11, 1, 0, 0, 0, DateTimeKind.Utc);
        }

        public UpdateExistingWorkOrderPayElementsUseCase(
            ITimesheetGateway timesheetGateway,
            IMapPayElements payElementMapper,
            IDbSaver dbSaver,
            ILogger<UpdateExistingWorkOrderPayElementsUseCase> logger,
            IOperativesGateway operativesGateway,
            IProcessedWorkOrdersGateway processedWorkOrdersGateway,
            IFailedWorkOrderEventsGateway failedWorkOrderEventsGateway)
        {
            _timesheetGateway = timesheetGateway;
            _payElementMapper = payElementMapper;
            _dbSaver = dbSaver;
            _logger = logger;
            _operativesGateway = operativesGateway;
            _processedWorkOrdersGateway = processedWorkOrdersGateway;
            _failedWorkOrderEventsGateway = failedWorkOrderEventsGateway;
        }

        public async Task ProcessMessageAsync(EntityEventSns message, SQSEvent.SQSMessage sqsMessage)
        {
            var data = message.EventData;
            var messageId = sqsMessage.MessageId;

            if (data.WorkOrderId == null)
            {
                _logger.LogError("Work order event has no WorkOrderId. MessageId: {MessageId}; EventId: {EventId}; OperativePrn: {OperativePrn}; ClosedTime: {ClosedTime}",
                    messageId, message.Id, data.OperativePrn, data.ClosedTime);
                throw new MissingWorkOrderIdException(message, messageId);
            }

            _logger.LogInformation("Starting to process update to work order ID: {WorkOrderId}", data.WorkOrderId);

            if (data.ClosedTime == null)
            {
                _logger.LogError("Work order event has no ClosedTime. WorkOrderId: {WorkOrderId}; MessageId: {MessageId}; EventId: {EventId}; OperativePrn: {OperativePrn}",
                    data.WorkOrderId, messageId, message.Id, data.OperativePrn);
                throw new MissingClosedTimeException(message, messageId);
            }

            if (data.ClosedTime < BonusSchemeStartTime())
            {
                _logger.LogInformation("WorkOrder {WorkOrderId} will not be recorded because it was closed before the bonus scheme start time. ClosedTime: {ClosedTime}; BonusSchemeStartTime: {BonusSchemeStartTime}; OperativePrn: {OperativePrn}; MessageId: {MessageId}",
                    data.WorkOrderId, data.ClosedTime, BonusSchemeStartTime(), data.OperativePrn, messageId);
                return; // This is a work order from before the restarting of the bonus scheme
            }

            // CloseToBase workOrders should not be counted in bonusCalculation
            if (data.PaymentType != null && data.PaymentType == Domain.PaymentType.CloseToBase)
            {
                _logger.LogInformation("WorkOrder {WorkOrderId} will not be recorded because the paymentType is 'CloseToBase'.", data.WorkOrderId);
                return;
            }

            // Ignore agency workers (those with a payroll number starting with 'T')
            if (data.OperativePrn.StartsWith("T"))
            {
                _logger.LogInformation("WorkOrder {WorkOrderId} will not be recorded because the operative is agency: {OperativePrn}", data.WorkOrderId, data.OperativePrn);
                return;
            }

            // Ignore DRS parking operatives (those with a payroll number starting with 'B', e.g. B00005)
            if (data.OperativePrn.StartsWith("B"))
            {
                _logger.LogInformation("WorkOrder {WorkOrderId} will not be recorded because the operative is a parking operative: {OperativePrn}", data.WorkOrderId, data.OperativePrn);
                return;
            }

            // Surveying jobs (contractor H12) are not part of the bonus scheme
            if (data.ContractorReference == ContractorReference.Surveying)
            {
                _logger.LogInformation("WorkOrder {WorkOrderId} will not be recorded because it is a surveying job. ContractorReference: {ContractorReference}; OperativePrn: {OperativePrn}", data.WorkOrderId, data.ContractorReference, data.OperativePrn);
                return;
            }

            // Check the operative has been set up in bonuscalc - timesheets are only created for known operatives
            var operative = await _operativesGateway.GetOperative(data.OperativePrn);

            if (operative == null)
            {
                _logger.LogError("Operative {OperativePrn} does not exist in bonuscalc, so work order {WorkOrderId} cannot be recorded. Recording it as a failed work order event. ClosedTime: {ClosedTime}; StatusCode: {StatusCode}; MessageId: {MessageId}; EventId: {EventId}",
                    data.OperativePrn, data.WorkOrderId, data.ClosedTime, data.WorkOrderStatusCode, messageId, message.Id);

                var failure = message.ToFailedWorkOrderEvent(
                    sqsMessage, FailedWorkOrderEventReason.OperativeNotFound, $"Operative {data.OperativePrn} does not exist in bonuscalc");

                await _failedWorkOrderEventsGateway.RecordFailure(failure);
                return;
            }

            // Archived operatives are not processed. This is treated as a configuration matter rather than an error,
            // but the work order is still recorded in case they were archived by mistake
            if (operative.IsArchived)
            {
                _logger.LogWarning("Operative {OperativePrn} is archived, so work order {WorkOrderId} has not been processed. Recording it as a failed work order event. ClosedTime: {ClosedTime}; StatusCode: {StatusCode}; MessageId: {MessageId}; EventId: {EventId}",
                    data.OperativePrn, data.WorkOrderId, data.ClosedTime, data.WorkOrderStatusCode, messageId, message.Id);

                var failure = message.ToFailedWorkOrderEvent(
                    sqsMessage, FailedWorkOrderEventReason.OperativeArchived, $"Operative {data.OperativePrn} is archived");
                failure.Status = FailedWorkOrderEventStatus.Skipped;

                await _failedWorkOrderEventsGateway.RecordFailure(failure);
                return;
            }

            // Get the timesheet based on the operative id and closed time of the work order
            var operativeTimesheet = await _timesheetGateway.GetCurrentTimeSheetForOperative(data.OperativePrn, data.ClosedTime);

            if (operativeTimesheet == null)
            {
                _logger.LogError("No operative timesheet found to add work elements to. Recording it as a failed work order event. WorkOrderId: {WorkOrderId}; OperativePrn: {OperativePrn}; ClosedTime: {ClosedTime}; StatusCode: {StatusCode}; MessageId: {MessageId}; EventId: {EventId}",
                    data.WorkOrderId, data.OperativePrn, data.ClosedTime, data.WorkOrderStatusCode, messageId, message.Id);

                var failure = message.ToFailedWorkOrderEvent(
                    sqsMessage, FailedWorkOrderEventReason.TimesheetNotFound, $"Operative {data.OperativePrn} has no timesheet for the week the work order was closed in");

                await _failedWorkOrderEventsGateway.RecordFailure(failure);
                return;
            }

            _logger.LogInformation("Found timesheet {TimesheetId} for {WorkOrderId}", operativeTimesheet.Id, data.WorkOrderId);

            // Ensure that the pay elements list exists
            operativeTimesheet.PayElements ??= new List<PayElement>();

            // Remove any existing pay elements for the work order
            operativeTimesheet.PayElements.RemoveAll(pe => pe.WorkOrder == data.WorkOrderId);

            // Check the status code for a valid state - only 'Completed' and 'No Access' should be recorded
            if (data.WorkOrderStatusCode == RepairsStatusCodes.Completed || data.WorkOrderStatusCode == RepairsStatusCodes.NoAccess)
            {
                var npe = _payElementMapper.BuildPayElement(message.EventData);
                operativeTimesheet.PayElements.Add(npe);

                _logger.LogInformation("Added {Smv} SMVs to operative {OperativePrn} for work order {WorkOrderId}!", npe.Value, data.OperativePrn, data.WorkOrderId);
            }

            // Saved with the pay element changes so both succeed or fail together
            await _processedWorkOrdersGateway.RecordProcessedEvent(message);

            // An earlier event for this work order may have failed, e.g. before the operative's timesheet existed
            if (await _failedWorkOrderEventsGateway.ResolveFailure(data.WorkOrderId, data.OperativePrn))
            {
                _logger.LogInformation("Resolved the failed work order event for work order {WorkOrderId} and operative {OperativePrn}", data.WorkOrderId, data.OperativePrn);
            }

            await _dbSaver.SaveChangesAsync();
        }
    }
}
