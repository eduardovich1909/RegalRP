using System;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;

namespace NeptuneEvo.Accounts
{
    // Opaque 256-bit bearer token, scoped to this project and the native client
    // device identifiers. Only a prefixed digest is stored in the database.
    public static class RememberToken
    {
        public const int Days = 30;
        public const string Prefix = "v2:";
        private static string Encode(byte[] data) =>
            Convert.ToBase64String(data).TrimEnd('=').Replace('+','-').Replace('/','_');

        public static string Generate()
        {
            var bytes = new byte[32];
            using var rng = RandomNumberGenerator.Create();
            rng.GetBytes(bytes);
            return Encode(bytes);
        }

        public static bool IsDigest(string value) =>
            value != null && Regex.IsMatch(value, @"\Av2:[0-9a-f]{64}\z");

        public static bool TryDigest(string token, string socialId, string deviceId, out string digest)
        {
            digest = null;
            if (string.IsNullOrWhiteSpace(socialId) || string.IsNullOrWhiteSpace(deviceId) ||
                socialId == "NONE" || deviceId == "NONE" || socialId.Length > 256 || deviceId.Length > 256 ||
                token == null || !Regex.IsMatch(token, @"\A[A-Za-z0-9_-]{43}\z")) return false;
            byte[] bytes;
            try { bytes = Convert.FromBase64String(token.Replace('-','+').Replace('_','/') + "="); }
            catch (FormatException) { return false; }
            if (bytes.Length != 32 || Encode(bytes) != token) return false;
            // Length prefixes avoid ambiguous concatenation of the two device values.
            var input = Encoding.UTF8.GetBytes($"REGAL-RP/session/v2:{socialId.Length}:{socialId}:{deviceId.Length}:{deviceId}:{token}");
            using var sha = SHA256.Create();
            var hash = sha.ComputeHash(input);
            digest = Prefix + BitConverter.ToString(hash).Replace("-", "").ToLowerInvariant();
            return true;
        }
    }
}
