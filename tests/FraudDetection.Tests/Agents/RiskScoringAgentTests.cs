namespace FraudDetection.Tests.Agents;

using FraudDetection.Agents.RiskScoring;
using FraudDetection.Domain.Entities;
using FraudDetection.Domain.Enums;
using FraudDetection.Domain.Interfaces;
using FraudDetection.Domain.ValueObjects;
using Microsoft.Extensions.Logging;
using Moq;

public class RiskScoringAgentTests
{
    private readonly Mock<ILogger<RiskScoringAgent>> _loggerMock;
    private readonly Mock<IAuditRepository> _auditRepoMock;
    private readonly Mock<ICosmosDbRepository<AccountProfile>> _accountProfileRepoMock;
    private readonly RiskScoringAgent _agent;

    public RiskScoringAgentTests()
    {
        _loggerMock = new Mock<ILogger<RiskScoringAgent>>();
        _auditRepoMock = new Mock<IAuditRepository>();
        _accountProfileRepoMock = new Mock<ICosmosDbRepository<AccountProfile>>();

        _auditRepoMock.Setup(x => x.AddAsync(It.IsAny<AuditEntry>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((AuditEntry e, CancellationToken _) => e);

        _agent = new RiskScoringAgent(
            _loggerMock.Object, _auditRepoMock.Object, _accountProfileRepoMock.Object);
    }

    [Fact]
    public async Task ExecuteAsync_LowRiskInputs_ReturnsLowRiskLevel()
    {
        var profile = new AccountProfile
        {
            AccountId = "ACC-LOW",
            KnownDevices = new List<string> { "dev-1" },
            KnownLocations = new List<string> { "US" },
            PrimaryCountry = "US",
            LastActivityAt = DateTime.UtcNow.AddHours(-5),
            TotalTransactions = 100,
            CreatedAt = DateTime.UtcNow.AddYears(-2)
        };
        _accountProfileRepoMock.Setup(x => x.GetByIdAsync("ACC-LOW", "ACC-LOW", It.IsAny<CancellationToken>()))
            .ReturnsAsync(profile);

        var transaction = new NormalizedTransaction
        {
            TransactionId = Guid.NewGuid(),
            AccountId = "ACC-LOW",
            Amount = 50m,
            Country = "US",
            DeviceFingerprint = "dev-1",
            IsCardPresent = true,
            CorrelationId = "test-corr"
        };
        var anomalyScore = new AnomalyScore
        {
            FraudProbability = 0.05,
            AnomalyIndicators = new List<string>()
        };

        var result = await _agent.ExecuteAsync((transaction, anomalyScore));

        Assert.Equal(RiskLevel.Low, result.RiskLevel);
        Assert.True(result.FinalScore < 0.3);
    }

    [Fact]
    public async Task CalculateVelocityScoreAsync_RapidTransactions_ReturnsHighScore()
    {
        var profile = new AccountProfile
        {
            AccountId = "ACC-VEL",
            LastActivityAt = DateTime.UtcNow.AddMinutes(-2),
            TotalTransactions = 20
        };
        _accountProfileRepoMock.Setup(x => x.GetByIdAsync("ACC-VEL", "ACC-VEL", It.IsAny<CancellationToken>()))
            .ReturnsAsync(profile);

        var score = await _agent.CalculateVelocityScoreAsync("ACC-VEL");

        Assert.True(score >= 0.6);
    }

    [Fact]
    public async Task CalculateGeoAnomalyScoreAsync_UnknownCountry_ReturnsHighScore()
    {
        var profile = new AccountProfile
        {
            AccountId = "ACC-GEO",
            PrimaryCountry = "US",
            KnownLocations = new List<string> { "US", "CA" }
        };
        _accountProfileRepoMock.Setup(x => x.GetByIdAsync("ACC-GEO", "ACC-GEO", It.IsAny<CancellationToken>()))
            .ReturnsAsync(profile);

        var transaction = new NormalizedTransaction { AccountId = "ACC-GEO", Country = "NG" };

        var score = await _agent.CalculateGeoAnomalyScoreAsync("ACC-GEO", transaction);

        Assert.True(score >= 0.7);
    }

    [Fact]
    public async Task CalculateDeviceRiskScoreAsync_KnownDevice_ReturnsLowScore()
    {
        var profile = new AccountProfile
        {
            AccountId = "ACC-DEV",
            KnownDevices = new List<string> { "known-device-fp" }
        };
        _accountProfileRepoMock.Setup(x => x.GetByIdAsync("ACC-DEV", "ACC-DEV", It.IsAny<CancellationToken>()))
            .ReturnsAsync(profile);

        var score = await _agent.CalculateDeviceRiskScoreAsync("ACC-DEV", "known-device-fp");

        Assert.True(score < 0.1);
    }

    [Fact]
    public void AgentName_ReturnsCorrectName()
    {
        Assert.Equal("RiskScoringAgent", _agent.AgentName);
    }
}
