using Nuvanta.Application.Authentication;
using Nuvanta.Application.Common;

namespace Nuvanta.UnitTests;

public class EmailRoutingTests
{
    private static EmailSettings Settings(string? host = "mailpit", string? relay = "smtp.gmail.com") => new() { Host = host, RelayHost = relay };

    [Fact]
    public void A_real_address_goes_to_the_capture_inbox_and_the_real_server()
        => Assert.Equal(new EmailRouting.Route(true, true), EmailRouting.Decide(Settings(), "someone@gmail.com"));

    [Theory]
    [InlineData("cfo@advancedtech.com")]
    [InlineData("a@mail.advancedtech.com")]
    [InlineData("x@nuvanta.local")]
    [InlineData("nobody")]
    public void Sample_addresses_never_leave_the_machine(string address)
        => Assert.Equal(new EmailRouting.Route(true, false), EmailRouting.Decide(Settings(), address));

    [Fact]
    public void Without_a_relay_everything_stays_local()
        => Assert.Equal(new EmailRouting.Route(true, false), EmailRouting.Decide(Settings(relay: null), "someone@gmail.com"));

    [Fact]
    public void Without_a_capture_inbox_a_real_address_still_goes_out_and_a_sample_address_goes_nowhere()
    {
        Assert.Equal(new EmailRouting.Route(false, true), EmailRouting.Decide(Settings(host: ""), "someone@gmail.com"));
        Assert.Equal(new EmailRouting.Route(false, false), EmailRouting.Decide(Settings(host: ""), "cfo@advancedtech.com"));
    }
}

public class ResetLinkBaseTests
{
    private const string Configured = "http://localhost:8080";
    private static readonly string[] Allowed = ["https://erp.company.com"];

    [Theory]
    [InlineData("http://localhost:8080", "http://localhost:8080")]
    [InlineData("https://erp.company.com", "https://erp.company.com")]
    [InlineData("https://erp.company.com/", "https://erp.company.com")]
    public void A_configured_or_allowed_origin_is_used(string origin, string expected)
        => Assert.Equal(expected, ResetLinkBase.Resolve(origin, Configured, Allowed, false));

    [Theory]
    [InlineData("https://evil.example")]
    [InlineData("http://192.168.1.20:8080")]
    [InlineData("javascript:alert(1)")]
    [InlineData("http://user:pw@erp.company.com")]
    [InlineData("https://erp.company.com/path")]
    [InlineData("")]
    [InlineData(null)]
    public void Anything_else_falls_back_to_the_configured_address_in_production(string? origin)
        => Assert.Equal(Configured, ResetLinkBase.Resolve(origin, Configured, Allowed, false));

    [Theory]
    [InlineData("http://192.168.1.20:8080", "http://192.168.1.20:8080")]
    [InlineData("http://10.0.0.5", "http://10.0.0.5")]
    [InlineData("http://localhost:4200", "http://localhost:4200")]
    [InlineData("https://evil.example", "http://localhost:8080")]
    [InlineData("http://172.32.0.1", "http://localhost:8080")]
    public void In_development_a_teammate_on_the_local_network_gets_a_link_that_opens(string origin, string expected)
        => Assert.Equal(expected, ResetLinkBase.Resolve(origin, Configured, Allowed, true));
}
