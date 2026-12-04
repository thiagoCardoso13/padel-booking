namespace Padel.Domain;

/// <summary>Applies to slots whose local start time is in [From, To) on the given weekdays.</summary>
public sealed record PriceRule(IReadOnlySet<DayOfWeek> Days, TimeOnly From, TimeOnly To, Money Price);

/// <summary>The first matching rule wins; otherwise the off-peak price applies.</summary>
public sealed class PriceTable(Money offPeak, IReadOnlyList<PriceRule> rules)
{
    private readonly IReadOnlyList<PriceRule> _rules = rules ?? throw new ArgumentNullException(nameof(rules));

    public Money OffPeak { get; } = offPeak;

    public Money PriceFor(Slot slot, TimeZoneInfo zone)
    {
        var local = ClubTime.ToLocal(zone, slot.Start);
        var time = TimeOnly.FromDateTime(local.DateTime);
        foreach (var rule in _rules)
        {
            if (rule.Days.Contains(local.DayOfWeek) && time >= rule.From && time < rule.To)
            {
                return rule.Price;
            }
        }

        return OffPeak;
    }
}
