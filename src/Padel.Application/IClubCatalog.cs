using Padel.Domain;

namespace Padel.Application;

/// <summary>Read access to the club's courts and players.</summary>
public interface IClubCatalog
{
    Task<IReadOnlyList<Court>> ListCourtsAsync(CancellationToken cancellationToken = default);

    Task<bool> PlayerExistsAsync(Guid playerId, CancellationToken cancellationToken = default);
}
