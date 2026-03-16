namespace FraudDetection.Domain.ValueObjects;

using FraudDetection.Domain.Enums;

public record DecisionResult
{
    public string AccountId { get; init; } = string.Empty;
    public Guid TransactionId { get; init; }
    public FraudDecision Decision { get; init; }
    public double Confidence { get; init; }
    public string Reasoning { get; init; } = string.Empty;
    public string ChainOfThought { get; init; } = string.Empty;
    public List<string> RetrievedCasePrecedents { get; init; } = new();
    public bool RequiresHumanReview { get; init; }
    public List<string> RecommendedActions { get; init; } = new();
    public DateTime DecidedAt { get; init; } = DateTime.UtcNow;
}
