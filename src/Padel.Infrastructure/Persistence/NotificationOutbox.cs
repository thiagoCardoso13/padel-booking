using Microsoft.EntityFrameworkCore;
using Padel.Application;
using Padel.Domain;

namespace Padel.Infrastructure.Persistence;

public sealed class NotificationOutbox(PadelDbContext db) : INotificationOutbox
{
    public void Queue(Notification notification) => db.Notifications.Add(notification);

    public async Task<IReadOnlySet<string>> ExistingKeysAsync(IReadOnlyCollection<string> dedupKeys, CancellationToken cancellationToken = default) =>
        (await db.Notifications.AsNoTracking().Where(n => dedupKeys.Contains(n.DedupKey)).Select(n => n.DedupKey).ToListAsync(cancellationToken)).ToHashSet();

    public async Task<IReadOnlyList<Notification>> ListPendingAsync(int max, CancellationToken cancellationToken = default) =>
        await db.Notifications
            .Where(n => n.SentAt == null && n.Attempts < Notification.MaxAttempts)
            .OrderBy(n => n.CreatedAt)
            .Take(max)
            .ToListAsync(cancellationToken);

    public async Task SaveChangesAsync(CancellationToken cancellationToken = default) => await db.SaveChangesAsync(cancellationToken);
}
