namespace FraudDetection.Domain.Entities;

using FraudDetection.Domain.Enums;

public class FraudCase
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string AccountId { get; set; } = string.Empty;
    public string CaseNumber { get; set; } = string.Empty;
    public FraudDecision Decision { get; set; }
    public RiskLevel RiskLevel { get; set; }
    public double RiskScore { get; set; }
    public string DecisionReasoning { get; set; } = string.Empty;
    public List<Guid> RelatedTransactionIds { get; set; } = new();
    public ReviewStatus ReviewStatus { get; set; } = ReviewStatus.Pending;
    public string? AssignedAnalystId { get; set; }
    public string? AnalystNotes { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime? ResolvedAt { get; set; }
    public DateTime? ClosedAt { get; set; }
    public List<AuditEntry> AuditTrail { get; set; } = new();
}
