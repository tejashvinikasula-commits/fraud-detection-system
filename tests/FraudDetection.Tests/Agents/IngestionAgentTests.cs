namespace FraudDetection.Tests.Agents;

using FraudDetection.Agents.Ingestion;
using FraudDetection.Domain.Entities;
using FraudDetection.Domain.Enums;
using FraudDetection.Domain.Interfaces;
using Microsoft.Extensions.Logging;
using Moq;

public class IngestionAgentTests
{
    private readonly Mock<ILogger<IngestionAgent>> _loggerMock;
    private readonly Mock<IAuditRepository> _auditRepoMock;
    private readonly IngestionAgent _agent;

    public IngestionAgentTests()
    {
        _loggerMock = new Mock<ILogger<IngestionAgent>>();
        _auditRepoMock = new Mock<IAuditRepository>();
        _auditRepoMock.Setup(x => x.AddAsync(It.IsAny<AuditEntry>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((AuditEntry e, CancellationToken _) => e);
        _agent = new IngestionAgent(_loggerMock.Object, _auditRepoMock.Object);
    }

    [Fact]
    public async Task ExecuteAsync_NormalizesTransaction_Successfully()
    {
        var transaction = new Transaction
        {
            Id = Guid.NewGuid(),
            AccountId = "  acc-123  ",
            Amount = 500.00m,
            Currency = "usd",
            Type = TransactionType.Purchase,
            MerchantName = "Test Merchant",
            GeoLocation = "40.7128,-74.0060",
            Country = "us",
            IsCardPresent = true
        };

        var result = await _agent.ExecuteAsync(transaction);

        Assert.Equal("ACC-123", result.AccountId);
        Assert.Equal("USD", result.Currency);
        Assert.Equal("US", result.Country);
        Assert.Equal(500.00m, result.Amount);
        Assert.Equal(40.7128, result.Latitude, 4);
        Assert.Equal(-74.0060, result.Longitude, 4);
        Assert.NotEmpty(result.CorrelationId);
    }

    [Fact]
    public async Task ExecuteAsync_HandlesNegativeAmount()
    {
        var transaction = new Transaction
        {
            AccountId = "acc-456",
            Amount = -250.00m
        };

        var result = await _agent.ExecuteAsync(transaction);

        Assert.Equal(250.00m, result.Amount);
    }

    [Fact]
    public async Task ExecuteAsync_HandlesEmptyGeoLocation()
    {
        var transaction = new Transaction
        {
            AccountId = "acc-789",
            GeoLocation = ""
        };

        var result = await _agent.ExecuteAsync(transaction);

        Assert.Equal(0, result.Latitude);
        Assert.Equal(0, result.Longitude);
    }

    [Fact]
    public async Task ExecuteAsync_WritesAuditEntry()
    {
        var transaction = new Transaction
        {
            AccountId = "acc-audit",
            Amount = 100m
        };

        await _agent.ExecuteAsync(transaction);

        _auditRepoMock.Verify(x => x.AddAsync(
            It.Is<AuditEntry>(a => a.AgentName == "IngestionAgent" && a.Action == "TransactionIngested"),
            It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public void AgentName_ReturnsCorrectName()
    {
        Assert.Equal("IngestionAgent", _agent.AgentName);
    }
}
