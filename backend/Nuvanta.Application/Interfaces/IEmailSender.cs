namespace Nuvanta.Application.Interfaces;

/// <summary>Sends e-mail. Implementations decide the route (local capture inbox, real relay or both).</summary>
public interface IEmailSender
{
    /// <summary>Sends a plain-text email. Returns false (never throws) when mail is not configured or the server refuses it.</summary>
    Task<bool> SendAsync(string to, string subject, string body, CancellationToken ct = default);
}
