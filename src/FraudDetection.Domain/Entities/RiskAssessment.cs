namespace FraudDetection.Domain.Entities;

using FraudDetection.Domain.Enums;

public class RiskAssessment
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string AccountId { get; set; } = string.Empty;
    public Guid TransactionId { get; set; }
    public double FraudProbability { get; set; }
    public double VelocityScore { get; set; }
    public double GeoAnomalyScore { get; set; }
    public double DeviceRiskScore { get; set; }
    public double BehavioralScore { get; set; }
    public double CompositeRiskScore { get; set; }
    public RiskLevel RiskLevel { get; set; }
    public List<string> RiskFactors { get; set; } = new();
    public string ModelVersion { get; set; } = string.Empty;
    public DateTime AssessedAt { get; set; } = DateTime.UtcNow;
}
