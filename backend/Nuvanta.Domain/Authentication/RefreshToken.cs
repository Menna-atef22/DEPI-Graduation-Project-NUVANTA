#pragma warning disable CS1591 // property names are self-describing; the type itself is documented
using Nuvanta.Domain.Entities;
namespace Nuvanta.Domain.Authentication;

/// <summary>A long-lived token that lets a signed-in user get a new access token. Only a hash is stored, and each token is used once (rotation).</summary>
public class RefreshToken
{
    public int RefreshTokenID { get; set; }
    public int UserID { get; set; }
    public string TokenHash { get; set; } = string.Empty;
    public DateTime ExpiresAtUtc { get; set; }
    public DateTime CreatedAtUtc { get; set; }
    public DateTime? RevokedAtUtc { get; set; }
    public string? ReplacedByTokenHash { get; set; }
    public string? DeviceInfo { get; set; }

    public User User { get; set; } = null!;
}
