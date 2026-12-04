using Padel.Domain;

namespace Padel.Application;

public sealed class AccountService(IPlayerStore players, IPasswordHasher hasher)
{
    public static string NormalizeEmail(string email)
    {
        ArgumentNullException.ThrowIfNull(email);
        return email.Trim().ToLowerInvariant();
    }

    /// <summary>Creates a regular player. Owners are not created through sign-up.</summary>
    public async Task<Result<Player>> RegisterAsync(string name, string email, string password, decimal level, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(name);
        var player = new Player(Guid.NewGuid(), name.Trim(), NormalizeEmail(email), level, PlayerRole.Player);
        var stored = await players.AddAsync(player, hasher.Hash(password), cancellationToken);
        return stored.IsSuccess ? Result<Player>.Ok(player) : Result<Player>.Fail(stored.Error!.Value);
    }

    /// <summary>Same failure for a wrong password and an unknown email.</summary>
    public async Task<Result<Player>> LoginAsync(string email, string password, CancellationToken cancellationToken = default)
    {
        var found = await players.FindByEmailAsync(NormalizeEmail(email), cancellationToken);
        var valid = hasher.Verify(found?.PasswordHash, password);
        return valid && found is not null
            ? Result<Player>.Ok(found.Player)
            : Result<Player>.Fail(DomainError.InvalidCredentials);
    }

    public Task<Player?> FindAsync(Guid id, CancellationToken cancellationToken = default) => players.FindAsync(id, cancellationToken);
}
