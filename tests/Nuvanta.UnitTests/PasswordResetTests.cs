using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging.Abstractions;
using System.Text.RegularExpressions;
using Nuvanta.Application.Authentication;
using Nuvanta.Application.Interfaces;
using Nuvanta.Application.Services;
using Nuvanta.Domain.Entities;
using Nuvanta.UnitTests.TestSupport;

namespace Nuvanta.UnitTests;

public class PasswordResetTests
{
    private sealed class FakeJwt : IJwtTokenService
    {
        private int _n;
        public (string Token, DateTime ExpiresAtUtc) GenerateAccessToken(User user, IEnumerable<string> roles, IEnumerable<string> permissions) => ("access", DateTime.UtcNow.AddMinutes(30));
        public string GenerateSecureRandomToken() => "reset-token-" + (++_n);
        public string HashToken(string rawToken) => "hash:" + rawToken;
    }

    private sealed class FakeEnv : IHostEnvironment
    {
        public string EnvironmentName { get; set; } = Environments.Production;
        public string ApplicationName { get; set; } = "test";
        public string ContentRootPath { get; set; } = ".";
        public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
    }

    private sealed class RecordingEmail : IEmailSender
    {
        public List<(string To, string Subject, string Body)> Sent { get; } = new();
        public bool Succeeds { get; set; } = true;
        public Task<bool> SendAsync(string to, string subject, string body, CancellationToken ct = default)
        {
            Sent.Add((to, subject, body));
            return Task.FromResult(Succeeds);
        }
    }

    private static (AuthService Service, InMemoryUnitOfWork Uow, RecordingEmail Email) Setup(string environment = "Production")
    {
        var uow = new InMemoryUnitOfWork();
        uow.Set<User>().Add(new User { UserID = 1, CompanyID = 1, FirstName = "Mona", LastName = "A", Email = "mona@x.com", IsActive = true, PasswordHash = "old" });
        var email = new RecordingEmail();
        var config = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?> { ["App:PublicBaseUrl"] = "https://erp.example.com/" }).Build();
        var service = new AuthService(uow, new FakeJwt(), new FakeUser { UserId = null, CompanyId = null }, new PasswordHasher<User>(), config,
            new FakeEnv { EnvironmentName = environment }, NullLogger<AuthService>.Instance, email);
        return (service, uow, email);
    }

    private static string TokenFrom(string body) => Uri.UnescapeDataString(Regex.Match(body, @"token=([^&\s]+)").Groups[1].Value);

    [Fact]
    public async Task The_reset_link_is_emailed_and_works_and_the_token_is_not_in_the_response_in_production()
    {
        var (service, _, email) = Setup();

        var response = (await service.ForgotPasswordAsync(new ForgotPasswordRequestDto("Mona@X.com"))).Value!;

        Assert.Null(response.DevResetToken);                       // production never returns the token
        var mail = Assert.Single(email.Sent);
        Assert.Equal("mona@x.com", mail.To);
        Assert.Contains("https://erp.example.com/reset-password?email=mona%40x.com&token=reset-token-1", mail.Body);

        var reset = await service.ResetPasswordAsync(new ResetPasswordRequestDto("mona@x.com", TokenFrom(mail.Body), "N3w!Passw0rd"));
        Assert.True(reset.IsSuccess);
        // a reset token is single-use
        Assert.Equal("INVALID_RESET_TOKEN", (await service.ResetPasswordAsync(new ResetPasswordRequestDto("mona@x.com", TokenFrom(mail.Body), "An0ther!Passw0rd"))).ErrorCode);
    }

    [Fact]
    public async Task An_unknown_email_gets_the_same_answer_and_no_email_is_sent()
    {
        var (service, _, email) = Setup();
        var known = (await service.ForgotPasswordAsync(new ForgotPasswordRequestDto("mona@x.com"))).Value!;
        var unknown = (await service.ForgotPasswordAsync(new ForgotPasswordRequestDto("nobody@x.com"))).Value!;

        Assert.Equal(known.Message, unknown.Message);   // does not reveal which addresses have an account
        Assert.Single(email.Sent);
    }

    [Fact]
    public async Task Asking_again_cancels_the_earlier_link()
    {
        var (service, _, email) = Setup();
        await service.ForgotPasswordAsync(new ForgotPasswordRequestDto("mona@x.com"));
        await service.ForgotPasswordAsync(new ForgotPasswordRequestDto("mona@x.com"));
        var first = TokenFrom(email.Sent[0].Body);
        var second = TokenFrom(email.Sent[1].Body);

        Assert.Equal("INVALID_RESET_TOKEN", (await service.ResetPasswordAsync(new ResetPasswordRequestDto("mona@x.com", first, "N3w!Passw0rd"))).ErrorCode);
        Assert.True((await service.ResetPasswordAsync(new ResetPasswordRequestDto("mona@x.com", second, "N3w!Passw0rd"))).IsSuccess);
    }

    [Fact]
    public async Task A_mail_failure_does_not_break_the_request_or_leak_the_token()
    {
        var (service, _, email) = Setup();
        email.Succeeds = false;

        var result = await service.ForgotPasswordAsync(new ForgotPasswordRequestDto("mona@x.com"));

        Assert.True(result.IsSuccess);
        Assert.Null(result.Value!.DevResetToken);
    }

    [Fact]
    public async Task Development_still_returns_the_token_for_local_testing()
    {
        var (service, _, _) = Setup("Development");
        Assert.Equal("reset-token-1", (await service.ForgotPasswordAsync(new ForgotPasswordRequestDto("mona@x.com"))).Value!.DevResetToken);
    }
}
