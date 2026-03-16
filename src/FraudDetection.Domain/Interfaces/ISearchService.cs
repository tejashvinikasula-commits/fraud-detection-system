namespace FraudDetection.Domain.Interfaces;

public interface ISearchService
{
    Task<List<SearchResult>> SearchAsync(string query, int topK = 5, CancellationToken cancellationToken = default);
    Task IndexDocumentAsync(string documentId, string content, Dictionary<string, string>? metadata = null, CancellationToken cancellationToken = default);
}

public record SearchResult
{
    public string DocumentId { get; init; } = string.Empty;
    public string Content { get; init; } = string.Empty;
    public double Score { get; init; }
    public Dictionary<string, string> Metadata { get; init; } = new();
}
