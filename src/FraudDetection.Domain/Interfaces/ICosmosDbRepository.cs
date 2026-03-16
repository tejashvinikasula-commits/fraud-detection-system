namespace FraudDetection.Domain.Interfaces;

public interface ICosmosDbRepository<T> where T : class
{
    Task<T?> GetByIdAsync(string id, string partitionKey, CancellationToken cancellationToken = default);
    Task<T> UpsertAsync(T entity, string partitionKey, CancellationToken cancellationToken = default);
    Task<IEnumerable<T>> QueryAsync(string query, Dictionary<string, object>? parameters = null, CancellationToken cancellationToken = default);
    Task DeleteAsync(string id, string partitionKey, CancellationToken cancellationToken = default);
}
