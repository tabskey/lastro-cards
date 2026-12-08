using Microsoft.IdentityModel.Tokens;

namespace Cards.Api.Infrastructure.Security;

public static class JwtValidation
{
    public static TokenValidationParameters Parameters(JwtValidationOptions options, SecurityKey key) => new()
    {
        ValidIssuer = options.Issuer,
        ValidAudience = options.Audience,
        IssuerSigningKey = key,
        // Pinning the algorithm and type blocks alg-confusion (HS256 with the public key) and "none".
        ValidAlgorithms = [SecurityAlgorithms.RsaSha256],
        ValidTypes = ["JWT"],
        ClockSkew = TimeSpan.FromSeconds(30),
        ValidateIssuer = true,
        ValidateAudience = true,
        ValidateLifetime = true,
        ValidateIssuerSigningKey = true,
        RequireExpirationTime = true,
        RequireSignedTokens = true,
    };
}
