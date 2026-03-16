namespace FraudDetection.Domain.Events;

using FraudDetection.Domain.ValueObjects;

public record TransactionReceivedEvent
{
    public Guid EventId { get; init; } = Guid.NewGuid();
    public NormalizedTransaction Transaction { get; init; } = null!;
    public string CorrelationId { get; init; } = string.Empty;
    public DateTime OccurredAt { get; init; } = DateTime.UtcNow;
}
