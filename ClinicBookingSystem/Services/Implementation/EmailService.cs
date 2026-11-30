using MailKit;
using MailKit.Net.Smtp;
using MailKit.Security;
using MimeKit;


namespace ClinicBookingSystem.Services.Implementation
{
    public class EmailService : IEmailService
    {
        private readonly IConfiguration _config;

        public EmailService(IConfiguration config)
        {
            _config = config;
        }

        public async Task SendAsync(string to, string subject, string body)
        {
            var smtp = _config.GetSection("Smtp");

            var message = new MimeMessage();
            message.From.Add(new MailboxAddress(smtp["FromName"], smtp["FromEmail"]));
            message.To.Add(MailboxAddress.Parse(to));
            message.Subject = subject;

            var builder = new BodyBuilder
            {
                TextBody = body,
                HtmlBody =
                    "<div style=\"font-family: Arial, sans-serif; max-width: 480px; margin: 0 auto; color: #1a1a1a;\">" +
                    "<h2 style=\"color: #0f766e; margin-bottom: 4px;\">ClinicCare</h2>" +
                    "<p>" + System.Net.WebUtility.HtmlEncode(body).Replace("\n", "<br>") + "</p>" +
                    "<hr style=\"border: none; border-top: 1px solid #e5e5e5; margin: 24px 0;\">" +
                    "<p style=\"font-size: 12px; color: #888;\">This is an automated message from ClinicCare. Please do not reply to this email.</p>" +
                    "</div>"
            };
            message.Body = builder.ToMessageBody();

            using var client = new SmtpClient();
            await client.ConnectAsync(smtp["Host"], smtp.GetValue<int>("Port"), SecureSocketOptions.StartTls);
            await client.AuthenticateAsync(smtp["Username"], smtp["Password"]);
            await client.SendAsync(message);
            await client.DisconnectAsync(true);
        }
    }
}
