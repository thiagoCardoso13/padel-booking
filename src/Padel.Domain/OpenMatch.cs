namespace Padel.Domain;

public enum MatchStatus
{
    Open,
    Full,
    Released,
}

/// <summary>
/// A match published by a player so others can join, up to four in total. It is Full when
/// four players are in, and Released (court freed) when it is still not full 12 hours before
/// the start. The release rule is also checked on join, so a late job cannot let someone in.
/// </summary>
public sealed class OpenMatch
{
    public const int Capacity = 4;
    public const decimal MinLevel = 1.0m;
    public const decimal MaxLevel = 7.0m;
    public static readonly TimeSpan ReleaseBefore = TimeSpan.FromHours(12);

    private readonly List<Guid> _players;

    // Used by the ORM when it loads a row; the state comes from the stored columns.
    private OpenMatch()
    {
        _players = [];
    }

    private OpenMatch(Guid id, Slot slot, Guid organizerId, decimal levelFrom, decimal levelTo)
    {
        Id = id;
        Slot = slot;
        OrganizerId = organizerId;
        LevelFrom = levelFrom;
        LevelTo = levelTo;
        _players = [organizerId];
        Status = MatchStatus.Open;
    }

    public Guid Id { get; }

    public Slot Slot { get; }

    public Guid OrganizerId { get; }

    public decimal LevelFrom { get; }

    public decimal LevelTo { get; }

    public MatchStatus Status { get; private set; }

    public IReadOnlyList<Guid> Players => _players;

    public static Result<OpenMatch> Publish(Slot slot, Guid organizerId, decimal organizerLevel, decimal levelFrom, decimal levelTo, DateTimeOffset now)
    {
        if (levelFrom < MinLevel || levelTo > MaxLevel || levelFrom > levelTo)
        {
            return Result<OpenMatch>.Fail(DomainError.InvalidLevelRange);
        }

        if (organizerLevel < levelFrom || organizerLevel > levelTo)
        {
            return Result<OpenMatch>.Fail(DomainError.LevelOutOfRange);
        }

        if (slot.Start - now <= ReleaseBefore)
        {
            // Too close to the start: it would be released straight away.
            return Result<OpenMatch>.Fail(DomainError.MatchClosed);
        }

        return Result<OpenMatch>.Ok(new OpenMatch(Guid.NewGuid(), slot, organizerId, levelFrom, levelTo));
    }

    /// <summary>True when the match is not full and the release moment has arrived.</summary>
    public bool ShouldRelease(DateTimeOffset now) =>
        Status == MatchStatus.Open && Slot.Start - now <= ReleaseBefore;

    public Result Release(DateTimeOffset now)
    {
        if (!ShouldRelease(now))
        {
            return Result.Fail(DomainError.InvalidState);
        }

        Status = MatchStatus.Released;
        return Result.Ok;
    }

    public Result Join(Guid playerId, decimal level, DateTimeOffset now)
    {
        if (Status == MatchStatus.Released || ShouldRelease(now) || now >= Slot.Start)
        {
            return Result.Fail(DomainError.MatchClosed);
        }

        if (Status == MatchStatus.Full)
        {
            return Result.Fail(DomainError.MatchFull);
        }

        if (_players.Contains(playerId))
        {
            return Result.Fail(DomainError.AlreadyJoined);
        }

        if (level < LevelFrom || level > LevelTo)
        {
            return Result.Fail(DomainError.LevelOutOfRange);
        }

        _players.Add(playerId);
        if (_players.Count == Capacity)
        {
            Status = MatchStatus.Full;
        }

        return Result.Ok;
    }

    /// <summary>A player can leave until the start. A full match goes back to Open. The organizer cannot leave.</summary>
    public Result Leave(Guid playerId, DateTimeOffset now)
    {
        if (Status == MatchStatus.Released || now >= Slot.Start)
        {
            return Result.Fail(DomainError.MatchClosed);
        }

        if (playerId == OrganizerId)
        {
            return Result.Fail(DomainError.OrganizerCannotLeave);
        }

        if (!_players.Remove(playerId))
        {
            return Result.Fail(DomainError.NotInMatch);
        }

        Status = MatchStatus.Open;
        return Result.Ok;
    }
}
