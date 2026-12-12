using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging.Abstractions;
using Nuvanta.Application.Authentication;
using Nuvanta.Application.Interfaces;
using Nuvanta.Application.Services;
using Nuvanta.Domain.Entities;
using Nuvanta.UnitTests.TestSupport;

namespace Nuvanta.UnitTests;

public class LoginLockoutTests
{
    private const string Good = "G00d!Passw0rd";

    private sealed class FakeJwt : IJwtTokenService
    {
        public (string Token, DateTime ExpiresAtUtc) GenerateAccessToken(User user, IEnumerable<string> roles, IEnumerable<string> permissions) => ("access", DateTime.UtcNow.AddMinutes(30));
        public string GenerateSecureRandomToken() => Guid.NewGuid().ToString("N");
        public string HashToken(string rawToken) => "hash:" + rawToken;
    }

    private sealed class FakeEnv : IHostEnvironment
    {
        public string EnvironmentName { get; set; } = Environments.Production;
        public string ApplicationName { get; set; } = "test";
        public string ContentRootPath { get; set; } = ".";
        public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
    }

    private sealed class NoEmail : IEmailSender
    {
        public Task<bool> SendAsync(string to, string subject, string body, CancellationToken ct = default) => Task.FromResult(true);
    }

    private static (AuthService Service, User User) Setup(IDictionary<string, string?>? settings = null)
    {
        var uow = new InMemoryUnitOfWork();
        var hasher = new PasswordHasher<User>();
        var user = new User { UserID = 1, CompanyID = 1, FirstName = "Mona", LastName = "A", Email = "mona@x.com", IsActive = true };
        user.PasswordHash = hasher.HashPassword(user, Good);
        uow.Set<User>().Add(user);
        var config = new ConfigurationBuilder().AddInMemoryCollection(settings ?? new Dictionary<string, string?>()).Build();
        return (new AuthService(uow, new FakeJwt(), new FakeUser(), hasher, config, new FakeEnv(), NullLogger<AuthService>.Instance, new NoEmail()), user);
    }

    private static Task<GenericResult<AuthResponseDto>> Login(AuthService s, string password) => s.LoginAsync(new LoginRequestDto("mona@x.com", password), null);

    [Fact]
    public async Task Five_wrong_passwords_lock_the_account_and_even_the_right_password_is_refused_meanwhile()
    {
        var (service, user) = Setup();

        for (var i = 1; i <= 4; i++) Assert.Equal("INVALID_CREDENTIALS", (await Login(service, "wrong")).ErrorCode);
        var fifth = await Login(service, "wrong");
        Assert.Equal("ACCOUNT_LOCKED", fifth.ErrorCode);
        Assert.Contains("minute", fifth.Error);
        Assert.NotNull(user.LockoutEndUtc);

        Assert.Equal("ACCOUNT_LOCKED", (await Login(service, Good)).ErrorCode);   // locked: the right password does not help yet
    }

    [Fact]
    public async Task When_the_lock_runs_out_the_right_password_works_and_clears_the_counters()
    {
        var (service, user) = Setup();
        for (var i = 0; i < 5; i++) await Login(service, "wrong");
        user.LockoutEndUtc = DateTime.UtcNow.AddSeconds(-1);   // the lock expired

        Assert.True((await Login(service, Good)).IsSuccess);
        Assert.Null(user.LockoutEndUtc);
        Assert.Equal(0, user.FailedLoginCount);
    }

    [Fact]
    public async Task A_good_login_resets_the_count_so_failures_must_be_in_a_row()
    {
        var (service, user) = Setup();
        for (var i = 0; i < 4; i++) await Login(service, "wrong");
        Assert.True((await Login(service, Good)).IsSuccess);
        for (var i = 0; i < 4; i++) Assert.Equal("INVALID_CREDENTIALS", (await Login(service, "wrong")).ErrorCode);   // would be locked if the count had been kept
        Assert.Null(user.LockoutEndUtc);
    }

    [Fact]
    public async Task The_limit_and_the_lock_time_are_configurable_and_zero_attempts_turns_it_off()
    {
        var (strict, _) = Setup(new Dictionary<string, string?> { ["Auth:MaxFailedAttempts"] = "2", ["Auth:LockoutMinutes"] = "30" });
        await Login(strict, "wrong");
        var second = await Login(strict, "wrong");
        Assert.Equal("ACCOUNT_LOCKED", second.ErrorCode);
        Assert.Contains("30 minute", second.Error);

        var (off, user) = Setup(new Dictionary<string, string?> { ["Auth:MaxFailedAttempts"] = "0" });
        for (var i = 0; i < 20; i++) Assert.Equal("INVALID_CREDENTIALS", (await Login(off, "wrong")).ErrorCode);
        Assert.Null(user.LockoutEndUtc);
    }
}
