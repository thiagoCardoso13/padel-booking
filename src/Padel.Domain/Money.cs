namespace Padel.Domain;

/// <summary>An amount in euro cents. Integer cents avoid rounding errors in prices.</summary>
public readonly record struct Money
{
    public int Cents { get; }

    public Money(int cents)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(cents);
        Cents = cents;
    }

    public static Money FromEuros(decimal euros) => new((int)decimal.Round(euros * 100, MidpointRounding.AwayFromZero));

    public static Money operator +(Money a, Money b) => new(a.Cents + b.Cents);

    public override string ToString() => $"{Cents / 100}.{Cents % 100:00} EUR";
}
