namespace Padel.Domain;

public enum PlayerRole
{
    Player,
    Owner,
}

/// <summary>A club member. Level is on the 1.0 to 7.0 padel scale. The password hash is not part of the domain.</summary>
public sealed record Player(Guid Id, string Name, string Email, decimal Level, PlayerRole Role = PlayerRole.Player);
