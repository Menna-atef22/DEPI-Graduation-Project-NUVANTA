using System.Text.RegularExpressions;

namespace Nuvanta.Application.Services;

/// <summary>Masks the value of any JSON property whose name looks like a secret (password, token, card number, ...).</summary>
public static class AuditRedactor
{
    private static readonly Regex SensitiveJson = new(
        @"""(?<key>[^""]*(password|token|secret|apikey|api_key|credential|cardnumber|card_number|cvv|pin)[^""]*)""\s*:\s*(""[^""]*""|[^,}\]\s]+)",
        RegexOptions.IgnoreCase | RegexOptions.Compiled);

    public static string? Redact(string? json)
        => json is null ? null : SensitiveJson.Replace(json, "\"${key}\":\"***\"");
}
