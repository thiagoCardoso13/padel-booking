using Padel.Domain;

namespace Padel.Application;

public sealed record MaintenanceReport(int MatchesReleased, int HoldsExpired, int RemindersQueued, int MailsSent, int MailsFailed);

/// <summary>
/// The housekeeping a background worker repeats: release matches that did not fill, tidy lapsed holds,
/// queue reminders, and send what is waiting. Every step is safe to run again and again.
/// </summary>
public sealed class MaintenanceService(
    MatchService matchService,
    IBookingRepository bookings,
    IMatchRepository matches,
    IPlayerStore players,
    IClubCatalog catalog,
    INotificationOutbox outbox,
    IMailSender mail,
    Messages messages,
    TimeProvider clock)
{
    /// <summary>How long before the start a reminder goes out.</summary>
    public static readonly TimeSpan ReminderLead = TimeSpan.FromHours(24);

    private const int BatchSize = 100;

    public async Task<MaintenanceReport> RunAsync(CancellationToken cancellationToken = default)
    {
        var released = await matchService.ReleaseDueAsync(cancellationToken);
        var expired = await bookings.ExpireLapsedHoldsAsync(clock.GetUtcNow(), cancellationToken);
        var reminders = await QueueRemindersAsync(cancellationToken);
        var (sent, failed) = await SendPendingAsync(cancellationToken);
        return new MaintenanceReport(released, expired, reminders, sent, failed);
    }

    /// <summary>One reminder per player and booking: the booker, and everyone in the match on it.</summary>
    private async Task<int> QueueRemindersAsync(CancellationToken cancellationToken)
    {
        var now = clock.GetUtcNow();
        var upcoming = await bookings.ListConfirmedStartingAsync(now, now + ReminderLead, cancellationToken);
        if (upcoming.Count == 0)
        {
            return 0;
        }

        var courts = (await catalog.ListCourtsAsync(cancellationToken)).ToDictionary(c => c.Id, c => c.Name);
        var candidates = new List<Notification>();
        foreach (var booking in upcoming)
        {
            var match = await matches.FindByBookingAsync(booking.Id, cancellationToken);
            var people = new HashSet<Guid> { booking.PlayerId };
            if (match is { Status: MatchStatus.Open or MatchStatus.Full })
            {
                people.UnionWith(match.Players);
            }

            var court = courts.GetValueOrDefault(booking.CourtId, "the court");
            candidates.AddRange(people.Select(id => messages.Reminder(id, booking, court, now)));
        }

        var existing = await outbox.ExistingKeysAsync(candidates.Select(c => c.DedupKey).ToList(), cancellationToken);
        var fresh = candidates.Where(c => !existing.Contains(c.DedupKey)).ToList();
        foreach (var notification in fresh)
        {
            outbox.Queue(notification);
        }

        await outbox.SaveChangesAsync(cancellationToken);
        return fresh.Count;
    }

    private async Task<(int Sent, int Failed)> SendPendingAsync(CancellationToken cancellationToken)
    {
        var pending = await outbox.ListPendingAsync(BatchSize, cancellationToken);
        if (pending.Count == 0)
        {
            return (0, 0);
        }

        var recipients = (await players.FindManyAsync(pending.Select(n => n.PlayerId).Distinct().ToList(), cancellationToken)).ToDictionary(p => p.Id);
        int sent = 0, failed = 0;
        foreach (var notification in pending)
        {
            try
            {
                if (!recipients.TryGetValue(notification.PlayerId, out var player))
                {
                    throw new InvalidOperationException("Recipient not found.");
                }

                await mail.SendAsync(new MailMessage(player.Email, player.Name, notification.Subject, notification.Body), cancellationToken);
                notification.MarkSent(clock.GetUtcNow());
                sent++;
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                // One bad address or a mail outage must not stop the others; it is tried again next round.
                notification.MarkFailed(ex.Message);
                failed++;
            }
        }

        await outbox.SaveChangesAsync(cancellationToken);
        return (sent, failed);
    }
}
