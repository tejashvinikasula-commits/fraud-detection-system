namespace FraudDetection.Infrastructure.Configuration;

public class AzureSettings
{
    public const string SectionName = "Azure";

    public string KeyVaultUrl { get; set; } = string.Empty;
    public CosmosDbSettings CosmosDb { get; set; } = new();
    public ServiceBusSettings ServiceBus { get; set; } = new();
    public EventHubSettings EventHub { get; set; } = new();
    public OpenAISettings OpenAI { get; set; } = new();
    public SearchSettings Search { get; set; } = new();
    public StorageSettings Storage { get; set; } = new();
    public CommunicationSettings Communication { get; set; } = new();
    public SqlSettings Sql { get; set; } = new();
    public ApplicationInsightsSettings ApplicationInsights { get; set; } = new();
}

public class CosmosDbSettings
{
    public string Endpoint { get; set; } = string.Empty;
    public string DatabaseName { get; set; } = "FraudDetection";
    public string AccountProfilesContainer { get; set; } = "AccountProfiles";
    public string RiskAssessmentsContainer { get; set; } = "RiskAssessments";
    public string FraudCasesContainer { get; set; } = "FraudCases";
    public string ReviewTasksContainer { get; set; } = "ReviewTasks";
}

public class ServiceBusSettings
{
    public string ConnectionString { get; set; } = string.Empty;
    public string TransactionQueueName { get; set; } = "transaction-ingestion";
    public string FraudAlertQueueName { get; set; } = "fraud-alerts";
    public string ActionQueueName { get; set; } = "action-execution";
    public string DeadLetterQueueName { get; set; } = "dead-letter";
}

public class EventHubSettings
{
    public string ConnectionString { get; set; } = string.Empty;
    public string HubName { get; set; } = "transactions";
    public string ConsumerGroup { get; set; } = "$Default";
}

public class OpenAISettings
{
    public string Endpoint { get; set; } = string.Empty;
    public string DeploymentName { get; set; } = "gpt-4o";
    public string ApiVersion { get; set; } = "2024-08-01-preview";
    public int MaxTokens { get; set; } = 4096;
    public double Temperature { get; set; } = 0.1;
}

public class SearchSettings
{
    public string Endpoint { get; set; } = string.Empty;
    public string IndexName { get; set; } = "fraud-cases-index";
}

public class StorageSettings
{
    public string ConnectionString { get; set; } = string.Empty;
    public string FraudReportsContainer { get; set; } = "fraud-reports";
    public string ArchiveContainer { get; set; } = "fraud-archive";
}

public class CommunicationSettings
{
    public string ConnectionString { get; set; } = string.Empty;
    public string SenderEmail { get; set; } = "fraud-alerts@contoso.com";
    public string SenderPhone { get; set; } = string.Empty;
}

public class SqlSettings
{
    public string ConnectionString { get; set; } = string.Empty;
}

public class ApplicationInsightsSettings
{
    public string ConnectionString { get; set; } = string.Empty;
}
