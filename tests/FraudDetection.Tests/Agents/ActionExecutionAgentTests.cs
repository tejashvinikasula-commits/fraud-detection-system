namespace FraudDetection.Tests.Agents;

using FraudDetection.Agents.ActionExecution;
using FraudDetection.Domain.Entities;
using FraudDetection.Domain.Enums;
using FraudDetection.Domain.Interfaces;
using FraudDetection.Domain.ValueObjects;
using Microsoft.Extensions.Logging;
using Moq;

public class ActionExecutionAgentTests
{
    private readonly Mock<ILogger<ActionExecutionAgent>> _loggerMock;
    private readonly Mock<IAuditRepository> _auditRepoMock;
    private readonly Mock<ICosmosDbRepository<AccountProfile>> _accountProfileRepoMock;
    private readonly Mock<ICosmosDbRepository<FraudCase>> _fraudCaseRepoMock;
    private readonly Mock<INotificationService> _notificationServiceMock;
    private readonly Mock<IBlobStorageService> _blobStorageServiceMock;
    private readonly ActionExecutionAgent _agent;

    public ActionExecutionAgentTests()
    {
        _loggerMock = new Mock<ILogger<ActionExecutionAgent>>();
        _auditRepoMock = new Mock<IAuditRepository>();
        _accountProfileRepoMock = new Mock<ICosmosDbRepository<AccountProfile>>();
        _fraudCaseRepoMock = new Mock<ICosmosDbRepository<FraudCase>>();
        _notificationServiceMock = new Mock<INotificationService>();
        _blobStorageServiceMock = new Mock<IBlobStorageService>();

        _auditRepoMock.Setup(x => x.AddAsync(It.IsAny<AuditEntry>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((AuditEntry e, CancellationToken _) => e);

        _agent = new ActionExecutionAgent(
            _loggerMock.Object, _auditRepoMock.Object,
            _accountProfileRepoMock.Object, _fraudCaseRepoMock.Object,
            _notificationServiceMock.Object, _blobStorageServiceMock.Object);
    }

    [Fact]
    public async Task FreezeAccountAsync_UpdatesAccountStatus()
    {
        var profile = new AccountProfile
        {
            AccountId = "ACC-FREEZE",
            Status = AccountStatus.Active
        };
        _accountProfileRepoMock.Setup(x => x.GetByIdAsync("ACC-FREEZE", "ACC-FREEZE", It.IsAny<CancellationToken>()))
            .ReturnsAsync(profile);
        _accountProfileRepoMock.Setup(x => x.UpsertAsync(It.IsAny<AccountProfile>(), It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((AccountProfile p, string _, CancellationToken __) => p);

        await _agent.FreezeAccountAsync("ACC-FREEZE", "Suspected fraud", "corr-1");

        _accountProfileRepoMock.Verify(x => x.UpsertAsync(
            It.Is<AccountProfile>(p => p.Status == AccountStatus.Suspended),
            It.IsAny<string>(), It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task FreezeAccountAsync_AccountNotFound_DoesNotThrow()
    {
        _accountProfileRepoMock.Setup(x => x.GetByIdAsync("MISSING", "MISSING", It.IsAny<CancellationToken>()))
            .ReturnsAsync((AccountProfile?)null);

        await _agent.FreezeAccountAsync("MISSING", "Test", "corr-2");

        _accountProfileRepoMock.Verify(x => x.UpsertAsync(
            It.IsAny<AccountProfile>(), It.IsAny<string>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task CreateFraudCaseAsync_CreatesCase_WithCorrectData()
    {
        _fraudCaseRepoMock.Setup(x => x.UpsertAsync(It.IsAny<FraudCase>(), It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((FraudCase c, string _, CancellationToken __) => c);
        _accountProfileRepoMock.Setup(x => x.GetByIdAsync("ACC-CASE", "ACC-CASE", It.IsAny<CancellationToken>()))
            .ReturnsAsync(new AccountProfile { AccountId = "ACC-CASE" });
        _accountProfileRepoMock.Setup(x => x.UpsertAsync(It.IsAny<AccountProfile>(), It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((AccountProfile p, string _, CancellationToken __) => p);

        var decision = new DecisionResult
        {
            AccountId = "ACC-CASE",
            Decision = FraudDecision.Suspend,
            Reasoning = "High risk detected",
            RequiresHumanReview = true
        };
        var transaction = new NormalizedTransaction
        {
            TransactionId = Guid.NewGuid(),
            AccountId = "ACC-CASE"
        };
        var riskScore = new CompositeRiskScore
        {
            RiskLevel = RiskLevel.High,
            FinalScore = 0.75
        };

        var result = await _agent.CreateFraudCaseAsync(decision, transaction, riskScore, "corr-3");

        Assert.Equal("ACC-CASE", result.AccountId);
        Assert.Equal(FraudDecision.Suspend, result.Decision);
        Assert.Equal(RiskLevel.High, result.RiskLevel);
        Assert.StartsWith("FC-", result.CaseNumber);
    }

    [Fact]
    public async Task NotifyCustomerAsync_SendsEmailAndSms()
    {
        var profile = new AccountProfile
        {
            AccountId = "ACC-NOTIFY",
            Email = "test@example.com",
            PhoneNumber = "+1234567890",
            CustomerName = "John Doe"
        };
        _accountProfileRepoMock.Setup(x => x.GetByIdAsync("ACC-NOTIFY", "ACC-NOTIFY", It.IsAny<CancellationToken>()))
            .ReturnsAsync(profile);

        await _agent.NotifyCustomerAsync("ACC-NOTIFY", "Security Alert", "Suspicious activity detected");

        _notificationServiceMock.Verify(x => x.SendEmailAsync(
            "test@example.com", "Security Alert", It.IsAny<string>(), It.IsAny<CancellationToken>()), Times.Once);
        _notificationServiceMock.Verify(x => x.SendSmsAsync(
            "+1234567890", It.IsAny<string>(), It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public void AgentName_ReturnsCorrectName()
    {
        Assert.Equal("ActionExecutionAgent", _agent.AgentName);
    }
}
