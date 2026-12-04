namespace Padel.Domain;

/// <summary>A club member. Level is on the 1.0 to 7.0 padel scale.</summary>
public sealed record Player(Guid Id, string Name, string Email, decimal Level);
