using System.Security.Cryptography;
using System.Text;

namespace TechWise.Infrastructure.Identity;

/// <summary>
/// Generates opaque tokens and stores only their hashes. SHA-256 is sufficient here because the raw
/// token is 256 bits of CSPRNG output, not a user-chosen secret.
/// </summary>
internal static class SecureToken
{
    private const int TokenBytes = 32;

    public static string CreateRaw()
    {
        var bytes = RandomNumberGenerator.GetBytes(TokenBytes);
        return Convert.ToBase64String(bytes)
            .TrimEnd('=')
            .Replace('+', '-')
            .Replace('/', '_');
    }

    public static string Hash(string rawToken)
    {
        var bytes = SHA256.HashData(Encoding.UTF8.GetBytes(rawToken));
        return Convert.ToBase64String(bytes);
    }
}
