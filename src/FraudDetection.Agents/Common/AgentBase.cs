namespace FraudDetection.Agents.Common;

using FraudDetection.Domain.Entities;
using FraudDetection.Domain.Interfaces;
using Microsoft.Extensions.Logging;

public abstract class AgentBase
{
    protected readonly ILogger Logger;
    protected readonly IAuditRepository AuditRepository;

    protected AgentBase(ILogger logger, IAuditRepository auditRepository)
    {
        Logger = logger;
        AuditRepository = auditRepository;
    }

    public abstract string AgentName { get; }

    protected async Task WriteAuditAsync(string caseId, string accountId, string action, string details,
        string? previousState, string? newState, string correlationId, CancellationToken cancellationToken)
    {
        var entry = new AuditEntry
        {
            CaseId = caseId,
            AccountId = accountId,
            AgentName = AgentName,
            Action = action,
            Details = details,
            PreviousState = previousState,
            NewState = newState,
            CorrelationId = correlationId,
            Timestamp = DateTime.UtcNow
        };

        await AuditRepository.AddAsync(entry, cancellationToken);
        Logger.LogInformation("[{Agent}] Audit: {Action} for account {AccountId}, correlation: {CorrelationId}",
            AgentName, action, accountId, correlationId);
    }
}
