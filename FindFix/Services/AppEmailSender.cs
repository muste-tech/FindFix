
using MailKit;
using MailKit.Net.Smtp;
using MailKit.Security;
using MimeKit;


namespace FindFix.Services;
public interface IAppEmailSender
{
    /// <summary>Returns false when the message could not be delivered.</summary>
    Task<bool> SendAsync(string to, string subject, string htmlBody);
}
public class AppEmailSender : IAppEmailSender
{
    private readonly IConfiguration _config;
    private readonly ILogger<AppEmailSender> _logger;
    public AppEmailSender(IConfiguration config, ILogger<AppEmailSender> logger)
    {
        _config = config;
        _logger = logger;
    }
    public async Task<bool> SendAsync(string to, string subject, string htmlBody)
    {
        var host = _config["Email:Host"];
        var from = _config["Email:From"];
        var emailEnabled = _config.GetValue("Email:Enabled", true);
        if (!emailEnabled || string.IsNullOrWhiteSpace(host) || string.IsNullOrWhiteSpace(from))
        {
            // No mail server configured (local development). Log the message so the
            // link can be copied from the console instead of silently disappearing.
            _logger.LogWarning(
                "Email is not configured. Message to {Recipient} was not sent. Subject: {Subject}. Body: {Body}",
                to, subject, htmlBody);
            return false;
        }

        try
        {
            var message = new MimeMessage();
            message.From.Add(MailboxAddress.Parse(from));
            message.To.Add(MailboxAddress.Parse(to));
            message.Subject = subject;
            message.Body = new TextPart("html") { Text = htmlBody };
            using var client = new SmtpClient
            {
                // A blocked or slow mail server must never hang a page request.
                Timeout = 10_000
            };
            var port = int.TryParse(_config["Email:Port"], out var p) ? p : 465;

            // 465 speaks TLS from the first byte; 587 starts plain and upgrades.
            var socketOptions = port switch
            {
                465 => SecureSocketOptions.SslOnConnect,
                587 => SecureSocketOptions.StartTls,
                _ => SecureSocketOptions.Auto
            };

            await client.ConnectAsync(host, port, socketOptions);
            var username = _config["Email:Username"];
            var password = _config["Email:Password"];
            if (!string.IsNullOrWhiteSpace(username) && !string.IsNullOrWhiteSpace(password))
            {
                await client.AuthenticateAsync(username, password);
            }
            await client.SendAsync(message);
            await client.DisconnectAsync(true);
            return true;
        }
        catch (Exception ex)
        {
            // A failed email must not crash the request
            _logger.LogError(ex, "Could not send email to {Recipient}", to);
            return false;
        }
    }
}
