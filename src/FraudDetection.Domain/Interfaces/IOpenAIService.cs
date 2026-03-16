namespace FraudDetection.Domain.Interfaces;

public interface IOpenAIService
{
    Task<string> GetCompletionAsync(string systemPrompt, string userPrompt, CancellationToken cancellationToken = default);
    Task<T> GetStructuredCompletionAsync<T>(string systemPrompt, string userPrompt, CancellationToken cancellationToken = default) where T : class;
    Task<string> GetCompletionWithToolsAsync(string systemPrompt, string userPrompt, List<ToolDefinition> tools, CancellationToken cancellationToken = default);
}

public record ToolDefinition
{
    public string Name { get; init; } = string.Empty;
    public string Description { get; init; } = string.Empty;
    public string ParametersSchemaJson { get; init; } = string.Empty;
}
