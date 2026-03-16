namespace FraudDetection.Domain.Interfaces;

using FraudDetection.Domain.Entities;
using FraudDetection.Domain.ValueObjects;

public interface IActionExecutionAgent
{
    string AgentName { get; }
    Task FreezeAccountAsync(string accountId, string reason, string correlationId, CancellationToken cancellationToken = default);
    Task TriggerKycReVerificationAsync(string accountId, string correlationId, CancellationToken cancellationToken = default);
    Task NotifyCustomerAsync(string accountId, string subject, string message, CancellationToken cancellationToken = default);
    Task WriteAuditLogAsync(AuditEntry auditEntry, CancellationToken cancellationToken = default);
    Task<FraudCase> CreateFraudCaseAsync(DecisionResult decision, NormalizedTransaction transaction, CompositeRiskScore riskScore, string correlationId, CancellationToken cancellationToken = default);
}
