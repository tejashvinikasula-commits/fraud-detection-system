namespace FraudDetection.Agents.RiskScoring;

using FraudDetection.Agents.Common;
using FraudDetection.Domain.Entities;
using FraudDetection.Domain.Enums;
using FraudDetection.Domain.Interfaces;
using FraudDetection.Domain.ValueObjects;
using Microsoft.Extensions.Logging;

public class RiskScoringAgent : AgentBase, IRiskScoringAgent
{
    private readonly ICosmosDbRepository<AccountProfile> _accountProfileRepo;

    public override string AgentName => "RiskScoringAgent";

    public RiskScoringAgent(
        ILogger<RiskScoringAgent> logger,
        IAuditRepository auditRepository,
        ICosmosDbRepository<AccountProfile> accountProfileRepo)
        : base(logger, auditRepository)
    {
        _accountProfileRepo = accountProfileRepo;
    }

    public async Task<CompositeRiskScore> ExecuteAsync(
        (NormalizedTransaction Transaction, AnomalyScore AnomalyScore) input,
        CancellationToken cancellationToken = default)
    {
        var (transaction, anomalyScore) = input;

        Logger.LogInformation("[{Agent}] Computing composite risk score for account {AccountId}, transaction {TransactionId}",
            AgentName, transaction.AccountId, transaction.TransactionId);

        var velocityScore = await CalculateVelocityScoreAsync(transaction.AccountId, cancellationToken);
        var geoAnomalyScore = await CalculateGeoAnomalyScoreAsync(transaction.AccountId, transaction, cancellationToken);
        var deviceRiskScore = await CalculateDeviceRiskScoreAsync(transaction.AccountId, transaction.DeviceFingerprint, cancellationToken);
        var loginPatternScore = await CalculateLoginPatternScoreAsync(transaction.AccountId, cancellationToken);
        var behavioralScore = CalculateBehavioralScore(transaction, anomalyScore);

        var (rulesEngineScore, triggeredRules) = ApplyRulesEngine(transaction, anomalyScore, velocityScore, geoAnomalyScore);

        // Hybrid scoring: 60% ML + 40% Rules Engine
        var finalScore = (anomalyScore.FraudProbability * 0.6) + (rulesEngineScore * 0.4);
        finalScore = Math.Min(1.0, Math.Max(0.0, finalScore));

        var riskLevel = ClassifyRiskLevel(finalScore);

        var riskFactors = new List<string>();
        if (velocityScore > 0.5) riskFactors.Add("HIGH_VELOCITY");
        if (geoAnomalyScore > 0.5) riskFactors.Add("GEO_ANOMALY");
        if (deviceRiskScore > 0.5) riskFactors.Add("DEVICE_RISK");
        if (loginPatternScore > 0.5) riskFactors.Add("LOGIN_ANOMALY");
        if (behavioralScore > 0.5) riskFactors.Add("BEHAVIORAL_DEVIATION");
        riskFactors.AddRange(anomalyScore.AnomalyIndicators);

        var compositeScore = new CompositeRiskScore
        {
            AccountId = transaction.AccountId,
            TransactionId = transaction.TransactionId,
            VelocityScore = velocityScore,
            GeoAnomalyScore = geoAnomalyScore,
            DeviceRiskScore = deviceRiskScore,
            LoginPatternScore = loginPatternScore,
            BehavioralScore = behavioralScore,
            MlScore = anomalyScore.FraudProbability,
            RulesEngineScore = rulesEngineScore,
            FinalScore = finalScore,
            RiskLevel = riskLevel,
            TriggeredRules = triggeredRules,
            RiskFactors = riskFactors
        };

        await WriteAuditAsync(
            caseId: string.Empty,
            accountId: transaction.AccountId,
            action: "RiskScored",
            details: $"Composite risk score: {finalScore:F4}, Level: {riskLevel}, Factors: {string.Join(", ", riskFactors)}",
            previousState: null,
            newState: $"RiskLevel={riskLevel}",
            correlationId: transaction.CorrelationId,
            cancellationToken);

        return compositeScore;
    }

    public async Task<double> CalculateVelocityScoreAsync(string accountId, CancellationToken cancellationToken = default)
    {
        var profile = await GetAccountProfileAsync(accountId, cancellationToken);
        if (profile == null) return 0.3; // Unknown account gets moderate score

        var hoursSinceLastActivity = (DateTime.UtcNow - profile.LastActivityAt).TotalHours;
        if (hoursSinceLastActivity < 0.1 && profile.TotalTransactions > 5) return 0.8; // Rapid-fire transactions
        if (hoursSinceLastActivity < 1 && profile.TotalTransactions > 10) return 0.6;
        return 0.1;
    }

