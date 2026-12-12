#pragma warning disable CS1591 // property names are self-describing; the type itself is documented
using Nuvanta.Domain.Entities;
namespace Nuvanta.Domain.Authentication;

/// <summary>A single-use, time-limited token for resetting a password. Only a hash of the token is stored.</summary>
public class PasswordResetToken
{
    public int PasswordResetTokenID { get; set; }
    public int UserID { get; set; }
    public string TokenHash { get; set; } = string.Empty;
    public DateTime ExpiresAtUtc { get; set; }
    public DateTime CreatedAtUtc { get; set; }
    public DateTime? UsedAtUtc { get; set; }

    public User User { get; set; } = null!;
}
