namespace FraudDetection.Domain.Enums;

public enum TransactionType
{
    Purchase = 0,
    Transfer = 1,
    Withdrawal = 2,
    Deposit = 3,
    Refund = 4,
    CardNotPresent = 5,
    International = 6
}
