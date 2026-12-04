namespace Padel.Domain;

/// <summary>A bookable time range, always stored as UTC instants.</summary>
public readonly record struct Slot
{
    public Slot(DateTimeOffset start, DateTimeOffset end)
    {
        if (end <= start)
        {
            throw new ArgumentException("A slot must end after it starts.", nameof(end));
        }

        Start = start.ToUniversalTime();
        End = end.ToUniversalTime();
    }

    public DateTimeOffset Start { get; }

    public DateTimeOffset End { get; }

    public bool Overlaps(Slot other) => Start < other.End && other.Start < End;
}
