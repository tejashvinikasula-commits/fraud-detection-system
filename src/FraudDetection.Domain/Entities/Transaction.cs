namespace FraudDetection.Domain.Entities;

using FraudDetection.Domain.Enums;

public class Transaction
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string AccountId { get; set; } = string.Empty;
    public decimal Amount { get; set; }
    public string Currency { get; set; } = "USD";
    public TransactionType Type { get; set; }
    public string MerchantName { get; set; } = string.Empty;
    public string MerchantCategory { get; set; } = string.Empty;
    public string SourceIpAddress { get; set; } = string.Empty;
    public string DeviceFingerprint { get; set; } = string.Empty;
    public string GeoLocation { get; set; } = string.Empty;
    public string Country { get; set; } = string.Empty;
    public DateTime Timestamp { get; set; } = DateTime.UtcNow;
    public bool IsCardPresent { get; set; }
    public string CardLast4 { get; set; } = string.Empty;
    public Dictionary<string, string> Metadata { get; set; } = new();
}
