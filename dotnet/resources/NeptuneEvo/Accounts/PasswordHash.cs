using System;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;

namespace NeptuneEvo.Accounts
{
    // Versioned PBKDF2-SHA256. Existing SHA256 credentials are accepted only
    // through the normal password form and upgraded immediately after verification.
    public static class PasswordHash
    {
        private const int Iterations = 600000;
        private const string Prefix = "pbkdf2-sha256";
        public static bool IsValidNewPassword(string password) =>
            password != null && password.Length >= 10 && password.Length <= 128;
        public static string Hash(string password)
        {
            if (string.IsNullOrEmpty(password) || password.Length > 128)
                throw new ArgumentException("Invalid password length.", nameof(password));
            var salt = new byte[16];
            using (var rng = RandomNumberGenerator.Create()) rng.GetBytes(salt);
            using var kdf = new Rfc2898DeriveBytes(password, salt, Iterations, HashAlgorithmName.SHA256);
            return $"{Prefix}${Iterations}${Convert.ToBase64String(salt)}${Convert.ToBase64String(kdf.GetBytes(32))}";
        }
        public static bool Verify(string password, string stored, out bool needsUpgrade)
        {
            needsUpgrade = false;
            if (string.IsNullOrEmpty(password) || password.Length > 128 || string.IsNullOrEmpty(stored)) return false;
            if (stored.StartsWith(Prefix + "$", StringComparison.Ordinal))
            {
                var parts = stored.Split('$');
                if (parts.Length != 4 || !int.TryParse(parts[1], out int iterations) || iterations < 100000 || iterations > 1000000) return false;
                try
                {
                    var salt = Convert.FromBase64String(parts[2]);
                    var hash = Convert.FromBase64String(parts[3]);
                    if (salt.Length != 16 || hash.Length != 32) return false;
                    using var kdf = new Rfc2898DeriveBytes(password, salt, iterations, HashAlgorithmName.SHA256);
                    var ok = CryptographicOperations.FixedTimeEquals(hash, kdf.GetBytes(32));
                    needsUpgrade = ok && iterations < Iterations;
                    return ok;
                }
                catch (FormatException) { return false; }
            }
            if (!Regex.IsMatch(stored, "^[0-9a-fA-F]{64}$")) return false;
            // Do not accept lossy legacy non-ASCII passwords as equivalent to '?'.
            foreach (char ch in password) if (ch > 127) return false;
            using var sha = SHA256.Create();
            var legacy = BitConverter.ToString(sha.ComputeHash(Encoding.ASCII.GetBytes(password))).Replace("-", "").ToLowerInvariant();
            bool valid = CryptographicOperations.FixedTimeEquals(Encoding.ASCII.GetBytes(legacy), Encoding.ASCII.GetBytes(stored.ToLowerInvariant()));
            needsUpgrade = valid;
            return valid;
        }
    }
}
