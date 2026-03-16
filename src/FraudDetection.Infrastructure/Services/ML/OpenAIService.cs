namespace FraudDetection.Infrastructure.Services.ML;

using System.Text.Json;
using FraudDetection.Domain.Interfaces;
using FraudDetection.Infrastructure.Configuration;
using global::Azure.AI.OpenAI;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using OpenAI.Chat;

public class AzureOpenAIService : IOpenAIService
{
    private readonly AzureOpenAIClient _client;
    private readonly AzureSettings _settings;
    private readonly ILogger<AzureOpenAIService> _logger;

    public AzureOpenAIService(
        AzureOpenAIClient client,
        IOptions<AzureSettings> settings,
        ILogger<AzureOpenAIService> logger)
    {
        _client = client;
        _settings = settings.Value;
        _logger = logger;
    }

    public async Task<string> GetCompletionAsync(string systemPrompt, string userPrompt, CancellationToken cancellationToken = default)
    {
        var chatClient = _client.GetChatClient(_settings.OpenAI.DeploymentName);
        var messages = new List<ChatMessage>
        {
            new SystemChatMessage(systemPrompt),
            new UserChatMessage(userPrompt)
        };

        var options = new ChatCompletionOptions
        {
            MaxOutputTokenCount = _settings.OpenAI.MaxTokens,
            Temperature = (float)_settings.OpenAI.Temperature,
        };

        var response = await chatClient.CompleteChatAsync(messages, options, cancellationToken);
        var result = response.Value.Content[0].Text;

        _logger.LogInformation("OpenAI completion received, tokens used: {InputTokens}/{OutputTokens}",
            response.Value.Usage.InputTokenCount, response.Value.Usage.OutputTokenCount);

        return result;
    }

    public async Task<T> GetStructuredCompletionAsync<T>(string systemPrompt, string userPrompt, CancellationToken cancellationToken = default) where T : class
    {
        var enrichedSystemPrompt = systemPrompt + "\n\nYou MUST respond with valid JSON that matches the expected schema. Do not include markdown code fences.";
        var jsonResponse = await GetCompletionAsync(enrichedSystemPrompt, userPrompt, cancellationToken);

        var cleanJson = jsonResponse.Trim();
        if (cleanJson.StartsWith("```"))
        {
            cleanJson = cleanJson.Split('\n', 2).Length > 1
                ? cleanJson.Split('\n', 2)[1]
                : cleanJson;
            if (cleanJson.EndsWith("```"))
                cleanJson = cleanJson[..^3];
        }

        return JsonSerializer.Deserialize<T>(cleanJson, new JsonSerializerOptions { PropertyNameCaseInsensitive = true })
            ?? throw new InvalidOperationException($"Failed to deserialize OpenAI response to {typeof(T).Name}");
    }

    public async Task<string> GetCompletionWithToolsAsync(string systemPrompt, string userPrompt, List<ToolDefinition> tools, CancellationToken cancellationToken = default)
    {
        var chatClient = _client.GetChatClient(_settings.OpenAI.DeploymentName);
        var messages = new List<ChatMessage>
        {
            new SystemChatMessage(systemPrompt),
            new UserChatMessage(userPrompt)
        };

        var options = new ChatCompletionOptions
        {
            MaxOutputTokenCount = _settings.OpenAI.MaxTokens,
            Temperature = (float)_settings.OpenAI.Temperature,
        };

        foreach (var tool in tools)
        {
            options.Tools.Add(ChatTool.CreateFunctionTool(
                tool.Name,
                tool.Description,
                BinaryData.FromString(tool.ParametersSchemaJson)));
        }

        var response = await chatClient.CompleteChatAsync(messages, options, cancellationToken);

        if (response.Value.FinishReason == ChatFinishReason.ToolCalls)
        {
            var toolCalls = response.Value.ToolCalls;
            _logger.LogInformation("OpenAI returned {Count} tool calls", toolCalls.Count);
            return JsonSerializer.Serialize(toolCalls.Select(tc => new
            {
                tc.FunctionName,
                Arguments = tc.FunctionArguments.ToString()
            }));
        }

        return response.Value.Content[0].Text;
    }
}
