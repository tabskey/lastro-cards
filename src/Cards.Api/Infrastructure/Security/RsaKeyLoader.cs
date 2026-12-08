using System.Security.Cryptography;

using Microsoft.IdentityModel.Tokens;

namespace Cards.Api.Infrastructure.Security;

public static class RsaKeyLoader
{
    // The RSA is not disposed on purpose: the key lives as long as the app (singleton).
    public static RsaSecurityKey LoadPublic(string? path)
    {
        if (string.IsNullOrWhiteSpace(path))
        {
            throw new InvalidOperationException("Jwt:PublicKeyPath is not configured");
        }

        if (!File.Exists(path))
        {
            throw new InvalidOperationException("Jwt:PublicKeyPath does not point to an existing file");
        }

        var rsa = RSA.Create();
        try
        {
            rsa.ImportFromPem(File.ReadAllText(path));
        }
        catch (Exception ex) when (ex is CryptographicException or ArgumentException)
        {
            rsa.Dispose();
            // Not chained: the inner message could echo key material.
            throw new InvalidOperationException("Jwt:PublicKeyPath file is not a valid PEM public key");
        }

        if (HasPrivatePart(rsa))
        {
            rsa.Dispose();
            throw new InvalidOperationException("Jwt:PublicKeyPath must hold a public key only; a private key was found");
        }

        if (rsa.KeySize < 2048)
        {
            rsa.Dispose();
            throw new InvalidOperationException("Jwt:PublicKeyPath key must be at least 2048 bits.");
        }

        // Re-import only the public parameters so the singleton never carries private material.
        var publicKey = RSA.Create(rsa.ExportParameters(false));
        rsa.Dispose();
        var key = new RsaSecurityKey(publicKey);
        key.KeyId = Base64UrlEncoder.Encode(key.ComputeJwkThumbprint());
        return key;
    }

    private static bool HasPrivatePart(RSA rsa)
    {
        try
        {
            _ = rsa.ExportParameters(true);
            return true;
        }
        catch (CryptographicException)
        {
            return false;
        }
    }
}
