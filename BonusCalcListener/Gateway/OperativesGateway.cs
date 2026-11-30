using BonusCalcListener.Gateway.Interfaces;
using BonusCalcListener.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace BonusCalcListener.Gateway
{
    public class OperativesGateway : IOperativesGateway
    {
        private readonly BonusCalcContext _context;
        private readonly ILogger<OperativesGateway> _logger;
        public OperativesGateway(BonusCalcContext context, ILogger<OperativesGateway> logger)
        {
            _context = context;
            _logger = logger;
        }

        public async Task<Operative> GetOperative(string operativePayrollId)
        {
            return await _context.Operatives
                .AsNoTracking()
                .Where(x => x.Id == operativePayrollId)
                .SingleOrDefaultAsync().ConfigureAwait(false);
        }

        /// <summary>
        /// Unarchives the operative.
        /// </summary>
        /// <returns>true if the operative is now active; false if they don't exist.</returns>
        public async Task<bool> ActivateOperative(string operativePayrollId)
        {
            var operative = await _context.Operatives
                .Where(x => x.Id == operativePayrollId)
                .SingleOrDefaultAsync().ConfigureAwait(false);

            if (operative == null)
            {
                _logger.LogWarning("Could not unarchive operative {OperativePrn} because they do not exist in bonuscalc", operativePayrollId);
                return false;
            }

            operative.IsArchived = false;

            await _context.SaveChangesAsync().ConfigureAwait(false);

            _logger.LogInformation("Operative {OperativePrn} was archived but received a work order, so they have been unarchived", operativePayrollId);
            return true;
        }
    }
}
