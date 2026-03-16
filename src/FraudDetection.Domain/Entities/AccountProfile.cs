namespace FraudDetection.Domain.Entities;

using FraudDetection.Domain.Enums;

public class AccountProfile
{
    public string AccountId { get; set; } = string.Empty;
    public string CustomerId { get; set; } = string.Empty;
    public string CustomerName { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public string PhoneNumber { get; set; } = string.Empty;
    public AccountStatus Status { get; set; } = AccountStatus.Active;
    public RiskLevel CurrentRiskLevel { get; set; } = RiskLevel.Low;
    public double CompositeRiskScore { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime LastActivityAt { get; set; } = DateTime.UtcNow;
    public string PrimaryCountry { get; set; } = string.Empty;
    public List<string> KnownDevices { get; set; } = new();
    public List<string> KnownIpAddresses { get; set; } = new();
    public List<string> KnownLocations { get; set; } = new();
    public int TotalTransactions { get; set; }
    public decimal AverageTransactionAmount { get; set; }
    public int FlagCount { get; set; }
    public DateTime? LastFlaggedAt { get; set; }
    public string PartitionKey => AccountId;
}
