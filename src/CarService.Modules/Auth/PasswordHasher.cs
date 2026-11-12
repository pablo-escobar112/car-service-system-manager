using System.Security.Cryptography;

namespace CarService.Modules.Auth;

public static class PasswordHasher
{
    private const int SaltSize = 16;
    private const int HashSize = 32;
    private const int Iterations = 210_000;

    public static string Hash(string password)
    {
        var salt = RandomNumberGenerator.GetBytes(SaltSize);
        var hash = Derive(password, salt, Iterations);
        return $"{Iterations}.{Convert.ToBase64String(salt)}.{Convert.ToBase64String(hash)}";
    }

    public static bool Verify(string password, string stored)
    {
        var parts = stored.Split('.');
        if (parts.Length != 3 || !int.TryParse(parts[0], out var iterations))
        {
            return false;
        }

        var salt = Convert.FromBase64String(parts[1]);
        var expected = Convert.FromBase64String(parts[2]);
        var actual = Derive(password, salt, iterations);
        return CryptographicOperations.FixedTimeEquals(actual, expected);
    }

    private static byte[] Derive(string password, byte[] salt, int iterations)
    {
        using var hmac = new HMACSHA256(System.Text.Encoding.UTF8.GetBytes(password));
        var block = new byte[salt.Length + 4];
        salt.CopyTo(block, 0);
        block[^1] = 1;
        var current = hmac.ComputeHash(block);
        var result = (byte[])current.Clone();
        for (var i = 1; i < iterations; i++)
        {
            current = hmac.ComputeHash(current);
            for (var j = 0; j < result.Length; j++)
            {
                result[j] ^= current[j];
            }
        }
        return result;
    }
}
