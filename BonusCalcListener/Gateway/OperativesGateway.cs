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
    }
}
