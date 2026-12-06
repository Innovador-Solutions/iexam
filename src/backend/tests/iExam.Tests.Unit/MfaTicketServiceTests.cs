using iExam.Modules.Identity.Application;
using Microsoft.AspNetCore.DataProtection;
using Shouldly;
using Xunit;

namespace iExam.Tests.Unit;

public sealed class MfaTicketServiceTests
{
    private static MfaTicketService NewService(IDataProtectionProvider? provider = null)
        => new(provider ?? new EphemeralDataProtectionProvider());

    [Fact]
    public void Issue_then_resolve_round_trips_the_user_id()
    {
        var svc = NewService();
        var ticket = svc.Issue(4242);
        svc.Resolve(ticket).ShouldBe(4242);
    }

    [Fact]
    public void Resolve_rejects_null_or_blank()
    {
        var svc = NewService();
        svc.Resolve(null).ShouldBeNull();
        svc.Resolve("").ShouldBeNull();
        svc.Resolve("   ").ShouldBeNull();
    }

    [Fact]
    public void Resolve_rejects_a_tampered_ticket()
    {
        var svc = NewService();
        var ticket = svc.Issue(7);
        var tampered = ticket[..^2] + (ticket.EndsWith('A') ? "BB" : "AA");
        svc.Resolve(tampered).ShouldBeNull();
    }

    [Fact]
    public void A_ticket_cannot_be_resolved_by_a_service_with_a_different_key()
    {
        var issuer = NewService();
        var attacker = NewService(); // different ephemeral key ring
        var ticket = issuer.Issue(99);
        attacker.Resolve(ticket).ShouldBeNull();
    }

    [Fact]
    public void Resolve_rejects_arbitrary_garbage()
    {
        var svc = NewService();
        svc.Resolve("not-a-real-ticket").ShouldBeNull();
    }
}
