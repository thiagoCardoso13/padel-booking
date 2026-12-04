using Microsoft.AspNetCore.Identity;
using Padel.Application;

namespace Padel.Infrastructure.Persistence;

/// <summary>PBKDF2 with a random salt, from ASP.NET Core Identity's hasher (no user store involved).</summary>
public sealed class IdentityPasswordHasher : IPasswordHasher
{
    private static readonly PasswordHasher<object> Inner = new();
    private static readonly object Nobody = new();
    private static readonly string DummyHash = Inner.HashPassword(Nobody, "dummy-password-for-timing");

    public string Hash(string password) => Inner.HashPassword(Nobody, password);

    public bool Verify(string? hash, string password)
    {
        var result = Inner.VerifyHashedPassword(Nobody, hash ?? DummyHash, password);
        return hash is not null && result != PasswordVerificationResult.Failed;
    }
}
