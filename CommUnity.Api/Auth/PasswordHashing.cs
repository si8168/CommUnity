using System.Security.Cryptography;

namespace CommUnity.Api.Auth;

internal static class PasswordHashing
{
    private const int Iterations = 210_000;

    public static string Hash(string password)
    {
        var salt = RandomNumberGenerator.GetBytes(16);
        var hash = Rfc2898DeriveBytes.Pbkdf2(password, salt, Iterations, HashAlgorithmName.SHA256, 32);
        return $"pbkdf2-sha256:{Iterations}:{Convert.ToBase64String(salt)}:{Convert.ToBase64String(hash)}";
    }

    public static bool Verify(string password, string stored, out bool needsUpgrade)
    {
        needsUpgrade = false;
        var parts = stored.Split(':');
        if (parts.Length == 4 && parts[0] == "pbkdf2-sha256")
        {
            if (!int.TryParse(parts[1], out var iterations) || iterations < 100_000 || iterations > 2_000_000)
                return false;
            try
            {
                var salt = Convert.FromBase64String(parts[2]);
                var expected = Convert.FromBase64String(parts[3]);
                if (salt.Length != 16 || expected.Length != 32)
                    return false;
                var actual = Rfc2898DeriveBytes.Pbkdf2(password, salt, iterations, HashAlgorithmName.SHA256, expected.Length);
                needsUpgrade = iterations < Iterations;
                return CryptographicOperations.FixedTimeEquals(actual, expected);
            }
            catch (FormatException)
            {
                return false;
            }
        }

        // Existing accounts stored plain text. Upgrade their password on a successful login.
        needsUpgrade = true;
        return CryptographicOperations.FixedTimeEquals(
            System.Text.Encoding.UTF8.GetBytes(password),
            System.Text.Encoding.UTF8.GetBytes(stored));
    }
}
