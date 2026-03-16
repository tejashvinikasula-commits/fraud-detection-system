namespace FraudDetection.Api.Configuration;

using Azure.Identity;
using Azure.AI.OpenAI;
using Azure.Communication.Email;
using Azure.Communication.Sms;
using Azure.Messaging.ServiceBus;
using Azure.Search.Documents;
using Azure.Storage.Blobs;
using FraudDetection.Agents.ActionExecution;
using FraudDetection.Agents.AnomalyDetection;
using FraudDetection.Agents.Closure;
using FraudDetection.Agents.Decision;
using FraudDetection.Agents.HumanInTheLoop;
using FraudDetection.Agents.Ingestion;
using FraudDetection.Agents.RiskScoring;
using FraudDetection.Domain.Entities;
using FraudDetection.Domain.Interfaces;
using FraudDetection.Infrastructure.Configuration;
using FraudDetection.Infrastructure.Persistence;
using FraudDetection.Infrastructure.Services.Azure;
using FraudDetection.Infrastructure.Services.Communication;
using FraudDetection.Infrastructure.Services.ML;
using FraudDetection.Infrastructure.Services.Search;
using Microsoft.Azure.Cosmos;
using Microsoft.EntityFrameworkCore;

public static class DependencyInjection
{
    public static IServiceCollection AddFraudDetectionServices(this IServiceCollection services, IConfiguration configuration)
    {
        var azureSettings = configuration.GetSection(AzureSettings.SectionName).Get<AzureSettings>()
            ?? new AzureSettings();

        services.Configure<AzureSettings>(configuration.GetSection(AzureSettings.SectionName));

        // Azure Clients (using Managed Identity)
        var credential = new DefaultAzureCredential();

        // Cosmos DB
        if (!string.IsNullOrEmpty(azureSettings.CosmosDb.Endpoint))
        {
            services.AddSingleton(sp =>
            {
                var client = new CosmosClient(azureSettings.CosmosDb.Endpoint, credential);
                return client;
            });

            services.AddSingleton<ICosmosDbRepository<AccountProfile>>(sp =>
            {
                var client = sp.GetRequiredService<CosmosClient>();
                var container = client.GetContainer(
                    azureSettings.CosmosDb.DatabaseName,
                    azureSettings.CosmosDb.AccountProfilesContainer);
                return new CosmosDbRepository<AccountProfile>(
                    container, sp.GetRequiredService<ILogger<CosmosDbRepository<AccountProfile>>>());
            });

            services.AddSingleton<ICosmosDbRepository<FraudCase>>(sp =>
            {
                var client = sp.GetRequiredService<CosmosClient>();
                var container = client.GetContainer(
                    azureSettings.CosmosDb.DatabaseName,
                    azureSettings.CosmosDb.FraudCasesContainer);
                return new CosmosDbRepository<FraudCase>(
                    container, sp.GetRequiredService<ILogger<CosmosDbRepository<FraudCase>>>());
            });

            services.AddSingleton<ICosmosDbRepository<ReviewTask>>(sp =>
            {
                var client = sp.GetRequiredService<CosmosClient>();
                var container = client.GetContainer(
                    azureSettings.CosmosDb.DatabaseName,
                    azureSettings.CosmosDb.ReviewTasksContainer);
                return new CosmosDbRepository<ReviewTask>(
                    container, sp.GetRequiredService<ILogger<CosmosDbRepository<ReviewTask>>>());
            });
        }

        // Azure SQL (EF Core) - requires connection string to be configured
        services.AddDbContext<FraudDbContext>(options =>
        {
            var connectionString = azureSettings.Sql.ConnectionString;
            if (!string.IsNullOrEmpty(connectionString))
            {
                options.UseSqlServer(connectionString);
            }
        });

        // Service Bus
        if (!string.IsNullOrEmpty(azureSettings.ServiceBus.ConnectionString))
        {
            services.AddSingleton(new ServiceBusClient(azureSettings.ServiceBus.ConnectionString));
        }
        else
        {
            services.AddSingleton(sp => new ServiceBusClient("Endpoint=sb://localhost;SharedAccessKeyName=test;SharedAccessKey=test"));
        }

        // Azure OpenAI
        if (!string.IsNullOrEmpty(azureSettings.OpenAI.Endpoint))
        {
            services.AddSingleton(new AzureOpenAIClient(new Uri(azureSettings.OpenAI.Endpoint), credential));
        }

        // Azure Blob Storage
        if (!string.IsNullOrEmpty(azureSettings.Storage.ConnectionString))
        {
            services.AddSingleton(new BlobServiceClient(azureSettings.Storage.ConnectionString));
        }

        // Azure Communication Services
        if (!string.IsNullOrEmpty(azureSettings.Communication.ConnectionString))
        {
            services.AddSingleton(new EmailClient(azureSettings.Communication.ConnectionString));
            services.AddSingleton(new SmsClient(azureSettings.Communication.ConnectionString));
        }

        // Azure AI Search
        if (!string.IsNullOrEmpty(azureSettings.Search.Endpoint))
        {
            services.AddSingleton(new SearchClient(
                new Uri(azureSettings.Search.Endpoint),
                azureSettings.Search.IndexName,
                credential));
        }

        // Infrastructure services
        services.AddScoped<IAuditRepository, AuditRepository>();
        services.AddSingleton<IEventPublisher, ServiceBusEventPublisher>();
        services.AddSingleton<IBlobStorageService, BlobStorageService>();
        services.AddSingleton<INotificationService, NotificationService>();
        services.AddSingleton<IOpenAIService, AzureOpenAIService>();
        services.AddSingleton<ISearchService, AzureSearchService>();

        // Agents
        services.AddScoped<IIngestionAgent, IngestionAgent>();
        services.AddScoped<IAnomalyDetectionAgent, AnomalyDetectionAgent>();
        services.AddScoped<IRiskScoringAgent, RiskScoringAgent>();
        services.AddScoped<IDecisionAgent, DecisionAgent>();
        services.AddScoped<IActionExecutionAgent, ActionExecutionAgent>();
        services.AddScoped<IHumanInTheLoopAgent, HumanInTheLoopAgent>();
        services.AddScoped<IClosureAgent, ClosureAgent>();

        // MediatR
        services.AddMediatR(cfg =>
        {
            cfg.RegisterServicesFromAssembly(typeof(DependencyInjection).Assembly);
        });

        return services;
    }
}
