namespace Cards.Api.Domain;

public static class Luhn
{
    public static bool IsValid(string? digits) =>
        !string.IsNullOrEmpty(digits)
        && digits.All(char.IsAsciiDigit)
        && Sum(digits, doubleFromRight: false) % 10 == 0;

    public static int ComputeCheckDigit(string partialDigits) =>
        (10 - Sum(partialDigits, doubleFromRight: true) % 10) % 10;

    // When computing a check digit the payload's last digit sits next to the (absent) check digit, so it gets doubled.
    private static int Sum(string digits, bool doubleFromRight)
    {
        var sum = 0;
        var dbl = doubleFromRight;
        for (var i = digits.Length - 1; i >= 0; i--)
        {
            var d = digits[i] - '0';
            if (dbl)
            {
                d *= 2;
                if (d > 9) d -= 9;
            }
            sum += d;
            dbl = !dbl;
        }
        return sum;
    }
}
