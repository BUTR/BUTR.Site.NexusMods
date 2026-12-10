using FluentValidation;

using Microsoft.AspNetCore.Builder;

using System;
using System.Net;

namespace BUTR.Site.NexusMods.Server.Options;

internal sealed class TrustedProxiesOptionsValidator : AbstractValidator<TrustedProxiesOptions>
{
    public TrustedProxiesOptionsValidator()
    {
        RuleForEach(static x => x.KnownProxies).Must(static x => IPAddress.TryParse(x, out _))
            .WithMessage("'{PropertyValue}' is not an IP address.");
        RuleForEach(static x => x.KnownNetworks).Must(static x => TrustedProxiesOptions.TryParseNetwork(x, out _))
            .WithMessage("'{PropertyValue}' is not a CIDR network with no host bits set (e.g. 10.0.0.0/8).");
        RuleFor(static x => x.ForwardLimit).GreaterThan(0).When(static x => x.ForwardLimit is not null);
    }
}

// Bound from the "ForwardedHeaders" section; entries are added to the loopback defaults.
public sealed record TrustedProxiesOptions
{
    public string[] KnownProxies { get; init; } = [];
    public string[] KnownNetworks { get; init; } = [];
    public int? ForwardLimit { get; init; }

    public void ApplyTo(ForwardedHeadersOptions options)
    {
        // Invalid entries never get here: IOptions<TrustedProxiesOptions>.Value runs the validator first.
        foreach (var proxy in KnownProxies)
        {
            if (IPAddress.TryParse(proxy, out var parsed))
                options.KnownProxies.Add(parsed);
        }
        foreach (var network in KnownNetworks)
        {
            if (TryParseNetwork(network, out var parsed))
                options.KnownIPNetworks.Add(parsed);
        }
        if (ForwardLimit is { } forwardLimit)
            options.ForwardLimit = forwardLimit;
    }

    // Host bits usually mean a proxy address was written where its network was meant.
    public static bool TryParseNetwork(string? value, out IPNetwork network)
    {
        network = default;
        if (string.IsNullOrWhiteSpace(value) || !IPNetwork.TryParse(value, out var parsed))
            return false;

        var slash = value.IndexOf('/');
        if (slash < 0 || !IPAddress.TryParse(value.AsSpan(0, slash), out var address) || !address.Equals(parsed.BaseAddress))
            return false;

        network = parsed;
        return true;
    }
}
