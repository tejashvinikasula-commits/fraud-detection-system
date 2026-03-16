namespace FraudDetection.Infrastructure.Services.Azure;

using System.Text.Json;
using FraudDetection.Domain.Interfaces;
using FraudDetection.Infrastructure.Configuration;
using global::Azure.Messaging.ServiceBus;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

public class ServiceBusEventPublisher : IEventPublisher, IAsyncDisposable
{
    private readonly ServiceBusClient _client;
    private readonly ILogger<ServiceBusEventPublisher> _logger;
    private readonly Dictionary<string, ServiceBusSender> _senders = new();

    public ServiceBusEventPublisher(
        ServiceBusClient client,
        ILogger<ServiceBusEventPublisher> logger)
    {
        _client = client;
        _logger = logger;
    }

    public async Task PublishAsync<T>(T @event, string topicOrQueue, CancellationToken cancellationToken = default) where T : class
    {
        if (!_senders.TryGetValue(topicOrQueue, out var sender))
        {
            sender = _client.CreateSender(topicOrQueue);
            _senders[topicOrQueue] = sender;
        }

        var messageBody = JsonSerializer.Serialize(@event);
        var message = new ServiceBusMessage(messageBody)
        {
            ContentType = "application/json",
            MessageId = Guid.NewGuid().ToString(),
            Subject = typeof(T).Name
        };

        await sender.SendMessageAsync(message, cancellationToken);
        _logger.LogInformation("Published {EventType} to {Queue}, MessageId: {MessageId}",
            typeof(T).Name, topicOrQueue, message.MessageId);
    }

    public async ValueTask DisposeAsync()
    {
        foreach (var sender in _senders.Values)
        {
            await sender.DisposeAsync();
        }
        await _client.DisposeAsync();
        GC.SuppressFinalize(this);
    }
}
