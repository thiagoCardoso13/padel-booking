using Padel.Domain;

namespace Padel.Domain.Tests;

public class MoneyTests
{
    [Fact]
    public void FromEuros_rounds_to_whole_cents()
    {
        Assert.Equal(1999, Money.FromEuros(19.99m).Cents);
        Assert.Equal(1000, Money.FromEuros(9.995m).Cents);
    }

    [Fact]
    public void Negative_amounts_are_rejected()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new Money(-1));
    }

    [Fact]
    public void Amounts_add_and_print()
    {
        Assert.Equal("24.00 EUR", (Money.FromEuros(12) + Money.FromEuros(12)).ToString());
    }
}
