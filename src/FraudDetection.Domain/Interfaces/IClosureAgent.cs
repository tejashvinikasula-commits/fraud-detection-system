namespace FraudDetection.Domain.Interfaces;

using FraudDetection.Domain.Entities;

public interface IClosureAgent
{
    string AgentName { get; }
    Task CloseAccountAsync(string accountId, Guid caseId, string reason, string correlationId, CancellationToken cancellationToken = default);
    Task<byte[]> GenerateFraudReportAsync(FraudCase fraudCase, CancellationToken cancellationToken = default);
    Task ArchiveRecordsAsync(FraudCase fraudCase, byte[] reportPdf, CancellationToken cancellationToken = default);
    Task PublishClosureSummaryAsync(FraudCase fraudCase, CancellationToken cancellationToken = default);
}
