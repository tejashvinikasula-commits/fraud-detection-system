namespace FraudDetection.Agents.AnomalyDetection;

using FraudDetection.Agents.Common;
using FraudDetection.Domain.Interfaces;
using FraudDetection.Domain.ValueObjects;
using Microsoft.Extensions.Logging;

public class AnomalyDetectionAgent : AgentBase, IAnomalyDetectionAgent
{
    private readonly IOpenAIService _openAIService;
    private readonly ICosmosDbRepository<Domain.Entities.AccountProfile> _accountProfileRepo;

    public override string AgentName => "AnomalyDetectionAgent";

    public AnomalyDetectionAgent(
        ILogger<AnomalyDetectionAgent> logger,
        IAuditRepository auditRepository,
        IOpenAIService openAIService,
        ICosmosDbRepository<Domain.Entities.AccountProfile> accountProfileRepo)
        : base(logger, auditRepository)
    {
        _openAIService = openAIService;
        _accountProfileRepo = accountProfileRepo;
    }

    public async Task<AnomalyScore> ExecuteAsync(NormalizedTransaction input, CancellationToken cancellationToken = default)
    {
        Logger.LogInformation("[{Agent}] Analyzing transaction {TransactionId} for account {AccountId}",
            AgentName, input.TransactionId, input.AccountId);

        var fraudProbability = await ScoreFraudProbabilityAsync(input, cancellationToken);
        var anomalyIndicators = DetectAnomalyIndicators(input);
        var requiresDeepAnalysis = fraudProbability > 0.5 || anomalyIndicators.Count >= 3;

        string contextualReasoning = string.Empty;
        if (requiresDeepAnalysis)
        {
            contextualReasoning = await GetContextualReasoningAsync(input, fraudProbability, cancellationToken);
        }

        var score = new AnomalyScore
        {
            TransactionId = input.TransactionId,
            AccountId = input.AccountId,
            FraudProbability = fraudProbability,
            ModelConfidence = CalculateModelConfidence(fraudProbability, anomalyIndicators.Count),
            ModelVersion = "v2.1-automl-gpt4o",
            AnomalyIndicators = anomalyIndicators,
            ContextualReasoning = contextualReasoning,
            RequiresDeepAnalysis = requiresDeepAnalysis,
            ScoredAt = DateTime.UtcNow
        };

        await WriteAuditAsync(
            caseId: string.Empty,
            accountId: input.AccountId,
            action: "AnomalyScored",
            details: $"Transaction {input.TransactionId} scored. Probability: {score.FraudProbability:P2}, Indicators: {string.Join(", ", score.AnomalyIndicators)}",
            previousState: null,
            newState: $"FraudProbability={score.FraudProbability:F4}",
            correlationId: input.CorrelationId,
            cancellationToken);

        return score;
    }

    public async Task<double> ScoreFraudProbabilityAsync(NormalizedTransaction transaction, CancellationToken cancellationToken = default)
    {
        var profile = await _accountProfileRepo.GetByIdAsync(
            transaction.AccountId, transaction.AccountId, cancellationToken);

        double baseScore = 0.0;

        // Amount anomaly
        if (profile != null && profile.AverageTransactionAmount > 0)
        {
            var amountRatio = (double)(transaction.Amount / profile.AverageTransactionAmount);
            if (amountRatio > 10) baseScore += 0.3;
            else if (amountRatio > 5) baseScore += 0.2;
            else if (amountRatio > 3) baseScore += 0.1;
        }

        // High-value transaction
        if (transaction.Amount > 10000) baseScore += 0.15;
        else if (transaction.Amount > 5000) baseScore += 0.08;

        // Card-not-present risk
        if (!transaction.IsCardPresent) baseScore += 0.05;

        // Unknown device
        if (profile != null && !string.IsNullOrEmpty(transaction.DeviceFingerprint) &&
            !profile.KnownDevices.Contains(transaction.DeviceFingerprint))
        {
            baseScore += 0.15;
        }

        // Unknown location
        if (profile != null && !string.IsNullOrEmpty(transaction.Country) &&
            !profile.KnownLocations.Contains(transaction.Country))
        {
            baseScore += 0.12;
        }

        // Time-based anomaly (transactions at unusual hours)
        var hour = transaction.Timestamp.Hour;
        if (hour >= 1 && hour <= 5) baseScore += 0.08;

        // Previous flags
        if (profile != null && profile.FlagCount > 0)
        {
            baseScore += Math.Min(0.15, profile.FlagCount * 0.05);
        }

        return Math.Min(1.0, Math.Max(0.0, baseScore));
    }

    public async Task<string> GetContextualReasoningAsync(NormalizedTransaction transaction, double mlScore, CancellationToken cancellationToken = default)
    {
        var systemPrompt = PromptTemplates.AnomalyContextualReasoningSystem;
        var userPrompt = string.Format(PromptTemplates.AnomalyContextualReasoningUser,
            transaction.TransactionId,
            transaction.AccountId,
            transaction.Amount,
            transaction.Currency,
            transaction.Type,
            transaction.MerchantName,
            transaction.Country,
            transaction.IsCardPresent,
            transaction.DeviceFingerprint,
            mlScore);

        return await _openAIService.GetCompletionAsync(systemPrompt, userPrompt, cancellationToken);
    }

    private static List<string> DetectAnomalyIndicators(NormalizedTransaction transaction)
    {
        var indicators = new List<string>();

        if (transaction.Amount > 5000) indicators.Add("HIGH_VALUE_TRANSACTION");
        if (!transaction.IsCardPresent) indicators.Add("CARD_NOT_PRESENT");
        if (string.IsNullOrEmpty(transaction.DeviceFingerprint)) indicators.Add("MISSING_DEVICE_FINGERPRINT");

        var hour = transaction.Timestamp.Hour;
        if (hour >= 1 && hour <= 5) indicators.Add("UNUSUAL_HOUR");

        if (transaction.Type == Domain.Enums.TransactionType.International) indicators.Add("INTERNATIONAL_TRANSACTION");
        if (transaction.Type == Domain.Enums.TransactionType.CardNotPresent) indicators.Add("CNP_TRANSACTION");

        return indicators;
    }

    private static double CalculateModelConfidence(double fraudProbability, int indicatorCount)
    {
        if (fraudProbability > 0.8 && indicatorCount >= 3) return 0.95;
        if (fraudProbability > 0.6 && indicatorCount >= 2) return 0.85;
        if (fraudProbability < 0.2 && indicatorCount <= 1) return 0.90;
        return 0.70;
    }
}
