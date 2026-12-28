using System;
using System.Net;
using System.Net.Mail;
using System.Threading;
using System.Threading.Tasks;

namespace NeptuneEvo.Accounts.Email
{
    public interface IMailTransport
    {
        bool Configured { get; }
        Task<bool> SendCode(string email, string purpose, string code);
    }

    // Only the operator's explicitly configured SMTP relay; no inherited site URL.
    // SmtpClient.EnableSsl requires STARTTLS and validates the server certificate.
    public sealed class SmtpMailTransport : IMailTransport
    {
        private readonly string host, user, password, from;
        private readonly int port;
        private readonly SemaphoreSlim slots = new SemaphoreSlim(4,4);
        public SmtpMailTransport(Func<string,string> env)
        {
            host=env("REGAL_SMTP_HOST"); user=env("REGAL_SMTP_USER");
            password=env("REGAL_SMTP_PASSWORD"); from=env("REGAL_SMTP_FROM");
            int.TryParse(env("REGAL_SMTP_PORT"),out port);
        }
        public bool Configured => !string.IsNullOrWhiteSpace(host) && port > 0 && port <= 65535 &&
            !string.IsNullOrWhiteSpace(user) && !string.IsNullOrEmpty(password) && ValidAddress(from);
        public static bool ValidAddress(string address)
        {
            if (string.IsNullOrWhiteSpace(address) || address.Length > 100) return false;
            try {return new MailAddress(address).Address.Equals(address,StringComparison.OrdinalIgnoreCase);}
            catch (FormatException) {return false;}
        }
        public async Task<bool> SendCode(string email,string purpose,string code)
        {
            if (!Configured || !ValidAddress(email) || !await slots.WaitAsync(0)) return false;
            try
            {
                return await Task.Run(() =>
                {
                    using var client = new SmtpClient(host,port) {
                        EnableSsl=true, UseDefaultCredentials=false, Credentials=new NetworkCredential(user,password),
                        DeliveryMethod=SmtpDeliveryMethod.Network, Timeout=10000 };
                    using var message = new MailMessage(from,email) {
                        Subject="REGAL RP: код подтверждения",
                        Body=$"Ваш код REGAL RP ({purpose}): {code}. Действует 15 минут. Никому не передавайте этот код." };
                    client.Send(message);
                    return true;
                });
            }
            catch { return false; } // never write mail addresses, credentials or codes to logs
            finally { slots.Release(); }
        }
    }
}
