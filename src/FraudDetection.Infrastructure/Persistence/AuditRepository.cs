namespace FraudDetection.Infrastructure.Persistence;

using FraudDetection.Domain.Entities;
using FraudDetection.Domain.Interfaces;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

public class AuditRepository : IAuditRepository
{
    private readonly FraudDbContext _context;
    private readonly ILogger<AuditRepository> _logger;

    public AuditRepository(FraudDbContext context, ILogger<AuditRepository> logger)
    {
        _context = context;
        _logger = logger;
    }

    public async Task<AuditEntry> AddAsync(AuditEntry entry, CancellationToken cancellationToken = default)
    {
        _context.AuditEntries.Add(entry);
        await _context.SaveChangesAsync(cancellationToken);
        _logger.LogInformation("Audit entry {Id} created for case {CaseId}, action: {Action}",
            entry.Id, entry.CaseId, entry.Action);
        return entry;
    }

    public async Task<IEnumerable<AuditEntry>> GetByCaseIdAsync(string caseId, CancellationToken cancellationToken = default)
    {
        return await _context.AuditEntries
            .Where(e => e.CaseId == caseId)
            .OrderByDescending(e => e.Timestamp)
            .ToListAsync(cancellationToken);
    }

    public async Task<IEnumerable<AuditEntry>> GetByAccountIdAsync(string accountId, CancellationToken cancellationToken = default)
    {
        return await _context.AuditEntries
            .Where(e => e.AccountId == accountId)
            .OrderByDescending(e => e.Timestamp)
            .ToListAsync(cancellationToken);
    }
}
