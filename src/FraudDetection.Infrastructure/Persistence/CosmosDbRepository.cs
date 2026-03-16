namespace FraudDetection.Infrastructure.Persistence;

using System.Net;
using FraudDetection.Domain.Interfaces;
using Microsoft.Azure.Cosmos;
using Microsoft.Extensions.Logging;

public class CosmosDbRepository<T> : ICosmosDbRepository<T> where T : class
{
    private readonly Container _container;
    private readonly ILogger<CosmosDbRepository<T>> _logger;

    public CosmosDbRepository(Container container, ILogger<CosmosDbRepository<T>> logger)
    {
        _container = container;
        _logger = logger;
    }

    public async Task<T?> GetByIdAsync(string id, string partitionKey, CancellationToken cancellationToken = default)
    {
        try
        {
            var response = await _container.ReadItemAsync<T>(id, new PartitionKey(partitionKey), cancellationToken: cancellationToken);
            return response.Resource;
        }
        catch (CosmosException ex) when (ex.StatusCode == HttpStatusCode.NotFound)
        {
            _logger.LogWarning("Document {Id} not found in container {Container}", id, _container.Id);
            return null;
        }
    }

    public async Task<T> UpsertAsync(T entity, string partitionKey, CancellationToken cancellationToken = default)
    {
        var response = await _container.UpsertItemAsync(entity, new PartitionKey(partitionKey), cancellationToken: cancellationToken);
        _logger.LogInformation("Document upserted in container {Container}, RU cost: {RUCost}", _container.Id, response.RequestCharge);
        return response.Resource;
    }

    public async Task<IEnumerable<T>> QueryAsync(string query, Dictionary<string, object>? parameters = null, CancellationToken cancellationToken = default)
    {
        var queryDefinition = new QueryDefinition(query);
        if (parameters != null)
        {
            foreach (var param in parameters)
            {
                queryDefinition = queryDefinition.WithParameter($"@{param.Key}", param.Value);
            }
        }

        var results = new List<T>();
        using var iterator = _container.GetItemQueryIterator<T>(queryDefinition);
        while (iterator.HasMoreResults)
        {
            var response = await iterator.ReadNextAsync(cancellationToken);
            results.AddRange(response.Resource);
        }
        return results;
    }

    public async Task DeleteAsync(string id, string partitionKey, CancellationToken cancellationToken = default)
    {
        await _container.DeleteItemAsync<T>(id, new PartitionKey(partitionKey), cancellationToken: cancellationToken);
        _logger.LogInformation("Document {Id} deleted from container {Container}", id, _container.Id);
    }
}
