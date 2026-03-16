namespace FraudDetection.Domain.Events;

using FraudDetection.Domain.ValueObjects;

public record FraudDetectedEvent
{
    public Guid EventId { get; init; } = Guid.NewGuid();
    public string AccountId { get; init; } = string.Empty;
    public Guid TransactionId { get; init; }
    public AnomalyScore AnomalyScore { get; init; } = null!;
    public CompositeRiskScore RiskScore { get; init; } = null!;
    public DecisionResult Decision { get; init; } = null!;
    public string CorrelationId { get; init; } = string.Empty;
    public DateTime OccurredAt { get; init; } = DateTime.UtcNow;
}
