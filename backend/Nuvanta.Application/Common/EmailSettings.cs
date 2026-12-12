#pragma warning disable CS1591 // property names are self-describing; the types are documented
namespace Nuvanta.Application.Common;

/// <summary>
/// SMTP settings, bound from the "Email" configuration section. Leave <see cref="Host"/> empty and no email is sent
/// (password reset then only works in Development, where the token is returned in the response).
/// Set the password with user-secrets or an environment variable, never in a tracked file:
/// <c>dotnet user-secrets set "Email:Password" "..." --project backend/Nuvanta.API</c>
/// </summary>
public sealed class EmailSettings
{
    public const string SectionName = "Email";

    public string? Host { get; set; }
    public int Port { get; set; } = 587;
    public bool UseSsl { get; set; } = true;
    public string? User { get; set; }
    public string? Password { get; set; }
    public string FromAddress { get; set; } = "no-reply@nuvanta.local";
    public string FromName { get; set; } = "NUVANTA";

    // Optional real SMTP server (for example Gmail with an App password). Real addresses are sent through it as well as to Host.
    public string? RelayHost { get; set; }
    public int RelayPort { get; set; } = 587;
    public bool RelayUseSsl { get; set; } = true;
    public string? RelayUser { get; set; }
    public string? RelayPassword { get; set; }
    public string? RelayFromAddress { get; set; }

    /// <summary>Comma-separated domains that belong to nobody (the seeded users): these only reach the local capture inbox.</summary>
    public string LocalDomains { get; set; } = "advancedtech.com,nuvanta.local,example.com,example.org,example.net,x.com";
}
