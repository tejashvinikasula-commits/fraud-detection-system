namespace FraudDetection.Domain.Entities;

using FraudDetection.Domain.Enums;

public class ReviewTask
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid CaseId { get; set; }
    public string AccountId { get; set; } = string.Empty;
    public string Title { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public ReviewStatus Status { get; set; } = ReviewStatus.Pending;
    public RiskLevel Priority { get; set; }
    public string? AssignedTo { get; set; }
    public string? Resolution { get; set; }
    public string? AnalystNotes { get; set; }
    public FraudDecision? ApprovedDecision { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime? AssignedAt { get; set; }
    public DateTime? CompletedAt { get; set; }
    public string OrchestratorInstanceId { get; set; } = string.Empty;
}
