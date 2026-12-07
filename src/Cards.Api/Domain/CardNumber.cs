namespace Cards.Api.Domain;

public sealed class CardNumber
{
    internal CardNumber(string digits) => Digits = digits;

    internal string Digits { get; }

    public string Last4 => Digits[^4..];

    public string Masked => $"**** **** **** {Last4}";

    public override string ToString() => Masked;
}
