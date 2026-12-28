using System;
using System.Net.Mail;
using System.Text.RegularExpressions;
using System.Text.Json;
using NeptuneEvo.Accounts;

namespace NeptuneEvo.Functions
{
    public static class SecurityRules
    {
        public static bool IsDevAllowed(bool explicitlyEnabled, int serverId, int adminLevel) =>
            explicitlyEnabled && serverId == 0 && adminLevel == 9;
        public static bool IsEditorName(string value) =>
            value != null && Regex.IsMatch(value, @"\A[A-Za-z0-9_-]{1,48}\z");
        public static bool ValidPhonePayload(string value, int type)
        {
            if (string.IsNullOrWhiteSpace(value) || value.Length > 1024) return false;
            if (type == 0) return true;
            if (type != 1 || value.Length > 128) return false; // no authorized external image service or sticker route
            try
            {
                using var doc = JsonDocument.Parse(value);
                if (doc.RootElement.ValueKind != JsonValueKind.Array || doc.RootElement.GetArrayLength() != 2) return false;
                foreach (var item in doc.RootElement.EnumerateArray())
                    if (item.ValueKind != JsonValueKind.Number || !item.TryGetDouble(out var number) ||
                        double.IsNaN(number) || double.IsInfinity(number) || Math.Abs(number) > 20000) return false;
                return true;
            }
            catch (JsonException) { return false; }
        }
        public static bool ValidCharacterSelection(int uuid, int spawnId) => uuid > 0 && spawnId >= 0 && spawnId <= 2;
        public static bool ValidIdentity(string login, string email) =>
            login != null && Regex.IsMatch(login, @"\A[A-Za-z0-9_]{3,32}\z") &&
            NeptuneEvo.Accounts.Email.SmtpMailTransport.ValidAddress(email);
        public static bool ValidRegistration(string login, string password, string email) =>
            ValidIdentity(login,email) && PasswordHash.IsValidNewPassword(password);
    }
}
