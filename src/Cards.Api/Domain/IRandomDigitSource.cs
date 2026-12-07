namespace Cards.Api.Domain;

public interface IRandomDigitSource
{
    /// <summary>Returns a digit between 0 and 9.</summary>
    int NextDigit();
}
