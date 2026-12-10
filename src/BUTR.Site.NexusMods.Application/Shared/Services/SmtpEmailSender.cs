using BUTR.Site.NexusMods.Application.Shared.Options;
using BUTR.Site.NexusMods.DependencyInjection;

using MailKit;
using MailKit.Net.Smtp;
using MailKit.Security;

using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

using MimeKit;

namespace BUTR.Site.NexusMods.Application.Shared.Services;

[SingletonService<IEmailSender>]
internal sealed class SmtpEmailSender(
    IOptions<EmailOptions> options,
    IEmailTemplateRenderer templateRenderer,
    ILogger<SmtpEmailSender> logger) : IEmailSender
{
    public async Task SendEmailConfirmationAsync(string email, string confirmationToken, CancellationToken ct)
    {
        var opts = options.Value;
        var brand = opts.FromName;
        var link = $"{opts.SiteBaseUrl.TrimEnd('/')}/confirm-email?token={Uri.EscapeDataString(confirmationToken)}";

        var html = await templateRenderer.RenderAsync("ConfirmEmail", new Dictionary<string, string>
        {
            ["brand"] = brand,
            ["preheader"] = "Confirm your email to finish setting up your account.",
            ["link"] = link,
        }, ct);

        var message = BuildMessage(opts, email, $"Confirm your {brand} email address",
            textBody:
                $"Confirm your email address for {brand} by opening this link:\n\n{link}\n\n" +
                $"The link expires in 24 hours. If you didn't create a {brand} account, you can ignore this email.",
            htmlBody: html);

        await SendAsync(opts, message, ct);
        logger.LogInformation("Sent email confirmation to {Email}", email);
    }

    public async Task SendTestEmailAsync(string email, CancellationToken ct)
    {
        var opts = options.Value;
        var brand = opts.FromName;

        var html = await templateRenderer.RenderAsync("TestEmail", new Dictionary<string, string>
        {
            ["brand"] = brand,
            ["preheader"] = $"Your {brand} email configuration is working.",
        }, ct);

        var message = BuildMessage(opts, email, $"{brand} test email",
            textBody: $"This is a test email from {brand}. Your SMTP configuration is working correctly.",
            htmlBody: html);

        await SendAsync(opts, message, ct);
        logger.LogInformation("Sent test email to {Email}", email);
    }

    public async Task SendNotificationAsync(string email, string subject, string plainBody, CancellationToken ct)
    {
        var opts = options.Value;

        var html = await templateRenderer.RenderAsync("Notification", new Dictionary<string, string>
        {
            ["brand"] = opts.FromName,
            ["preheader"] = subject,
            ["subject"] = subject,
            ["body"] = plainBody,
        }, ct);

        var message = BuildMessage(opts, email, subject, textBody: plainBody, htmlBody: html);

        await SendAsync(opts, message, ct);
        logger.LogInformation("Sent '{Subject}' notification email to {Email}", subject, email);
    }

    private static MimeMessage BuildMessage(EmailOptions opts, string to, string subject, string textBody, string htmlBody)
    {
        var message = new MimeMessage();
        message.From.Add(new MailboxAddress(opts.FromName, opts.FromAddress));
        message.To.Add(MailboxAddress.Parse(to));
        message.Subject = subject;
        message.Body = new BodyBuilder { TextBody = textBody, HtmlBody = htmlBody }.ToMessageBody();
        return message;
    }

    private static async Task SendAsync(EmailOptions opts, MimeMessage message, CancellationToken ct)
    {
        using var client = new SmtpClient();
        var secureOptions = opts.EffectiveSecurity switch
        {
            EmailTransportSecurity.SslOnConnect => SecureSocketOptions.SslOnConnect,
            EmailTransportSecurity.None => SecureSocketOptions.None,
            _ => SecureSocketOptions.StartTls,
        };
        await client.ConnectAsync(opts.Host, opts.Port, secureOptions, ct);
        if (!string.IsNullOrEmpty(opts.Username))
            await client.AuthenticateAsync(opts.Username, opts.Password ?? throw new InvalidOperationException("Email:Password is required when Email:Username is set."), ct);
        await client.SendAsync(message, ct);
        await client.DisconnectAsync(true, ct);
    }
}