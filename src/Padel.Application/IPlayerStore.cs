using Padel.Domain;

namespace Padel.Application;

public sealed record PlayerCredentials(Player Player, string? PasswordHash);

public interface IPlayerStore
{
    Task<PlayerCredentials?> FindByEmailAsync(string email, CancellationToken cancellationToken = default);

    Task<Player?> FindAsync(Guid id, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<Player>> FindManyAsync(IReadOnlyCollection<Guid> ids, CancellationToken cancellationToken = default);

    /// <summary>Fails with <see cref="DomainError.EmailTaken"/> when the email is already registered.</summary>
    Task<Result> AddAsync(Player player, string passwordHash, CancellationToken cancellationToken = default);
}
