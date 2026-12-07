using Cards.Api.Domain;

namespace Cards.Api.Infrastructure;

public sealed class CryptoRandomDigitSource : IRandomDigitSource
{
    public int NextDigit() => System.Security.Cryptography.RandomNumberGenerator.GetInt32(10);
}
