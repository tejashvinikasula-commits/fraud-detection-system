namespace FraudDetection.Agents.Decision;

using System.Text.Json;
using FraudDetection.Agents.Common;
using FraudDetection.Domain.Enums;
using FraudDetection.Domain.Interfaces;
using FraudDetection.Domain.ValueObjects;
using Microsoft.Extensions.Logging;

public class DecisionAgent : AgentBase, IDecisionAgent
{
    private readonly IOpenAIService _openAIService;
    private readonly ISearchService _searchService;

    public override string AgentName => "DecisionAgent";

    public DecisionAgent(
        ILogger<DecisionAgent> logger,
        IAuditRepository auditRepository,
        IOpenAIService openAIService,
        ISearchService searchService)
        : base(logger, auditRepository)
    {
        _openAIService = openAIService;
        _searchService = searchService;
    }

    public async Task<DecisionResult> ExecuteAsync(
        (NormalizedTransaction Transaction, AnomalyScore AnomalyScore, CompositeRiskScore RiskScore) input,
        CancellationToken cancellationToken = default)
    {
        var (transaction, anomalyScore, riskScore) = input;

        Logger.LogInformation("[{Agent}] Making decision for account {AccountId}, transaction {TransactionId}, risk level: {RiskLevel}",
            AgentName, transaction.AccountId, transaction.TransactionId, riskScore.RiskLevel);

        // RAG: Retrieve similar past fraud cases from Azure AI Search
        var similarCases = await RetrieveSimilarCasesAsync(transaction.AccountId, riskScore, cancellationToken);
        var casePrecedentsText = similarCases.Count > 0
            ? string.Join("\n", similarCases)
            : "No similar past cases found.";

        // Build the prompt for GPT-4o decision making
        var userPrompt = string.Format(PromptTemplates.DecisionAgentUser,
            transaction.TransactionId,
            transaction.AccountId,
            transaction.Amount,
            transaction.Currency,
            transaction.Type,
            transaction.MerchantName,
            transaction.Country,
            anomalyScore.FraudProbability,
            anomalyScore.ModelConfidence,
            string.Join(", ", anomalyScore.AnomalyIndicators),
            anomalyScore.ContextualReasoning,
            riskScore.FinalScore,
            riskScore.VelocityScore,
            riskScore.GeoAnomalyScore,
            riskScore.DeviceRiskScore,
            riskScore.BehavioralScore,
            string.Join(", ", riskScore.TriggeredRules),
            riskScore.RiskLevel,
            casePrecedentsText);

        DecisionResult decision;
        try
        {
            var aiDecision = await _openAIService.GetStructuredCompletionAsync<AiDecisionResponse>(
                PromptTemplates.DecisionAgentSystem, userPrompt, cancellationToken);

            decision = new DecisionResult
            {
                AccountId = transaction.AccountId,
                TransactionId = transaction.TransactionId,
                Decision = ParseDecision(aiDecision.Decision),
                Confidence = aiDecision.Confidence,
                Reasoning = aiDecision.Reasoning,
                ChainOfThought = aiDecision.ChainOfThought,
                RetrievedCasePrecedents = similarCases,
                RequiresHumanReview = aiDecision.RequiresHumanReview,
                RecommendedActions = aiDecision.RecommendedActions,
                DecidedAt = DateTime.UtcNow
            };
        }
        catch (Exception ex)
        {
            Logger.LogWarning(ex, "[{Agent}] AI decision failed, falling back to rules-based decision", AgentName);
            decision = FallbackDecision(transaction, anomalyScore, riskScore, similarCases);
        }

        await WriteAuditAsync(
            caseId: string.Empty,
            accountId: transaction.AccountId,
            action: "DecisionMade",
            details: $"Decision: {decision.Decision}, Confidence: {decision.Confidence:P2}, Reasoning: {decision.Reasoning}",
            previousState: null,
            newState: $"Decision={decision.Decision}",
            correlationId: transaction.CorrelationId,
            cancellationToken);

        return decision;
    }

    public async Task<List<string>> RetrieveSimilarCasesAsync(string accountId, CompositeRiskScore riskScore, CancellationToken cancellationToken = default)
    {
        try
        {
            var query = $"fraud case risk level {riskScore.RiskLevel} factors {string.Join(" ", riskScore.RiskFactors)}";
            var searchResults = await _searchService.SearchAsync(query, topK: 3, cancellationToken);
            return searchResults.Select(r => r.Content).ToList();
        }
        catch (Exception ex)
        {
            Logger.LogWarning(ex, "[{Agent}] Failed to retrieve similar cases from search index", AgentName);
            return new List<string>();
        }
    }

    private static FraudDecision ParseDecision(string decision) => decision?.ToLowerInvariant() switch
    {
        "monitor" => FraudDecision.Monitor,
        "flag" => FraudDecision.Flag,
        "suspend" => FraudDecision.Suspend,
        "close" => FraudDecision.Close,
        _ => FraudDecision.Flag
    };

    private static DecisionResult FallbackDecision(
        NormalizedTransaction transaction, AnomalyScore anomalyScore,
        CompositeRiskScore riskScore, List<string> precedents)
    {
        var decision = riskScore.FinalScore switch
        {
            > 0.85 => FraudDecision.Close,
            > 0.6 => FraudDecision.Suspend,
            > 0.3 => FraudDecision.Flag,
            _ => FraudDecision.Monitor
        };

        return new DecisionResult
        {
            AccountId = transaction.AccountId,
            TransactionId = transaction.TransactionId,
            Decision = decision,
            Confidence = 0.6,
            Reasoning = $"Rules-based fallback decision. Risk score: {riskScore.FinalScore:F4}, Risk level: {riskScore.RiskLevel}",
            ChainOfThought = "AI decision unavailable. Applied deterministic rules based on composite risk score thresholds.",
            RetrievedCasePrecedents = precedents,
            RequiresHumanReview = decision >= FraudDecision.Suspend,
            RecommendedActions = GetFallbackActions(decision),
            DecidedAt = DateTime.UtcNow
        };
    }

    private static List<string> GetFallbackActions(FraudDecision decision) => decision switch
    {
        FraudDecision.Close => new List<string> { "FreezeAccount", "TriggerKycReVerification", "NotifyCustomer", "CreateFraudCase", "GenerateReport" },
        FraudDecision.Suspend => new List<string> { "FreezeAccount", "TriggerKycReVerification", "NotifyCustomer", "CreateReviewTask" },
        FraudDecision.Flag => new List<string> { "EnhanceMonitoring", "NotifyCustomer" },
        _ => new List<string> { "ContinueMonitoring" }
    };
}

internal class AiDecisionResponse
{
    public string Decision { get; set; } = "Flag";
    public double Confidence { get; set; }
    public string Reasoning { get; set; } = string.Empty;
    public string ChainOfThought { get; set; } = string.Empty;
    public bool RequiresHumanReview { get; set; }
    public List<string> RecommendedActions { get; set; } = new();
}
