namespace FraudDetection.Domain.Interfaces;

using FraudDetection.Domain.ValueObjects;

public interface IAnomalyDetectionAgent : IAgent<NormalizedTransaction, AnomalyScore>
{
    Task<double> ScoreFraudProbabilityAsync(NormalizedTransaction transaction, CancellationToken cancellationToken = default);
    Task<string> GetContextualReasoningAsync(NormalizedTransaction transaction, double mlScore, CancellationToken cancellationToken = default);
}
