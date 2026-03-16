namespace FraudDetection.Domain.Interfaces;

using FraudDetection.Domain.Entities;
using FraudDetection.Domain.ValueObjects;

public interface IIngestionAgent : IAgent<Transaction, NormalizedTransaction>
{
    Task<NormalizedTransaction> NormalizeAsync(Transaction rawTransaction, CancellationToken cancellationToken = default);
}
