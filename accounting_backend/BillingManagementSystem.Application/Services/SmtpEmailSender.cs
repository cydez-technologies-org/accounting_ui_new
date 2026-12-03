using System.Net;
using System.Net.Mail;
using Microsoft.Extensions.Configuration;
using BillingManagementSystem.Application.Services.Interfaces;

namespace BillingManagementSystem.Application.Services  // Changed from BillingManagement.Infrastructure.Services
{
    public class SmtpEmailSender : IEmailSender
    {
        private readonly IConfiguration _config;

        public SmtpEmailSender(IConfiguration config)
        {
            _config = config;
        }

        public async Task<bool> SendEmailAsync(string to, string subject, string htmlBody)
        {
            // Use indexer syntax instead of GetValue<T>
            var host = _config["Smtp:Host"];
            var portStr = _config["Smtp:Port"];
            var port = int.TryParse(portStr, out var p) ? p : 587;
            var user = _config["Smtp:Username"];
            var pass = _config["Smtp:Password"];
            var from = _config["Smtp:From"];
            var fromName = _config["Smtp:FromName"] ?? from;
            var enableSslStr = _config["Smtp:EnableSsl"];
            var enableSsl = bool.TryParse(enableSslStr, out var ssl) ? ssl : true;

            if (string.IsNullOrEmpty(host) || string.IsNullOrEmpty(from))
                return false;

            try
            {
                using var message = new MailMessage();
                message.From = new MailAddress(from, fromName);
                message.To.Add(new MailAddress(to));
                message.Subject = subject;
                message.Body = htmlBody;
                message.IsBodyHtml = true;

                using var client = new SmtpClient(host, port)
                {
                    EnableSsl = enableSsl,
                    Timeout = 15000
                };

                if (!string.IsNullOrWhiteSpace(user))
                    client.Credentials = new NetworkCredential(user, pass);

                await client.SendMailAsync(message);
                return true;
            }
            catch (Exception)
            {
                // Log exception in production
                return false;
            }
        }
    }
}
