namespace FraudDetection.Domain.Interfaces;

public interface IEventPublisher
{
    Task PublishAsync<T>(T @event, string topicOrQueue, CancellationToken cancellationToken = default) where T : class;
}
