using Padel.Domain;

namespace Padel.Application;

public interface INotificationOutbox
{
    /// <summary>Tracks a message. It is stored by the next save of the shared unit of work, together with the change that caused it.</summary>
    void Queue(Notification notification);

    /// <summary>Which of these keys already have a message (sent or not).</summary>
    Task<IReadOnlySet<string>> ExistingKeysAsync(IReadOnlyCollection<string> dedupKeys, CancellationToken cancellationToken = default);

    /// <summary>Messages still to send, oldest first.</summary>
    Task<IReadOnlyList<Notification>> ListPendingAsync(int max, CancellationToken cancellationToken = default);

    Task SaveChangesAsync(CancellationToken cancellationToken = default);
}

public sealed record MailMessage(string ToEmail, string ToName, string Subject, string Body);

public interface IMailSender
{
    /// <summary>Throws when the message could not be handed over; the caller retries later.</summary>
    Task SendAsync(MailMessage message, CancellationToken cancellationToken = default);
}
