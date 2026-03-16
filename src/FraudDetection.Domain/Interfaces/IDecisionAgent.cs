namespace FraudDetection.Domain.Interfaces;

using FraudDetection.Domain.ValueObjects;

public interface IDecisionAgent : IAgent<(NormalizedTransaction Transaction, AnomalyScore AnomalyScore, CompositeRiskScore RiskScore), DecisionResult>
{
    Task<List<string>> RetrieveSimilarCasesAsync(string accountId, CompositeRiskScore riskScore, CancellationToken cancellationToken = default);
}
