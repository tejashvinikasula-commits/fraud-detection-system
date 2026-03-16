namespace FraudDetection.Domain.Interfaces;

using FraudDetection.Domain.Entities;
using FraudDetection.Domain.ValueObjects;

public interface IRiskScoringAgent : IAgent<(NormalizedTransaction Transaction, AnomalyScore AnomalyScore), CompositeRiskScore>
{
    Task<double> CalculateVelocityScoreAsync(string accountId, CancellationToken cancellationToken = default);
    Task<double> CalculateGeoAnomalyScoreAsync(string accountId, NormalizedTransaction transaction, CancellationToken cancellationToken = default);
    Task<double> CalculateDeviceRiskScoreAsync(string accountId, string deviceFingerprint, CancellationToken cancellationToken = default);
    Task<AccountProfile?> GetAccountProfileAsync(string accountId, CancellationToken cancellationToken = default);
}
