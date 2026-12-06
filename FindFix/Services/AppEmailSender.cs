
using System.Threading;
using MailKit.Net.Smtp;
using MailKit.Security;
using MimeKit;


namespace FindFix.Services;
public interface IAppEmailSender
{
    Task SendAsync (string to, string subject, string htmlBody);
}
public class AppEmailSender:IAppEmailSender
{
    private readonly IConfiguration _config;
    private readonly ILogger<AppEmailSender> _logger;
    public AppEmailSender(IConfiguration config,ILogger<AppEmailSender> logger )
    {
        _config = config;
        _logger = logger;
    }
    public async Task SendAsync (string to, string subject, string htmlBody)
    {
        try
        {
          var message = new MimeMessage();
          message.From.Add(MailboxAddress.Parse(_config["Email:From"]!));
          message.To.Add(MailboxAddress.Parse(to));
          message.Subject =subject;
          message.Body = new TextPart("html") {Text = htmlBody};
          using var client = new SmtpClient();
          await client.ConnectAsync(
            _config["Email:Host"],
            int.Parse(_config["Email:Port"] ?? "2525"),
            SecureSocketOptions.SslOnConnect);
            await client.AuthenticateAsync(_config["Email:Username"], _config["Email:Password"]);
            await client.SendAsync(message);
            await client.DisconnectAsync(true);
        }
        catch(Exception ex)
        {
            // A failed email must not crash the request
            _logger.LogError(ex, "Could not send email to {Recipient}", to);
        }
    }
}