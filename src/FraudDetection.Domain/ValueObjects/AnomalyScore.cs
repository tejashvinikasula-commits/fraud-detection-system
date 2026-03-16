namespace FraudDetection.Domain.ValueObjects;

public record AnomalyScore
{
    public Guid TransactionId { get; init; }
    public string AccountId { get; init; } = string.Empty;
    public double FraudProbability { get; init; }
    public double ModelConfidence { get; init; }
    public string ModelVersion { get; init; } = string.Empty;
    public List<string> AnomalyIndicators { get; init; } = new();
    public string ContextualReasoning { get; init; } = string.Empty;
    public bool RequiresDeepAnalysis { get; init; }
    public DateTime ScoredAt { get; init; } = DateTime.UtcNow;
}
