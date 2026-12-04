namespace Padel.Application;

public interface IPasswordHasher
{
    string Hash(string password);

    /// <summary>
    /// Checks a password. A null hash (unknown account) still costs the same time as a real check,
    /// so the answer time does not reveal whether an email is registered.
    /// </summary>
    bool Verify(string? hash, string password);
}
