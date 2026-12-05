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
}
