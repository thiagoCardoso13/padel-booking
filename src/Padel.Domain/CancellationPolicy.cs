namespace Padel.Domain;

/// <summary>A confirmed booking can be cancelled only while the start is at least MinNotice away.</summary>
public sealed record CancellationPolicy(TimeSpan MinNotice)
{
    public static CancellationPolicy Default { get; } = new(TimeSpan.FromHours(24));

    /// <summary>For system actions (a match that did not fill frees its court), not for players.</summary>
    public static CancellationPolicy Unrestricted { get; } = new(TimeSpan.MinValue);

    public bool CanCancel(DateTimeOffset slotStart, DateTimeOffset now) => slotStart - now >= MinNotice;
}
