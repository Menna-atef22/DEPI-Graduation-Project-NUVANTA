using Nuvanta.Domain.Entities;

namespace Nuvanta.Application.Interfaces;

public interface IJwtTokenService
{
    (string Token, DateTime ExpiresAtUtc) GenerateAccessToken(
        User user,
        IEnumerable<string> roles,
        IEnumerable<string> permissions);

    string GenerateSecureRandomToken();
    string HashToken(string rawToken);
}
