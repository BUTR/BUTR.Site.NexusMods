using BUTR.Site.NexusMods.Shared.Helpers;

using FluentValidation;
using FluentValidation.Validators;

using System;
using System.Collections.Generic;
using System.Net.Sockets;

namespace BUTR.Site.NexusMods.Application.Validation;

public static class RuleBuilderExtensions
{
    public static IRuleBuilderOptions<T, string> IsUri<T>(this IRuleBuilder<T, string> ruleBuilder) =>
        ruleBuilder.SetValidator(new IsUriValidator<T>());

    public static IRuleBuilderOptions<T, string> IsUrlTcpEndpointAvailable<T>(this IRuleBuilder<T, string> ruleBuilder) =>
        ruleBuilder.SetValidator(new IsUrlTcpEndpointAvailableValidator<T>());

    // Non-empty, length-bounded display name with the shared user-facing messages.
    public static IRuleBuilderOptions<T, string> IsValidName<T>(this IRuleBuilder<T, string> ruleBuilder, int maxLength = 256) =>
        ruleBuilder
            .NotEmpty().WithMessage("Name cannot be empty.")
            .MaximumLength(maxLength).WithMessage($"Name cannot be longer than {maxLength} characters.");

    // Steam OpenID 2.0 callback: claimed_id must be present and parse to a Steam user id.
    public static IRuleBuilderOptions<T, Dictionary<string, string>> IsValidSteamOpenId<T>(this IRuleBuilder<T, Dictionary<string, string>> ruleBuilder) =>
        ruleBuilder
            .NotEmpty()
            .Must(x => x.TryGetValue("openid.claimed_id", out var claimedId) && SteamUtils.TryParse(claimedId, out _))
            .WithMessage("A valid Steam OpenID response is required.");
}

public sealed class IsUriValidator<T> : PropertyValidator<T, string>
{
    public override string Name => "IsUriValidator";

    public override bool IsValid(ValidationContext<T> context, string? value) =>
        value is not null && Uri.TryCreate(value, UriKind.Absolute, out _);

    protected override string GetDefaultMessageTemplate(string errorCode) => "{PropertyName} is not an uri!";
}

public sealed class IsUrlTcpEndpointAvailableValidator<T> : PropertyValidator<T, string>
{
    public override string Name => "IsUrlTcpEndpointAvailableValidator";

    public override bool IsValid(ValidationContext<T> context, string value)
    {
        try
        {
            var uri = new Uri(value);
            var host = uri.GetComponents(UriComponents.Host, UriFormat.Unescaped);
            var portStr = uri.GetComponents(UriComponents.Port, UriFormat.Unescaped);
            if (!ushort.TryParse(portStr, out var port))
            {
                context.MessageFormatter.AppendArgument("RequestException", new Exception("The port in the url is invalid!"));
                return false;
            }

            using var client = new TcpClient();
            client.Connect(host, port);
            return true;
        }
        catch (Exception e)
        {
            context.MessageFormatter.AppendArgument("RequestException", e);
            return false;
        }
    }

    protected override string GetDefaultMessageTemplate(string errorCode) =>
        "{PropertyName} Url TCP endpoint is not available! Message:\n{RequestException}";
}