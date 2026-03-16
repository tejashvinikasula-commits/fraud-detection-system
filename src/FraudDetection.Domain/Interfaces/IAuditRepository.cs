namespace FraudDetection.Domain.Interfaces;

using FraudDetection.Domain.Entities;

public interface IAuditRepository
{
    Task<AuditEntry> AddAsync(AuditEntry entry, CancellationToken cancellationToken = default);
    Task<IEnumerable<AuditEntry>> GetByCaseIdAsync(string caseId, CancellationToken cancellationToken = default);
    Task<IEnumerable<AuditEntry>> GetByAccountIdAsync(string accountId, CancellationToken cancellationToken = default);
}
