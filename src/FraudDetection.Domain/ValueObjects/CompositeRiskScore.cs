namespace FraudDetection.Domain.ValueObjects;

using FraudDetection.Domain.Enums;

public record CompositeRiskScore
{
    public string AccountId { get; init; } = string.Empty;
    public Guid TransactionId { get; init; }
    public double VelocityScore { get; init; }
    public double GeoAnomalyScore { get; init; }
    public double DeviceRiskScore { get; init; }
    public double LoginPatternScore { get; init; }
    public double BehavioralScore { get; init; }
    public double MlScore { get; init; }
    public double RulesEngineScore { get; init; }
    public double FinalScore { get; init; }
    public RiskLevel RiskLevel { get; init; }
    public List<string> TriggeredRules { get; init; } = new();
    public List<string> RiskFactors { get; init; } = new();
}
