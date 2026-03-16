namespace FraudDetection.Infrastructure.Services.Search;

using FraudDetection.Domain.Interfaces;
using FraudDetection.Infrastructure.Configuration;
using global::Azure;
using global::Azure.Search.Documents;
using global::Azure.Search.Documents.Models;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

public class AzureSearchService : ISearchService
{
    private readonly SearchClient _searchClient;
    private readonly ILogger<AzureSearchService> _logger;

    public AzureSearchService(SearchClient searchClient, ILogger<AzureSearchService> logger)
    {
        _searchClient = searchClient;
        _logger = logger;
    }

    public async Task<List<SearchResult>> SearchAsync(string query, int topK = 5, CancellationToken cancellationToken = default)
    {
        var options = new SearchOptions
        {
            Size = topK,
            QueryType = SearchQueryType.Semantic,
            SemanticSearch = new SemanticSearchOptions
            {
                SemanticConfigurationName = "fraud-semantic-config"
            }
        };

        var response = await _searchClient.SearchAsync<SearchDocument>(query, options, cancellationToken);
        var results = new List<SearchResult>();

        await foreach (var result in response.Value.GetResultsAsync())
        {
            var searchResult = new SearchResult
            {
                DocumentId = result.Document.GetString("id"),
                Content = result.Document.GetString("content"),
                Score = result.Score ?? 0,
                Metadata = new Dictionary<string, string>
                {
                    ["accountId"] = result.Document.GetString("accountId") ?? string.Empty,
                    ["caseNumber"] = result.Document.GetString("caseNumber") ?? string.Empty
                }
            };
            results.Add(searchResult);
        }

        _logger.LogInformation("Search query '{Query}' returned {Count} results", query, results.Count);
        return results;
    }

    public async Task IndexDocumentAsync(string documentId, string content, Dictionary<string, string>? metadata = null, CancellationToken cancellationToken = default)
    {
        var document = new SearchDocument
        {
            ["id"] = documentId,
            ["content"] = content
        };

        if (metadata != null)
        {
            foreach (var kvp in metadata)
            {
                document[kvp.Key] = kvp.Value;
            }
        }

        var batch = IndexDocumentsBatch.Upload(new[] { document });
        await _searchClient.IndexDocumentsAsync(batch, cancellationToken: cancellationToken);
        _logger.LogInformation("Document {DocumentId} indexed successfully", documentId);
    }
}
