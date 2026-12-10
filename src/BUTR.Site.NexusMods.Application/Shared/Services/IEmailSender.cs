namespace BUTR.Site.NexusMods.Application.Shared.Services;

public interface IEmailSender
{
    Task SendEmailConfirmationAsync(string email, string confirmationToken, CancellationToken ct);

    Task SendTestEmailAsync(string email, CancellationToken ct);

    Task SendNotificationAsync(string email, string subject, string plainBody, CancellationToken ct);
}