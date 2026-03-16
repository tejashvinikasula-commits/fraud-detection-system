namespace FraudDetection.Domain.Interfaces;

public interface IAgent<TInput, TOutput>
{
    string AgentName { get; }
    Task<TOutput> ExecuteAsync(TInput input, CancellationToken cancellationToken = default);
}
