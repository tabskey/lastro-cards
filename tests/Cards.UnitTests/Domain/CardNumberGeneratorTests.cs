using System.Reflection;

using Cards.Api.Domain;

namespace Cards.UnitTests.Domain;

public class CardNumberGeneratorTests
{
    private static CardNumberGenerator CreateSut(int seed = 42) => new(new SeededDigitSource(seed));

    [Fact]
    public void Generate_Default_Returns16DigitsStartingWithTestBin()
    {
        // Arrange
        var sut = CreateSut();

        // Act
        var card = sut.Generate();

        // Assert
        Assert.Equal(16, card.Digits.Length);
        Assert.All(card.Digits, c => Assert.True(char.IsAsciiDigit(c)));
        Assert.StartsWith(CardNumberGenerator.TestBin, card.Digits);
    }

    [Fact]
    public void Generate_Default_ReturnsLuhnValidNumber()
    {
        // Arrange
        var sut = CreateSut();

        // Act
        var card = sut.Generate();

        // Assert
        Assert.True(Luhn.IsValid(card.Digits));
    }

    [Fact]
    public void Generate_Default_Last4MatchesEndOfNumber()
    {
        // Arrange
        var sut = CreateSut();

        // Act
        var card = sut.Generate();

        // Assert
        Assert.Equal(card.Digits[^4..], card.Last4);
    }

    [Fact]
    public void Generate_Default_MaskedShowsOnlyLast4()
    {
        // Arrange
        var sut = CreateSut();

        // Act
        var card = sut.Generate();

        // Assert
        Assert.Equal($"**** **** **** {card.Last4}", card.Masked);
    }

    [Fact]
    public void ToString_Always_DoesNotContainFullNumber()
    {
        // Arrange
        var card = CreateSut().Generate();

        // Act
        var text = card.ToString();

        // Assert
        Assert.Equal(card.Masked, text);
        Assert.DoesNotContain(card.Digits, text);
    }

    [Fact]
    public void Generate_ThousandCalls_AllValidWithBinAndLength()
    {
        // Arrange
        var sut = CreateSut(1234);

        // Act
        var cards = Enumerable.Range(0, 1000).Select(_ => sut.Generate()).ToList();

        // Assert
        Assert.All(cards, c =>
        {
            Assert.Equal(16, c.Digits.Length);
            Assert.StartsWith(CardNumberGenerator.TestBin, c.Digits);
            Assert.True(Luhn.IsValid(c.Digits));
        });
    }

    [Fact]
    public void Generate_SameSeed_ReturnsSameNumber()
    {
        // Arrange
        var a = CreateSut(7);
        var b = CreateSut(7);

        // Act
        var first = a.Generate();
        var second = b.Generate();

        // Assert
        Assert.Equal(first.Digits, second.Digits);
    }

    [Fact]
    public void CardNumber_PublicSurface_ExposesNoFullNumber()
    {
        // Arrange
        var flags = BindingFlags.Public | BindingFlags.Instance | BindingFlags.Static | BindingFlags.DeclaredOnly;

        // Act
        var names = typeof(CardNumber).GetProperties(flags).Where(p => p.PropertyType == typeof(string)).Select(p => p.Name)
            .Concat(typeof(CardNumber).GetFields(flags).Where(f => f.FieldType == typeof(string)).Select(f => f.Name))
            .Concat(typeof(CardNumber).GetMethods(flags).Where(m => m.ReturnType == typeof(string) && !m.IsSpecialName && m.Name != "ToString").Select(m => m.Name))
            .Order()
            .ToList();

        // Assert
        Assert.Equal(["Last4", "Masked"], names);
    }
}
