namespace FraudDetection.Domain.Events;

public record AccountClosedEvent
{
    public Guid EventId { get; init; } = Guid.NewGuid();
    public string AccountId { get; init; } = string.Empty;
    public Guid CaseId { get; init; }
    public string CaseNumber { get; init; } = string.Empty;
    public string Reason { get; init; } = string.Empty;
    public string CorrelationId { get; init; } = string.Empty;
    public DateTime OccurredAt { get; init; } = DateTime.UtcNow;
}
