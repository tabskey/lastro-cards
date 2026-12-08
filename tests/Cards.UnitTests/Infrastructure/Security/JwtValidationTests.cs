using System.Security.Cryptography;

using Cards.Api.Infrastructure.Security;

using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

namespace Cards.UnitTests.Infrastructure.Security;

public class JwtValidationTests
{
    private static readonly Guid CustomerId = Guid.Parse("11111111-2222-3333-4444-555555555555");

    private static Task<TokenValidationResult> Validate(string token, SecurityKey key) =>
        new JsonWebTokenHandler().ValidateTokenAsync(token, JwtValidation.Parameters(new JwtValidationOptions(), key));

    [Fact]
    public void Options_Default_HasLastroIssuerAndAudience()
    {
        // Arrange
        // Act
        var options = new JwtValidationOptions();

        // Assert
        Assert.Equal("lastro-customers", options.Issuer);
        Assert.Equal("lastro", options.Audience);
    }

    [Fact]
    public async Task Parameters_ValidToken_IsValid()
    {
        // Arrange
        var key = TestJwt.NewKey();
        var token = TestJwt.Mint(key, CustomerId);

        // Act
        var result = await Validate(token, key);

        // Assert
        Assert.True(result.IsValid, result.Exception?.Message);
    }

    [Fact]
    public void Parameters_Default_PinsAlgorithmTypeAndSkew()
    {
        // Arrange
        // Act
        var p = JwtValidation.Parameters(new JwtValidationOptions(), TestJwt.NewKey());

        // Assert
        Assert.Equal([SecurityAlgorithms.RsaSha256], p.ValidAlgorithms);
        Assert.Equal(["JWT"], p.ValidTypes);
        Assert.Equal(TimeSpan.FromSeconds(30), p.ClockSkew);
    }

    [Fact]
    public async Task Parameters_DifferentSigningKey_IsInvalid()
    {
        // Arrange
        var token = TestJwt.Mint(TestJwt.NewKey(), CustomerId);

        // Act
        var result = await Validate(token, TestJwt.NewKey());

        // Assert
        Assert.False(result.IsValid);
    }

    [Fact]
    public async Task Parameters_WrongIssuer_IsInvalid()
    {
        // Arrange
        var key = TestJwt.NewKey();
        var token = TestJwt.Mint(key, CustomerId, issuer: "someone-else");

        // Act
        var result = await Validate(token, key);

        // Assert
        Assert.False(result.IsValid);
    }

    [Fact]
    public async Task Parameters_WrongAudience_IsInvalid()
    {
        // Arrange
        var key = TestJwt.NewKey();
        var token = TestJwt.Mint(key, CustomerId, audience: "other-aud");

        // Act
        var result = await Validate(token, key);

        // Assert
        Assert.False(result.IsValid);
    }

    [Theory]
    [InlineData(10, true)]
    [InlineData(60, false)]
    public async Task Parameters_ExpiredBySeconds_HonorsThirtySecondSkew(int secondsExpired, bool expectedValid)
    {
        // Arrange
        var key = TestJwt.NewKey();
        var token = TestJwt.Mint(key, CustomerId, expires: DateTime.UtcNow.AddSeconds(-secondsExpired));

        // Act
        var result = await Validate(token, key);

        // Assert
        Assert.Equal(expectedValid, result.IsValid);
    }

    [Fact]
    public async Task Parameters_Hs256Token_IsInvalid()
    {
        // Arrange
        var hmac = new SymmetricSecurityKey(RandomNumberGenerator.GetBytes(32)) { KeyId = "hmac" };
        var token = TestJwt.Mint(hmac, CustomerId, SecurityAlgorithms.HmacSha256);

        // Act
        var result = await Validate(token, hmac);

        // Assert
        Assert.False(result.IsValid);
        // Control: same token passes once the algorithm pin is removed, so the pin is what rejects it.
        var unpinned = JwtValidation.Parameters(new JwtValidationOptions(), hmac);
        unpinned.ValidAlgorithms = null;
        Assert.True((await new JsonWebTokenHandler().ValidateTokenAsync(token, unpinned)).IsValid);
    }

    [Fact]
    public async Task Parameters_AtJwtType_IsInvalid()
    {
        // Arrange
        var key = TestJwt.NewKey();
        var token = TestJwt.Mint(key, CustomerId, type: "at+jwt");

        // Act
        var result = await Validate(token, key);

        // Assert
        Assert.False(result.IsValid);
    }

    [Fact]
    public async Task Parameters_UnsignedToken_IsInvalid()
    {
        // Arrange
        var key = TestJwt.NewKey();
        var token = TestJwt.Mint(key, CustomerId, signed: false);

        // Act
        var result = await Validate(token, key);

        // Assert
        Assert.False(result.IsValid);
    }
}
