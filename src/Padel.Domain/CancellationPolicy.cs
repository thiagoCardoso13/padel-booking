namespace Padel.Domain;

/// <summary>A confirmed booking can be cancelled only while the start is at least MinNotice away.</summary>
public sealed record CancellationPolicy(TimeSpan MinNotice)
{
    public static CancellationPolicy Default { get; } = new(TimeSpan.FromHours(24));

    public bool CanCancel(DateTimeOffset slotStart, DateTimeOffset now) => slotStart - now >= MinNotice;
}
