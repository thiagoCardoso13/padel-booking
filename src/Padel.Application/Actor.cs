namespace Padel.Application;

/// <summary>Who is asking. Owners can see and change any booking; players only their own.</summary>
public sealed record Actor(Guid PlayerId, bool IsOwner);
