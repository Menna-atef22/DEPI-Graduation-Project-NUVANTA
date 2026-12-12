using System.Net;
using System.Net.Mail;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Nuvanta.Application.Common;
using Nuvanta.Application.Interfaces;

namespace Nuvanta.Infrastructure.Services;

/// <summary>
/// Sends mail over SMTP. Every message goes to the local capture inbox (<c>Email:Host</c>, Mailpit in Docker) when one is configured,
/// and addresses that belong to somebody (not the seeded sample domains) also go to the real server in <c>Email:Relay*</c>.
/// Never throws and never logs the message body (it can hold a reset link).
/// </summary>
public sealed class SmtpEmailSender : IEmailSender
{
    private readonly EmailSettings _settings;
    private readonly ILogger<SmtpEmailSender> _logger;

    /// <summary>
    /// Creates the sender.
    /// </summary>
    /// <param name="settings">The e-mail settings.</param>
    /// <param name="logger">The logger.</param>
    public SmtpEmailSender(IOptions<EmailSettings> settings, ILogger<SmtpEmailSender> logger)
    {
        _settings = settings.Value;
        _logger = logger;
    }

    /// <inheritdoc />
    public async Task<bool> SendAsync(string to, string subject, string body, CancellationToken ct = default)
    {
        var route = EmailRouting.Decide(_settings, to);
        if (!route.Capture && !route.Relay)
        {
            _logger.LogWarning("Email is not configured for this address (no Email:Host, and no usable Email:RelayHost): a message \"{Subject}\" was not sent.", subject);
            return false;
        }

        var captured = !route.Capture || await DeliverAsync(_settings.Host!, _settings.Port, _settings.UseSsl, _settings.User, _settings.Password,
            _settings.FromAddress, to, subject, body, ct);
        var relayed = !route.Relay || await DeliverAsync(_settings.RelayHost!, _settings.RelayPort, _settings.RelayUseSsl, _settings.RelayUser, _settings.RelayPassword,
            string.IsNullOrWhiteSpace(_settings.RelayFromAddress) ? (_settings.RelayUser ?? _settings.FromAddress) : _settings.RelayFromAddress, to, subject, body, ct);

        // a real address counts as sent only when the real server took it; a sample address when the capture inbox did
        return route.Relay ? relayed : captured;
    }

    private async Task<bool> DeliverAsync(string host, int port, bool ssl, string? user, string? password, string from, string to, string subject, string body, CancellationToken ct)
    {
        try
        {
            using var client = new SmtpClient(host, port) { EnableSsl = ssl, Timeout = 20_000 };
            if (!string.IsNullOrWhiteSpace(user)) client.Credentials = new NetworkCredential(user, password);

            using var message = new MailMessage { From = new MailAddress(from, _settings.FromName), Subject = subject, Body = body, IsBodyHtml = false };
            message.To.Add(to);
            await client.SendMailAsync(message, ct);
            return true;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Sending the email \"{Subject}\" through {Host} failed.", subject, host);
            return false;
        }
    }
}
