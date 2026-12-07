using Cards.Api.Domain;

namespace Cards.UnitTests.Domain;

public class LuhnTests
{
    [Theory]
    [InlineData("4111111111111111")]
    [InlineData("79927398713")]
    [InlineData("5500000000000004")]
    public void IsValid_KnownValidNumber_ReturnsTrue(string digits)
    {
        // Arrange
        // Act
        var result = Luhn.IsValid(digits);

        // Assert
        Assert.True(result);
    }

    [Theory]
    [InlineData("4111111111111112")]
    [InlineData("79927398714")]
    [InlineData("4111111111111121")]
    public void IsValid_OneDigitChanged_ReturnsFalse(string digits)
    {
        // Arrange
        // Act
        var result = Luhn.IsValid(digits);

        // Assert
        Assert.False(result);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("abcd")]
    [InlineData("4111 1111 1111 1111")]
    [InlineData("411111111111111x")]
    public void IsValid_NullEmptyOrNonDigit_ReturnsFalse(string? digits)
    {
        // Arrange
        // Act
        var result = Luhn.IsValid(digits!);

        // Assert
        Assert.False(result);
    }

    [Theory]
    [InlineData("7992739871", 3)]
    [InlineData("411111111111111", 1)]
    [InlineData("550000000000000", 4)]
    public void ComputeCheckDigit_PartialNumber_ReturnsCheckDigit(string partial, int expected)
    {
        // Arrange
        // Act
        var result = Luhn.ComputeCheckDigit(partial);

        // Assert
        Assert.Equal(expected, result);
    }
}
