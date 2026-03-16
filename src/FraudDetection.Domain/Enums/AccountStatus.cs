namespace FraudDetection.Domain.Enums;

public enum AccountStatus
{
    Active = 0,
    Monitored = 1,
    Flagged = 2,
    Suspended = 3,
    Closed = 4,
    PendingReview = 5,
    KycReVerification = 6
}
