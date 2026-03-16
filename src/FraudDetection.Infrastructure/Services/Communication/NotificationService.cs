namespace FraudDetection.Infrastructure.Services.Communication;

using FraudDetection.Domain.Interfaces;
using FraudDetection.Infrastructure.Configuration;
using global::Azure.Communication.Email;
using global::Azure.Communication.Sms;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

public class NotificationService : INotificationService
{
    private readonly EmailClient _emailClient;
    private readonly SmsClient _smsClient;
    private readonly AzureSettings _settings;
    private readonly ILogger<NotificationService> _logger;

    public NotificationService(
        EmailClient emailClient,
        SmsClient smsClient,
        IOptions<AzureSettings> settings,
        ILogger<NotificationService> logger)
    {
        _emailClient = emailClient;
        _smsClient = smsClient;
        _settings = settings.Value;
        _logger = logger;
    }

    public async Task SendEmailAsync(string recipientEmail, string subject, string htmlContent, CancellationToken cancellationToken = default)
    {
        var emailMessage = new EmailMessage(
            senderAddress: _settings.Communication.SenderEmail,
            content: new EmailContent(subject) { Html = htmlContent },
            recipients: new EmailRecipients(new List<EmailAddress> { new(recipientEmail) }));

        var operation = await _emailClient.SendAsync(global::Azure.WaitUntil.Completed, emailMessage, cancellationToken);
        _logger.LogInformation("Email sent to {Recipient}, subject: {Subject}, status: {Status}",
            recipientEmail, subject, operation.Value.Status);
    }

    public async Task SendSmsAsync(string phoneNumber, string message, CancellationToken cancellationToken = default)
    {
        var response = await _smsClient.SendAsync(
            from: _settings.Communication.SenderPhone,
            to: phoneNumber,
            message: message,
            cancellationToken: cancellationToken);

        _logger.LogInformation("SMS sent to {PhoneNumber}, messageId: {MessageId}, successful: {Success}",
            phoneNumber, response.Value.MessageId, response.Value.Successful);
    }
}
