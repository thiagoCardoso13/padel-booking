using System.ComponentModel.DataAnnotations;
using System.Security.Claims;
using System.Text;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;
using Padel.Application;
using Padel.Domain;

namespace Padel.Api;

public sealed class JwtOptions
{
    public const string Section = "Jwt";

    /// <summary>Signing secret. At least 32 characters, never committed for production.</summary>
    [Required, MinLength(32)]
    public string Key { get; set; } = string.Empty;

    [Required]
    public string Issuer { get; set; } = "padel-booking";

    [Required]
    public string Audience { get; set; } = "padel-booking-web";

    [Range(1, 24 * 60)]
    public int LifetimeMinutes { get; set; } = 8 * 60;

    public SymmetricSecurityKey SigningKey => new(Encoding.UTF8.GetBytes(Key));
}

public sealed record IssuedToken(string Token, DateTimeOffset ExpiresAt);

public sealed class TokenService(IOptions<JwtOptions> options, TimeProvider clock)
{
    public IssuedToken Issue(Player player)
    {
        ArgumentNullException.ThrowIfNull(player);
        var jwt = options.Value;
        var now = clock.GetUtcNow();
        var expires = now.AddMinutes(jwt.LifetimeMinutes);
        var descriptor = new SecurityTokenDescriptor
        {
            Issuer = jwt.Issuer,
            Audience = jwt.Audience,
            IssuedAt = now.UtcDateTime,
            NotBefore = now.UtcDateTime,
            Expires = expires.UtcDateTime,
            SigningCredentials = new SigningCredentials(jwt.SigningKey, SecurityAlgorithms.HmacSha256),
            Claims = new Dictionary<string, object>
            {
                ["sub"] = player.Id.ToString(),
                ["name"] = player.Name,
                ["role"] = player.Role.ToString(),
            },
        };
        return new IssuedToken(new JsonWebTokenHandler().CreateToken(descriptor), expires);
    }
}

public static class UserClaims
{
    public static Actor ToActor(this ClaimsPrincipal user)
    {
        ArgumentNullException.ThrowIfNull(user);
        var id = Guid.Parse(user.FindFirstValue("sub")!);
        return new Actor(id, user.IsInRole(nameof(PlayerRole.Owner)));
    }
}
