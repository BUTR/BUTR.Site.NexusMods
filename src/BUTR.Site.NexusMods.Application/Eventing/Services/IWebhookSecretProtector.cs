namespace BUTR.Site.NexusMods.Application.Eventing.Services;

public interface IWebhookSecretProtector
{
    string Protect(string secret);
    string Unprotect(string protectedSecret);
    string GenerateSecret();
}