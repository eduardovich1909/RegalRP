using System;
using System.Threading.Tasks;
using NeptuneEvo.Handles;
using NeptuneEvo.Players;

namespace NeptuneEvo.Accounts.Email
{
    public sealed class MailProof
    {
        public string Login, PasswordHash, Email, PreviousEmail, Promo;
    }

    public static class Repository
    {
        internal const string RegisterPurpose="регистрация", VerifyPurpose="подтверждение почты", ResetPurpose="восстановление пароля";
        internal static readonly MailChallenges<MailProof> Proofs =
            new MailChallenges<MailProof>(new SmtpMailTransport(Environment.GetEnvironmentVariable),()=>DateTime.UtcNow);
        internal static bool Live(ExtPlayer player, object session) =>
            player.GetSessionData() is var current && current!=null && current.IsConnect && ReferenceEquals(current,session);
        internal static bool AllowSend(ExtPlayer player,string email) =>
            player.GetSessionData() is var session && session!=null && session.IsConnect &&
            AttemptLimiter.TryAcquire("mail-send",session.Address,email,DateTime.UtcNow,2);
        public static void VerificationDelete(ExtPlayer player) => Proofs.Remove(player.GetSessionData());
        public static Task VerificationsDelete(){Proofs.Clear();return Task.CompletedTask;}
        public static Task DeleteToTime(){Proofs.Prune();return Task.CompletedTask;}
    }
}
