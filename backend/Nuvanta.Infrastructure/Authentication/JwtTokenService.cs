using Nuvanta.Application.Authentication;
using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using Microsoft.Extensions.Configuration;
using Microsoft.IdentityModel.Tokens;
using Nuvanta.Application.Common.Security;
using Nuvanta.Domain.Entities;

namespace Nuvanta.Infrastructure.Authentication;

/// <summary>Creates signed JWT access tokens and random tokens, and hashes tokens for storage.</summary>
public sealed class JwtTokenService : IJwtTokenService
{
    private readonly IConfiguration _config;

    /// <summary>
    /// Creates the service.
    /// </summary>
    /// <param name="config">The configuration that holds the signing key and token lifetimes.</param>
    public JwtTokenService(IConfiguration config)
    {
        _config = config;
    }

    /// <inheritdoc />
    public (string Token, DateTime ExpiresAtUtc) GenerateAccessToken(
        User user,
        IEnumerable<string> roles,
        IEnumerable<string> permissions)
    {
        var secretKey = _config["Jwt:Key"];
        if (string.IsNullOrWhiteSpace(secretKey) || secretKey.Length < 32)
            throw new InvalidOperationException(
                "Jwt:Key is missing or shorter than 32 characters. Configure it via user-secrets or environment variables.");

        var issuer = _config["Jwt:Issuer"] ?? "Nuvanta.API";
        var audience = _config["Jwt:Audience"] ?? "Nuvanta.Client";
        var expiryMinutes = _config.GetValue<int?>("Jwt:AccessTokenMinutes") ?? 30;

        var now = DateTime.UtcNow;
        var expires = now.AddMinutes(expiryMinutes);

        var claims = new List<Claim>
        {
            new(JwtRegisteredClaimNames.Sub, user.UserID.ToString()),
            new(JwtRegisteredClaimNames.Jti, Guid.NewGuid().ToString()),
            new(JwtRegisteredClaimNames.Email, user.Email),
            new(ClaimTypes.NameIdentifier, user.UserID.ToString()),
            new(ClaimTypes.Email, user.Email),
            new(ClaimTypes.Name, $"{user.FirstName} {user.LastName}".Trim()),
            new(NuvantaClaimTypes.UserId, user.UserID.ToString()),
            new(NuvantaClaimTypes.CompanyId, user.CompanyID.ToString())
        };

        if (user.BranchID.HasValue)
            claims.Add(new Claim(NuvantaClaimTypes.BranchId, user.BranchID.Value.ToString()));

        if (user.DepartmentID.HasValue)
            claims.Add(new Claim(NuvantaClaimTypes.DepartmentId, user.DepartmentID.Value.ToString()));

        foreach (var role in roles.Distinct())
            claims.Add(new Claim(ClaimTypes.Role, role));

        foreach (var permission in permissions.Distinct())
            claims.Add(new Claim(NuvantaClaimTypes.Permission, permission));

        var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(secretKey));
        var credentials = new SigningCredentials(key, SecurityAlgorithms.HmacSha256);

        var tokenDescriptor = new JwtSecurityToken(
            issuer: issuer,
            audience: audience,
            claims: claims,
            notBefore: now,
            expires: expires,
            signingCredentials: credentials);

        var encodedToken = new JwtSecurityTokenHandler().WriteToken(tokenDescriptor);
        return (encodedToken, expires);
    }

    /// <inheritdoc />
    public string GenerateSecureRandomToken()
    {
        var randomBytes = RandomNumberGenerator.GetBytes(64);
        return Convert.ToBase64String(randomBytes)
            .Replace("+", "-")
            .Replace("/", "_")
            .TrimEnd('=');
    }

    /// <inheritdoc />
    public string HashToken(string rawToken)
    {
        var bytes = SHA256.HashData(Encoding.UTF8.GetBytes(rawToken));
        return Convert.ToHexString(bytes);
    }
}
