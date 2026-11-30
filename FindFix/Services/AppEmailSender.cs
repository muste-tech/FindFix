using System .Net;
using System .Net.Mail;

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
            using var client = new SmtpClient(_config["Email:Host"], int.Parse(_config["Email:Port"] ?? "2525"))
            {
                Credentials = new NetworkCredential(_config["Email:Username"], _config["Email:Password"]),
                EnableSsl = true
            };
            using var message = new MailMessage(_config["Email:From"]!, to, subject, htmlBody)
            {
                IsBodyHtml = true
            };
            await client.SendMailAsync(message);
        }
        catch(Exception ex)
        {
            // A failed email must not crash the request
            _logger.LogError(ex, "Could not send email to {Recipient}", to);
        }
    }
}