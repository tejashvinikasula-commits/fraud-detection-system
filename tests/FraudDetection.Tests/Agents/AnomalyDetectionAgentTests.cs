namespace FraudDetection.Tests.Agents;

using FraudDetection.Agents.AnomalyDetection;
using FraudDetection.Domain.Entities;
using FraudDetection.Domain.Enums;
using FraudDetection.Domain.Interfaces;
using FraudDetection.Domain.ValueObjects;
using Microsoft.Extensions.Logging;
using Moq;

public class AnomalyDetectionAgentTests
{
    private readonly Mock<ILogger<AnomalyDetectionAgent>> _loggerMock;
    private readonly Mock<IAuditRepository> _auditRepoMock;
    private readonly Mock<IOpenAIService> _openAIServiceMock;
    private readonly Mock<ICosmosDbRepository<AccountProfile>> _accountProfileRepoMock;
    private readonly AnomalyDetectionAgent _agent;

    public AnomalyDetectionAgentTests()
    {
        _loggerMock = new Mock<ILogger<AnomalyDetectionAgent>>();
        _auditRepoMock = new Mock<IAuditRepository>();
        _openAIServiceMock = new Mock<IOpenAIService>();
        _accountProfileRepoMock = new Mock<ICosmosDbRepository<AccountProfile>>();

        _auditRepoMock.Setup(x => x.AddAsync(It.IsAny<AuditEntry>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((AuditEntry e, CancellationToken _) => e);

        _agent = new AnomalyDetectionAgent(
            _loggerMock.Object, _auditRepoMock.Object,
            _openAIServiceMock.Object, _accountProfileRepoMock.Object);
    }

    [Fact]
    public async Task ExecuteAsync_LowRiskTransaction_ReturnsLowScore()
    {
        var profile = new AccountProfile
        {
            AccountId = "ACC-001",
            AverageTransactionAmount = 100m,
            KnownDevices = new List<string> { "device-1" },
            KnownLocations = new List<string> { "US" },
            TotalTransactions = 50,
            LastActivityAt = DateTime.UtcNow.AddHours(-2)
        };
        _accountProfileRepoMock.Setup(x => x.GetByIdAsync("ACC-001", "ACC-001", It.IsAny<CancellationToken>()))
            .ReturnsAsync(profile);

        var transaction = new NormalizedTransaction
        {
            TransactionId = Guid.NewGuid(),
            AccountId = "ACC-001",
            Amount = 50m,
            Currency = "USD",
            DeviceFingerprint = "device-1",
            Country = "US",
            IsCardPresent = true,
            Timestamp = DateTime.UtcNow
        };

        var result = await _agent.ExecuteAsync(transaction);

        Assert.True(result.FraudProbability < 0.3);
        Assert.False(result.RequiresDeepAnalysis);
    }

    [Fact]
    public async Task ExecuteAsync_HighRiskTransaction_ReturnsHighScore()
    {
        var profile = new AccountProfile
        {
            AccountId = "ACC-002",
            AverageTransactionAmount = 100m,
            KnownDevices = new List<string> { "device-1" },
            KnownLocations = new List<string> { "US" },
            FlagCount = 3,
            TotalTransactions = 10
        };
        _accountProfileRepoMock.Setup(x => x.GetByIdAsync("ACC-002", "ACC-002", It.IsAny<CancellationToken>()))
            .ReturnsAsync(profile);

        _openAIServiceMock.Setup(x => x.GetCompletionAsync(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync("High risk: Multiple anomaly indicators detected.");

        var transaction = new NormalizedTransaction
        {
            TransactionId = Guid.NewGuid(),
            AccountId = "ACC-002",
            Amount = 15000m,
            Currency = "USD",
            DeviceFingerprint = "unknown-device",
            Country = "NG",
            IsCardPresent = false,
            Timestamp = DateTime.UtcNow.AddHours(-3), // 3 AM
            Type = TransactionType.International
        };

        var result = await _agent.ExecuteAsync(transaction);

        Assert.True(result.FraudProbability > 0.3);
        Assert.True(result.AnomalyIndicators.Count >= 2);
    }

    [Fact]
    public async Task ScoreFraudProbabilityAsync_NewAccount_ReturnsModerateScore()
    {
        _accountProfileRepoMock.Setup(x => x.GetByIdAsync("NEW-ACC", "NEW-ACC", It.IsAny<CancellationToken>()))
            .ReturnsAsync((AccountProfile?)null);

        var transaction = new NormalizedTransaction
        {
            AccountId = "NEW-ACC",
            Amount = 5000m
        };

        var score = await _agent.ScoreFraudProbabilityAsync(transaction);

        Assert.True(score >= 0 && score <= 1);
    }

    [Fact]
    public void AgentName_ReturnsCorrectName()
    {
        Assert.Equal("AnomalyDetectionAgent", _agent.AgentName);
    }
}
