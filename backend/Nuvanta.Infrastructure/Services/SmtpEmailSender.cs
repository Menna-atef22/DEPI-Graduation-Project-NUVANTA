using System.Net;
using System.Net.Mail;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Nuvanta.Application.Common;
using Nuvanta.Application.Interfaces;

namespace Nuvanta.Infrastructure.Services;

/// <summary>Sends mail through the configured SMTP server. Never throws and never logs the message body (it can hold a reset link).</summary>
public sealed class SmtpEmailSender : IEmailSender
{
    private readonly EmailSettings _settings;
    private readonly ILogger<SmtpEmailSender> _logger;

    public SmtpEmailSender(IOptions<EmailSettings> settings, ILogger<SmtpEmailSender> logger)
    {
        _settings = settings.Value;
        _logger = logger;
    }

    public async Task<bool> SendAsync(string to, string subject, string body, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(_settings.Host))
        {
            _logger.LogWarning("Email is not configured (Email:Host is empty): a message \"{Subject}\" was not sent.", subject);
            return false;
        }

        try
        {
            using var client = new SmtpClient(_settings.Host, _settings.Port) { EnableSsl = _settings.UseSsl };
            if (!string.IsNullOrWhiteSpace(_settings.User))
                client.Credentials = new NetworkCredential(_settings.User, _settings.Password);

            using var message = new MailMessage { From = new MailAddress(_settings.FromAddress, _settings.FromName), Subject = subject, Body = body, IsBodyHtml = false };
            message.To.Add(to);
            await client.SendMailAsync(message, ct);
            return true;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Sending the email \"{Subject}\" failed.", subject);
            return false;
        }
    }
}
