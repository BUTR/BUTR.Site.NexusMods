using BUTR.Site.NexusMods.DependencyInjection;

using Microsoft.AspNetCore.DataProtection;

using System.Buffers.Text;
using System.Security.Cryptography;

namespace BUTR.Site.NexusMods.Application.Eventing.Services;

[ScopedService<IWebhookSecretProtector>]
internal sealed class WebhookSecretProtector(IDataProtectionProvider dataProtectionProvider) : IWebhookSecretProtector
{
    private IDataProtector Protector => dataProtectionProvider.CreateProtector("BUTR.NexusMods.WebhookSecret.v1");

    public string Protect(string secret) => Protector.Protect(secret);

    public string Unprotect(string protectedSecret) => Protector.Unprotect(protectedSecret);

    public string GenerateSecret() => Base64Url.EncodeToString(RandomNumberGenerator.GetBytes(32));
}