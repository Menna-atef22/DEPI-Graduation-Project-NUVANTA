using Nuvanta.Domain.Entities;

namespace Nuvanta.Application.Authentication;

/// <summary>Creates and hashes the tokens used for sign-in.</summary>
public interface IJwtTokenService
{
    /// <summary>
    /// Creates a signed JWT access token carrying the user identity, roles and permissions.
    /// </summary>
    /// <returns>The token and its expiry time in UTC.</returns>
    (string Token, DateTime ExpiresAtUtc) GenerateAccessToken(
        User user,
        IEnumerable<string> roles,
        IEnumerable<string> permissions);

    /// <summary>
    /// Creates a cryptographically random token (used for refresh and reset tokens).
    /// </summary>
    /// <returns>The token text.</returns>
    string GenerateSecureRandomToken();
    /// <summary>
    /// Hashes a token so only the hash is stored in the database.
    /// </summary>
    /// <returns>The hash.</returns>
    string HashToken(string rawToken);
}
