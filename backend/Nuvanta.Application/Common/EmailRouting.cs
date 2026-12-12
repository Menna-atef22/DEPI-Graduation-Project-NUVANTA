namespace Nuvanta.Application.Common;

/// <summary>Decides where a message goes: always to the local capture inbox when there is one, and to the real SMTP relay when the address is a real one.</summary>
public static class EmailRouting
{
    /// <summary>Where an outgoing e-mail must go: the local capture inbox, the real relay server, or both.</summary>
    /// <param name="Capture">Deliver to the local capture inbox (Mailpit).</param>
    /// <param name="Relay">Deliver through the configured real SMTP relay.</param>
    public readonly record struct Route(bool Capture, bool Relay);

    /// <summary>
    /// Decides the route of one message. Seeded demo addresses (for example <c>@advancedtech.com</c>) are never relayed outside the machine; real addresses are relayed only when a relay is configured.
    /// </summary>
    /// <param name="settings">The e-mail settings.</param>
    /// <param name="to">The recipient address.</param>
    /// <returns>The chosen route.</returns>
    public static Route Decide(EmailSettings settings, string to)
    {
        var capture = !string.IsNullOrWhiteSpace(settings.Host);
        var relay = !string.IsNullOrWhiteSpace(settings.RelayHost) && !IsLocalAddress(settings, to);
        return new Route(capture, relay);
    }

    /// <summary>Addresses on the sample domains (seeded users) are never sent to a real server: nobody owns them.</summary>
    public static bool IsLocalAddress(EmailSettings settings, string address)
    {
        var at = address.LastIndexOf('@');
        if (at < 0) return true;
        var domain = address[(at + 1)..].Trim().ToLowerInvariant();
        return (settings.LocalDomains ?? "")
            .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Any(d => domain == d.ToLowerInvariant() || domain.EndsWith("." + d.ToLowerInvariant(), StringComparison.Ordinal));
    }
}
