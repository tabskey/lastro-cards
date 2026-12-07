using System.Text;

namespace Cards.Api.Domain;

public sealed class CardNumberGenerator(IRandomDigitSource digits)
{
    public const string TestBin = "400000";

    public CardNumber Generate()
    {
        var sb = new StringBuilder(TestBin);
        for (var i = 0; i < 9; i++) sb.Append((char)('0' + digits.NextDigit()));
        sb.Append((char)('0' + Luhn.ComputeCheckDigit(sb.ToString())));
        return new CardNumber(sb.ToString());
    }
}
