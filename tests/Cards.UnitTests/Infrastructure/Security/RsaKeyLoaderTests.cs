using System.Security.Cryptography;

using Cards.Api.Infrastructure.Security;

using Microsoft.IdentityModel.Tokens;

namespace Cards.UnitTests.Infrastructure.Security;

public sealed class RsaKeyLoaderTests : IDisposable
{
    private readonly string _dir = Directory.CreateTempSubdirectory("lastro-rsa-").FullName;

    public void Dispose() => Directory.Delete(_dir, true);

    private string Write(string content)
    {
        var path = Path.Combine(_dir, $"{Guid.NewGuid():N}.pem");
        File.WriteAllText(path, content);
        return path;
    }

    [Fact]
    public void LoadPublic_PublicPem_ReturnsPublicOnlyKeyWithThumbprintKeyId()
    {
        // Arrange
        using var rsa = RSA.Create(2048);
        var path = Write(rsa.ExportSubjectPublicKeyInfoPem());
        var expected = Base64UrlEncoder.Encode(new RsaSecurityKey(rsa.ExportParameters(false)).ComputeJwkThumbprint());

        // Act
        var key = RsaKeyLoader.LoadPublic(path);

        // Assert
        Assert.Equal(2048, key.KeySize);
        Assert.Equal(expected, key.KeyId);
        Assert.Throws<CryptographicException>(() => key.Rsa.ExportParameters(true));
        Assert.NotEqual(PrivateKeyStatus.Exists, key.PrivateKeyStatus);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void LoadPublic_BlankPath_Throws(string? path)
    {
        // Arrange
        // Act
        var act = () => RsaKeyLoader.LoadPublic(path);

        // Assert
        Assert.Throws<InvalidOperationException>(act);
    }

    [Fact]
    public void LoadPublic_MissingFile_Throws()
    {
        // Arrange
        var path = Path.Combine(_dir, "nope.pem");

        // Act
        var act = () => RsaKeyLoader.LoadPublic(path);

        // Assert
        Assert.Throws<InvalidOperationException>(act);
    }

    [Fact]
    public void LoadPublic_GarbagePem_ThrowsWithoutLeakingContent()
    {
        // Arrange
        const string garbage = "TOP-SECRET-GARBAGE-CONTENT";
        var path = Write(garbage);

        // Act
        var ex = Assert.Throws<InvalidOperationException>(() => RsaKeyLoader.LoadPublic(path));

        // Assert
        Assert.DoesNotContain(garbage, ex.ToString());
    }

    [Fact]
    public void LoadPublic_1024BitKey_Throws()
    {
        // Arrange
        using var rsa = RSA.Create(1024);
        var path = Write(rsa.ExportSubjectPublicKeyInfoPem());

        // Act
        var act = () => RsaKeyLoader.LoadPublic(path);

        // Assert
        Assert.Throws<InvalidOperationException>(act);
    }

    [Fact]
    public void LoadPublic_PrivateKeyPem_ThrowsWithoutLeakingContent()
    {
        // Arrange
        using var rsa = RSA.Create(2048);
        var pem = rsa.ExportPkcs8PrivateKeyPem();
        var path = Write(pem);

        // Act
        var ex = Assert.Throws<InvalidOperationException>(() => RsaKeyLoader.LoadPublic(path));

        // Assert
        Assert.DoesNotContain(pem.Split('\n')[1], ex.ToString());
    }
}
