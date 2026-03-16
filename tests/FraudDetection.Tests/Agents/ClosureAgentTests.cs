namespace FraudDetection.Tests.Agents;

using FraudDetection.Agents.Closure;
using FraudDetection.Domain.Entities;
using FraudDetection.Domain.Enums;
using FraudDetection.Domain.Interfaces;
using Microsoft.Extensions.Logging;
using Moq;

public class ClosureAgentTests
{
    private readonly Mock<ILogger<ClosureAgent>> _loggerMock;
    private readonly Mock<IAuditRepository> _auditRepoMock;
    private readonly Mock<ICosmosDbRepository<AccountProfile>> _accountProfileRepoMock;
    private readonly Mock<ICosmosDbRepository<FraudCase>> _fraudCaseRepoMock;
    private readonly Mock<IBlobStorageService> _blobStorageServiceMock;
    private readonly Mock<IEventPublisher> _eventPublisherMock;
    private readonly Mock<IOpenAIService> _openAIServiceMock;
    private readonly ClosureAgent _agent;

    public ClosureAgentTests()
    {
        _loggerMock = new Mock<ILogger<ClosureAgent>>();
        _auditRepoMock = new Mock<IAuditRepository>();
        _accountProfileRepoMock = new Mock<ICosmosDbRepository<AccountProfile>>();
        _fraudCaseRepoMock = new Mock<ICosmosDbRepository<FraudCase>>();
        _blobStorageServiceMock = new Mock<IBlobStorageService>();
        _eventPublisherMock = new Mock<IEventPublisher>();
        _openAIServiceMock = new Mock<IOpenAIService>();

        _auditRepoMock.Setup(x => x.AddAsync(It.IsAny<AuditEntry>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((AuditEntry e, CancellationToken _) => e);

        _agent = new ClosureAgent(
            _loggerMock.Object, _auditRepoMock.Object,
            _accountProfileRepoMock.Object, _fraudCaseRepoMock.Object,
            _blobStorageServiceMock.Object, _eventPublisherMock.Object,
            _openAIServiceMock.Object);
    }

    [Fact]
    public async Task CloseAccountAsync_ClosesActiveAccount()
    {
        var profile = new AccountProfile
        {
            AccountId = "ACC-CLOSE",
            Status = AccountStatus.Suspended
        };
        _accountProfileRepoMock.Setup(x => x.GetByIdAsync("ACC-CLOSE", "ACC-CLOSE", It.IsAny<CancellationToken>()))
            .ReturnsAsync(profile);
        _accountProfileRepoMock.Setup(x => x.UpsertAsync(It.IsAny<AccountProfile>(), It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((AccountProfile p, string _, CancellationToken __) => p);
        _fraudCaseRepoMock.Setup(x => x.QueryAsync(It.IsAny<string>(), It.IsAny<Dictionary<string, object>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new List<FraudCase>());

        var caseId = Guid.NewGuid();
        await _agent.CloseAccountAsync("ACC-CLOSE", caseId, "Confirmed fraud", "corr-1");

        _accountProfileRepoMock.Verify(x => x.UpsertAsync(
            It.Is<AccountProfile>(p => p.Status == AccountStatus.Closed),
            It.IsAny<string>(), It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task CloseAccountAsync_AlreadyClosed_IsIdempotent()
    {
        var profile = new AccountProfile
        {
            AccountId = "ACC-CLOSED",
            Status = AccountStatus.Closed
        };
        _accountProfileRepoMock.Setup(x => x.GetByIdAsync("ACC-CLOSED", "ACC-CLOSED", It.IsAny<CancellationToken>()))
            .ReturnsAsync(profile);

        await _agent.CloseAccountAsync("ACC-CLOSED", Guid.NewGuid(), "Already closed", "corr-2");

        _accountProfileRepoMock.Verify(x => x.UpsertAsync(
            It.IsAny<AccountProfile>(), It.IsAny<string>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task GenerateFraudReportAsync_GeneratesReport()
    {
        _openAIServiceMock.Setup(x => x.GetCompletionAsync(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync("AI-generated fraud summary for testing.");

        var fraudCase = new FraudCase
        {
            CaseNumber = "FC-TEST-001",
            AccountId = "ACC-RPT",
            Decision = FraudDecision.Close,
            RiskLevel = RiskLevel.Critical,
            RiskScore = 0.95,
            DecisionReasoning = "Confirmed fraud",
            RelatedTransactionIds = new List<Guid> { Guid.NewGuid() },
            AuditTrail = new List<AuditEntry>()
        };

        var report = await _agent.GenerateFraudReportAsync(fraudCase);

        Assert.NotNull(report);
        Assert.True(report.Length > 0);
    }

    [Fact]
    public async Task PublishClosureSummaryAsync_PublishesEvent()
    {
        var fraudCase = new FraudCase
        {
            Id = Guid.NewGuid(),
            AccountId = "ACC-PUB",
            CaseNumber = "FC-PUB-001",
            DecisionReasoning = "Test closure"
        };

        await _agent.PublishClosureSummaryAsync(fraudCase);

        _eventPublisherMock.Verify(x => x.PublishAsync(
            It.IsAny<Domain.Events.AccountClosedEvent>(),
            "account-closures",
            It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public void AgentName_ReturnsCorrectName()
    {
        Assert.Equal("ClosureAgent", _agent.AgentName);
    }
}
