namespace FraudDetection.Agents.Ingestion;

using FraudDetection.Agents.Common;
using FraudDetection.Domain.Entities;
using FraudDetection.Domain.Interfaces;
using FraudDetection.Domain.ValueObjects;
using Microsoft.Extensions.Logging;

public class IngestionAgent : AgentBase, IIngestionAgent
{
    public override string AgentName => "IngestionAgent";

    public IngestionAgent(ILogger<IngestionAgent> logger, IAuditRepository auditRepository)
        : base(logger, auditRepository) { }

    public async Task<NormalizedTransaction> ExecuteAsync(Transaction input, CancellationToken cancellationToken = default)
    {
        return await NormalizeAsync(input, cancellationToken);
    }

    public async Task<NormalizedTransaction> NormalizeAsync(Transaction rawTransaction, CancellationToken cancellationToken = default)
    {
        Logger.LogInformation("[{Agent}] Normalizing transaction {TransactionId} for account {AccountId}",
            AgentName, rawTransaction.Id, rawTransaction.AccountId);

        var (latitude, longitude) = ParseGeoLocation(rawTransaction.GeoLocation);

        var normalized = new NormalizedTransaction
        {
            TransactionId = rawTransaction.Id,
            AccountId = rawTransaction.AccountId.Trim().ToUpperInvariant(),
            Amount = Math.Abs(rawTransaction.Amount),
            Currency = rawTransaction.Currency?.ToUpperInvariant() ?? "USD",
            Type = rawTransaction.Type,
            MerchantName = SanitizeString(rawTransaction.MerchantName),
            MerchantCategory = SanitizeString(rawTransaction.MerchantCategory),
            SourceIp = rawTransaction.SourceIpAddress?.Trim() ?? string.Empty,
            DeviceFingerprint = rawTransaction.DeviceFingerprint?.Trim() ?? string.Empty,
            Latitude = latitude,
            Longitude = longitude,
            Country = rawTransaction.Country?.ToUpperInvariant() ?? string.Empty,
            Timestamp = rawTransaction.Timestamp == default ? DateTime.UtcNow : rawTransaction.Timestamp,
            IsCardPresent = rawTransaction.IsCardPresent,
            CorrelationId = Guid.NewGuid().ToString()
        };

        await WriteAuditAsync(
            caseId: string.Empty,
            accountId: normalized.AccountId,
            action: "TransactionIngested",
            details: $"Transaction {normalized.TransactionId} normalized. Amount: {normalized.Amount} {normalized.Currency}, Type: {normalized.Type}",
            previousState: null,
            newState: "Normalized",
            correlationId: normalized.CorrelationId,
            cancellationToken);

        Logger.LogInformation("[{Agent}] Transaction {TransactionId} normalized successfully", AgentName, normalized.TransactionId);
        return normalized;
    }

    private static (double Latitude, double Longitude) ParseGeoLocation(string geoLocation)
    {
        if (string.IsNullOrWhiteSpace(geoLocation))
            return (0, 0);

        var parts = geoLocation.Split(',', StringSplitOptions.TrimEntries);
        if (parts.Length == 2 &&
            double.TryParse(parts[0], out var lat) &&
            double.TryParse(parts[1], out var lon))
        {
            return (lat, lon);
        }
        return (0, 0);
    }

    private static string SanitizeString(string? input)
    {
        if (string.IsNullOrWhiteSpace(input))
            return string.Empty;
        return input.Trim().Replace("\r", "").Replace("\n", " ");
    }
}
