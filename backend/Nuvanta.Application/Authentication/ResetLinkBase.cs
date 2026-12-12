using System.Net;

namespace Nuvanta.Application.Authentication;

/// <summary>
/// The address the password-reset link points at. The browser's own Origin is used when it is trustworthy, so the link opens on the same
/// address the user is on (localhost, a LAN address for a teammate, the real site). Anything else falls back to the configured address,
/// so a forged Origin can never put an attacker's host in a reset email.
/// </summary>
public static class ResetLinkBase
{
    /// <summary>
    /// Picks the site address used in a password-reset link. A browser-supplied origin is accepted only if it is on the allow-list, so a forged header cannot redirect the link to another site.
    /// </summary>
    /// <param name="origin">The origin sent by the browser, if any.</param>
    /// <param name="configured">The configured public address.</param>
    /// <param name="allowedOrigins">The allowed origins.</param>
    /// <param name="isDevelopment">True in the Development environment.</param>
    /// <returns>The base address to put in the link.</returns>
    public static string Resolve(string? origin, string configured, IEnumerable<string> allowedOrigins, bool isDevelopment)
    {
        var fallback = configured.TrimEnd('/');
        if (string.IsNullOrWhiteSpace(origin) || !Uri.TryCreate(origin.Trim(), UriKind.Absolute, out var uri)) return fallback;
        if (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps) return fallback;
        if (uri.PathAndQuery != "/" || !string.IsNullOrEmpty(uri.UserInfo)) return fallback;

        var normal = uri.GetLeftPart(UriPartial.Authority).TrimEnd('/');
        var known = allowedOrigins.Append(configured).Select(o => o.Trim().TrimEnd('/'));
        if (known.Contains(normal, StringComparer.OrdinalIgnoreCase)) return normal;
        return isDevelopment && IsLocalOrPrivate(uri.Host) ? normal : fallback;
    }

    private static bool IsLocalOrPrivate(string host)
    {
        if (host.Equals("localhost", StringComparison.OrdinalIgnoreCase)) return true;
        if (!IPAddress.TryParse(host.Trim('[', ']'), out var ip)) return false;
        if (IPAddress.IsLoopback(ip)) return true;
        var b = ip.GetAddressBytes();
        return b.Length == 4 && (b[0] == 10 || (b[0] == 192 && b[1] == 168) || (b[0] == 172 && b[1] is >= 16 and <= 31));
    }
}
