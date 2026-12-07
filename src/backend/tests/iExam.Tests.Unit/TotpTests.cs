using iExam.Infrastructure.Identity;
using Shouldly;
using Xunit;

namespace iExam.Tests.Unit;

public sealed class TotpTests
{
    // RFC 6238 Appendix B reference seed "12345678901234567890" (ASCII) encoded as Base32.
    private const string RfcSeed = "GEZDGNBVGY3TQOJQGEZDGNBVGY3TQOJQ";

    [Theory]
    [InlineData(59, "287082")]       // counter 1
    [InlineData(1111111109, "081804")]
    [InlineData(1111111111, "050471")]
    [InlineData(1234567890, "005924")]
    [InlineData(2000000000, "279037")]
    public void Compute_matches_rfc6238_sha1_vectors(long unixSeconds, string expected)
    {
        var at = DateTimeOffset.FromUnixTimeSeconds(unixSeconds);
        Totp.Compute(RfcSeed, at).ShouldBe(expected);
    }

    [Fact]
    public void Verify_accepts_the_code_for_the_current_step()
    {
        var at = DateTimeOffset.FromUnixTimeSeconds(59);
        Totp.Verify(RfcSeed, "287082", at).ShouldBeTrue();
    }

    [Fact]
    public void Verify_tolerates_one_step_of_clock_skew()
    {
        var code = Totp.Compute(RfcSeed, DateTimeOffset.FromUnixTimeSeconds(59));
        // 30s later the server is one step ahead; the ±1 window must still accept the prior code.
        Totp.Verify(RfcSeed, code, DateTimeOffset.FromUnixTimeSeconds(89)).ShouldBeTrue();
    }

    [Fact]
    public void Verify_rejects_a_code_two_steps_away()
    {
        var code = Totp.Compute(RfcSeed, DateTimeOffset.FromUnixTimeSeconds(59));
        Totp.Verify(RfcSeed, code, DateTimeOffset.FromUnixTimeSeconds(130)).ShouldBeFalse();
    }

    [Fact]
    public void Verify_rejects_a_wrong_code()
    {
        Totp.Verify(RfcSeed, "000000", DateTimeOffset.FromUnixTimeSeconds(59)).ShouldBeFalse();
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("12345")]      // too short
    [InlineData("1234567")]    // too long
    [InlineData("abcdef")]     // non-digit
    public void Verify_rejects_malformed_input(string? code)
    {
        Totp.Verify(RfcSeed, code, DateTimeOffset.FromUnixTimeSeconds(59)).ShouldBeFalse();
    }

    [Fact]
    public void Verify_rejects_when_no_key_is_enrolled()
    {
        Totp.Verify(null, "287082", DateTimeOffset.FromUnixTimeSeconds(59)).ShouldBeFalse();
    }

    [Fact]
    public void GenerateKey_round_trips_through_compute_and_verify()
    {
        var key = Totp.GenerateKey();
        key.ShouldNotBeNullOrWhiteSpace();

        var at = DateTimeOffset.UtcNow;
        var code = Totp.Compute(key, at);
        Totp.Verify(key, code, at).ShouldBeTrue();
    }

    [Fact]
    public void BuildOtpauthUri_carries_the_secret_and_sha1_parameters()
    {
        var uri = Totp.BuildOtpauthUri("iExam", "root@iexam", RfcSeed);
        uri.ShouldStartWith("otpauth://totp/iExam:root@iexam");
        uri.ShouldContain($"secret={RfcSeed}");
        uri.ShouldContain("algorithm=SHA1");
        uri.ShouldContain("digits=6");
        uri.ShouldContain("period=30");
    }
}