    public async Task<double> CalculateGeoAnomalyScoreAsync(string accountId, NormalizedTransaction transaction, CancellationToken cancellationToken = default)
    {
        var profile = await GetAccountProfileAsync(accountId, cancellationToken);
        if (profile == null) return 0.2;

        if (!string.IsNullOrEmpty(transaction.Country) &&
            !string.IsNullOrEmpty(profile.PrimaryCountry) &&
            transaction.Country != profile.PrimaryCountry)
        {
            if (!profile.KnownLocations.Contains(transaction.Country))
                return 0.8; // Completely unknown location
            return 0.4; // Known but non-primary location
        }
        return 0.05;
    }

    public async Task<double> CalculateDeviceRiskScoreAsync(string accountId, string deviceFingerprint, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrEmpty(deviceFingerprint)) return 0.5; // No fingerprint is suspicious

        var profile = await GetAccountProfileAsync(accountId, cancellationToken);
        if (profile == null) return 0.3;

        if (profile.KnownDevices.Contains(deviceFingerprint)) return 0.05; // Known device
        return 0.6; // Unknown device
    }

    public async Task<AccountProfile?> GetAccountProfileAsync(string accountId, CancellationToken cancellationToken = default)
    {
        return await _accountProfileRepo.GetByIdAsync(accountId, accountId, cancellationToken);
    }

    private async Task<double> CalculateLoginPatternScoreAsync(string accountId, CancellationToken cancellationToken = default)
    {
        var profile = await GetAccountProfileAsync(accountId, cancellationToken);
        if (profile == null) return 0.2;

        var hoursSinceCreation = (DateTime.UtcNow - profile.CreatedAt).TotalHours;
        if (hoursSinceCreation < 24 && profile.TotalTransactions > 3) return 0.7; // New account, high activity
        return 0.1;
    }

    private static double CalculateBehavioralScore(NormalizedTransaction transaction, AnomalyScore anomalyScore)
    {
        double score = 0;
        if (anomalyScore.AnomalyIndicators.Count >= 3) score += 0.3;
        if (transaction.Amount > 5000) score += 0.2;
        if (!transaction.IsCardPresent) score += 0.1;
        return Math.Min(1.0, score);
    }

    private static (double Score, List<string> TriggeredRules) ApplyRulesEngine(
        NormalizedTransaction transaction, AnomalyScore anomalyScore,
        double velocityScore, double geoAnomalyScore)
    {
        var triggeredRules = new List<string>();
        double score = 0;

        // Rule 1: High-value international card-not-present
        if (transaction.Amount > 5000 && !transaction.IsCardPresent &&
            transaction.Type == TransactionType.International)
        {
            triggeredRules.Add("R001_HIGH_VALUE_INTL_CNP");
            score += 0.4;
        }

        // Rule 2: Velocity + Geo anomaly combination
        if (velocityScore > 0.5 && geoAnomalyScore > 0.5)
        {
            triggeredRules.Add("R002_VELOCITY_GEO_COMBO");
            score += 0.3;
        }

        // Rule 3: Multiple anomaly indicators with high ML score
        if (anomalyScore.AnomalyIndicators.Count >= 3 && anomalyScore.FraudProbability > 0.5)
        {
            triggeredRules.Add("R003_MULTI_INDICATOR_HIGH_ML");
            score += 0.3;
        }

        // Rule 4: Unusual hour transaction with unknown device
        if (anomalyScore.AnomalyIndicators.Contains("UNUSUAL_HOUR") &&
            anomalyScore.AnomalyIndicators.Contains("MISSING_DEVICE_FINGERPRINT"))
        {
            triggeredRules.Add("R004_UNUSUAL_HOUR_NO_DEVICE");
            score += 0.2;
        }

        // Rule 5: High-value transaction above threshold
        if (transaction.Amount > 25000)
        {
            triggeredRules.Add("R005_EXTREME_VALUE");
            score += 0.35;
        }

        return (Math.Min(1.0, score), triggeredRules);
    }

    private static RiskLevel ClassifyRiskLevel(double score) => score switch
    {
        > 0.85 => RiskLevel.Critical,
        > 0.6 => RiskLevel.High,
        > 0.3 => RiskLevel.Medium,
        _ => RiskLevel.Low
    };
}
