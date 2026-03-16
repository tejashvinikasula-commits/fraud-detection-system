namespace FraudDetection.Tests.Agents;

using FraudDetection.Agents.Decision;
using FraudDetection.Domain.Entities;
using FraudDetection.Domain.Enums;
using FraudDetection.Domain.Interfaces;
using FraudDetection.Domain.ValueObjects;
using Microsoft.Extensions.Logging;
using Moq;

public class DecisionAgentTests
{
    private readonly Mock<ILogger<DecisionAgent>> _loggerMock;
    private readonly Mock<IAuditRepository> _auditRepoMock;
    private readonly Mock<IOpenAIService> _openAIServiceMock;
    private readonly Mock<ISearchService> _searchServiceMock;
    private readonly DecisionAgent _agent;

    public DecisionAgentTests()
    {
        _loggerMock = new Mock<ILogger<DecisionAgent>>();
        _auditRepoMock = new Mock<IAuditRepository>();
        _openAIServiceMock = new Mock<IOpenAIService>();
        _searchServiceMock = new Mock<ISearchService>();

        _auditRepoMock.Setup(x => x.AddAsync(It.IsAny<AuditEntry>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((AuditEntry e, CancellationToken _) => e);

        _searchServiceMock.Setup(x => x.SearchAsync(It.IsAny<string>(), It.IsAny<int>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new List<SearchResult>());

        _agent = new DecisionAgent(
            _loggerMock.Object, _auditRepoMock.Object,
            _openAIServiceMock.Object, _searchServiceMock.Object);
    }

    [Fact]
    public async Task ExecuteAsync_WhenAIFails_FallsBackToRulesBasedDecision()
    {
        _openAIServiceMock.Setup(x => x.GetStructuredCompletionAsync<It.IsAnyType>(
            It.IsAny<string>(), It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new InvalidOperationException("AI service unavailable"));

        var transaction = new NormalizedTransaction
        {
            TransactionId = Guid.NewGuid(),
            AccountId = "ACC-FALLBACK",
            Amount = 100m,
            CorrelationId = "test-corr"
        };
        var anomalyScore = new AnomalyScore { FraudProbability = 0.9, AnomalyIndicators = new List<string> { "HIGH_VALUE" } };
        var riskScore = new CompositeRiskScore
        {
            FinalScore = 0.9,
            RiskLevel = RiskLevel.Critical,
            RiskFactors = new List<string> { "CRITICAL" },
            TriggeredRules = new List<string> { "R001" }
        };

        var result = await _agent.ExecuteAsync((transaction, anomalyScore, riskScore));

        Assert.Equal(FraudDecision.Close, result.Decision);
        Assert.True(result.RequiresHumanReview);
        Assert.Contains("fallback", result.ChainOfThought, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task RetrieveSimilarCasesAsync_WhenSearchFails_ReturnsEmptyList()
    {
        _searchServiceMock.Setup(x => x.SearchAsync(It.IsAny<string>(), It.IsAny<int>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new Exception("Search unavailable"));

        var riskScore = new CompositeRiskScore
        {
            RiskLevel = RiskLevel.High,
            RiskFactors = new List<string> { "GEO_ANOMALY" }
        };

        var result = await _agent.RetrieveSimilarCasesAsync("ACC-001", riskScore);

        Assert.Empty(result);
    }

    [Fact]
    public void AgentName_ReturnsCorrectName()
    {
        Assert.Equal("DecisionAgent", _agent.AgentName);
    }
}
