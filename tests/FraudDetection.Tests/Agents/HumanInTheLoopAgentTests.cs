namespace FraudDetection.Tests.Agents;

using FraudDetection.Agents.HumanInTheLoop;
using FraudDetection.Domain.Entities;
using FraudDetection.Domain.Enums;
using FraudDetection.Domain.Interfaces;
using FraudDetection.Domain.ValueObjects;
using Microsoft.Extensions.Logging;
using Moq;

public class HumanInTheLoopAgentTests
{
    private readonly Mock<ILogger<HumanInTheLoopAgent>> _loggerMock;
    private readonly Mock<IAuditRepository> _auditRepoMock;
    private readonly Mock<ICosmosDbRepository<ReviewTask>> _reviewTaskRepoMock;
    private readonly Mock<ICosmosDbRepository<FraudCase>> _fraudCaseRepoMock;
    private readonly HumanInTheLoopAgent _agent;

    public HumanInTheLoopAgentTests()
    {
        _loggerMock = new Mock<ILogger<HumanInTheLoopAgent>>();
        _auditRepoMock = new Mock<IAuditRepository>();
        _reviewTaskRepoMock = new Mock<ICosmosDbRepository<ReviewTask>>();
        _fraudCaseRepoMock = new Mock<ICosmosDbRepository<FraudCase>>();

        _auditRepoMock.Setup(x => x.AddAsync(It.IsAny<AuditEntry>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((AuditEntry e, CancellationToken _) => e);
        _reviewTaskRepoMock.Setup(x => x.UpsertAsync(It.IsAny<ReviewTask>(), It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((ReviewTask t, string _, CancellationToken __) => t);
        _fraudCaseRepoMock.Setup(x => x.UpsertAsync(It.IsAny<FraudCase>(), It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((FraudCase c, string _, CancellationToken __) => c);

        _agent = new HumanInTheLoopAgent(
            _loggerMock.Object, _auditRepoMock.Object,
            _reviewTaskRepoMock.Object, _fraudCaseRepoMock.Object);
    }

    [Fact]
    public async Task CreateReviewTaskAsync_CreatesTask_WithCorrectPriority()
    {
        var fraudCase = new FraudCase
        {
            Id = Guid.NewGuid(),
            AccountId = "ACC-REVIEW",
            CaseNumber = "FC-20240101-ABCD1234",
            RiskLevel = RiskLevel.Critical,
            RiskScore = 0.92
        };
        var decision = new DecisionResult
        {
            Decision = FraudDecision.Close,
            Confidence = 0.85,
            Reasoning = "Critical risk detected"
        };

        var result = await _agent.CreateReviewTaskAsync(fraudCase, decision, "instance-123");

        Assert.Equal(RiskLevel.Critical, result.Priority);
        Assert.Equal(ReviewStatus.Pending, result.Status);
        Assert.Equal("instance-123", result.OrchestratorInstanceId);
        Assert.Contains("FC-20240101-ABCD1234", result.Title);
    }

    [Fact]
    public async Task GetPendingReviewsAsync_QueriesCorrectly()
    {
        var pendingTasks = new List<ReviewTask>
        {
            new() { Id = Guid.NewGuid(), Status = ReviewStatus.Pending },
            new() { Id = Guid.NewGuid(), Status = ReviewStatus.Pending }
        };
        _reviewTaskRepoMock.Setup(x => x.QueryAsync(It.IsAny<string>(), It.IsAny<Dictionary<string, object>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(pendingTasks);

        var result = await _agent.GetPendingReviewsAsync();

        Assert.Equal(2, result.Count);
    }

    [Fact]
    public void AgentName_ReturnsCorrectName()
    {
        Assert.Equal("HumanInTheLoopAgent", _agent.AgentName);
    }
}
