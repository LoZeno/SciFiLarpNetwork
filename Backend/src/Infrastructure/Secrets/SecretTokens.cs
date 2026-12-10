using System.Security.Cryptography;
using System.Text;

namespace SciFiLarpNetwork.Backend.Infrastructure.Secrets;

/// <summary>Random reusable secrets and the hashes the server keeps instead of them. A 256-bit random secret needs no slow hash.</summary>
internal static class SecretTokens
{
    public static string CreateRandomToken()
    {
        var bytes = new byte[32];
        RandomNumberGenerator.Fill(bytes);
        return Convert.ToHexString(bytes);
    }

    public static string HashSecret(string secret) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(secret)));
}
