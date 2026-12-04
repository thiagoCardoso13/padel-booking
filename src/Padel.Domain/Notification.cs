namespace Padel.Domain;

public enum NotificationKind
{
    MatchFull,
    MatchReleased,
    MatchCancelled,
    Reminder,
}

/// <summary>
/// A message to a player, stored first and sent later (an outbox). Storing it in the same save as
/// the change that caused it means a message is never lost and never sent for a change that did not happen.
/// </summary>
public sealed class Notification
{
    /// <summary>After this many failed sends the message is left alone.</summary>
    public const int MaxAttempts = 5;

    private Notification()
    {
        Subject = string.Empty;
        Body = string.Empty;
        DedupKey = string.Empty;
    }

    public Notification(Guid playerId, NotificationKind kind, string subject, string body, string dedupKey, DateTimeOffset createdAt)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(subject);
        ArgumentException.ThrowIfNullOrWhiteSpace(body);
        ArgumentException.ThrowIfNullOrWhiteSpace(dedupKey);
        Id = Guid.NewGuid();
        PlayerId = playerId;
        Kind = kind;
        Subject = subject;
        Body = body;
        DedupKey = dedupKey;
        CreatedAt = createdAt;
    }

    public Guid Id { get; private set; }

    public Guid PlayerId { get; private set; }

    public NotificationKind Kind { get; private set; }

    public string Subject { get; private set; }

    public string Body { get; private set; }

    /// <summary>Unique: the same event cannot produce the same message twice.</summary>
    public string DedupKey { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    public DateTimeOffset? SentAt { get; private set; }

    public int Attempts { get; private set; }

    public string? LastError { get; private set; }

    public bool IsPending => SentAt is null && Attempts < MaxAttempts;

    public void MarkSent(DateTimeOffset now)
    {
        SentAt = now;
        Attempts++;
        LastError = null;
    }

    public void MarkFailed(string error)
    {
        Attempts++;
        LastError = error.Length > 300 ? error[..300] : error;
    }
}
