using Cards.Api.Domain;

namespace Cards.UnitTests;

public sealed class SeededDigitSource(int seed) : IRandomDigitSource
{
    private readonly Random _random = new(seed);

    public int NextDigit() => _random.Next(10);
}
