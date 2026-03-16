namespace FraudDetection.Domain.ValueObjects;

using FraudDetection.Domain.Enums;

public record NormalizedTransaction
{
    public Guid TransactionId { get; init; }
    public string AccountId { get; init; } = string.Empty;
    public decimal Amount { get; init; }
    public string Currency { get; init; } = "USD";
    public TransactionType Type { get; init; }
    public string MerchantName { get; init; } = string.Empty;
    public string MerchantCategory { get; init; } = string.Empty;
    public string SourceIp { get; init; } = string.Empty;
    public string DeviceFingerprint { get; init; } = string.Empty;
    public double Latitude { get; init; }
    public double Longitude { get; init; }
    public string Country { get; init; } = string.Empty;
    public DateTime Timestamp { get; init; }
    public bool IsCardPresent { get; init; }
    public string CorrelationId { get; init; } = string.Empty;
}
