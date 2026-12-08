using System.Security.Claims;
using System.Security.Cryptography;

using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

namespace Cards.UnitTests.Infrastructure.Security;

// Test-side token minter: cards never issues tokens, so this stands in for lastro-customers.
internal static class TestJwt
{
    public static RsaSecurityKey NewKey()
    {
        var key = new RsaSecurityKey(RSA.Create(2048));
        key.KeyId = Base64UrlEncoder.Encode(key.ComputeJwkThumbprint());
        return key;
    }

    public static string Mint(
        SecurityKey key, Guid sub, string alg = SecurityAlgorithms.RsaSha256, string? type = "JWT",
        string issuer = "lastro-customers", string audience = "lastro", DateTime? expires = null, bool signed = true) =>
        new JsonWebTokenHandler().CreateToken(new SecurityTokenDescriptor
        {
            Issuer = issuer,
            Audience = audience,
            NotBefore = DateTime.UtcNow.AddHours(-1), // else nbf defaults to now and lands after a past exp
            Expires = expires ?? DateTime.UtcNow.AddMinutes(15),
            TokenType = type,
            Subject = new ClaimsIdentity([new Claim("sub", sub.ToString())]),
            SigningCredentials = signed ? new SigningCredentials(key, alg) : null,
        });
}
