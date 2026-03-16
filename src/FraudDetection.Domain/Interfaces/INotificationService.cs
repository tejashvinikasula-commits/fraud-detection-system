namespace FraudDetection.Domain.Interfaces;

public interface INotificationService
{
    Task SendEmailAsync(string recipientEmail, string subject, string htmlContent, CancellationToken cancellationToken = default);
    Task SendSmsAsync(string phoneNumber, string message, CancellationToken cancellationToken = default);
}
