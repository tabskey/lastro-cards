namespace Cards.Api.Infrastructure.Security;

public sealed class JwtValidationOptions
{
    public string Issuer { get; set; } = "lastro-customers";
    public string Audience { get; set; } = "lastro";
    public string? PublicKeyPath { get; set; }
}
