namespace Nuvanta.Application.Interfaces;

public interface IEmailSender
{
    /// <summary>Sends a plain-text email. Returns false (never throws) when mail is not configured or the server refuses it.</summary>
    Task<bool> SendAsync(string to, string subject, string body, CancellationToken ct = default);
}
