using iExam.Modules.Delivery.Security;
using Shouldly;
using Xunit;

namespace iExam.Tests.Unit;

public sealed class ExamPasswordHasherTests
{
    private readonly ExamPasswordHasher _hasher = new(new ExamSecurityOptions { PasswordPepper = "test-pepper" });

    [Fact]
    public void Verify_accepts_the_correct_password()
    {
        var hash = _hasher.Hash("S3cret!exam");
        _hasher.Verify("S3cret!exam", hash).ShouldBeTrue();
    }

    [Fact]
    public void Verify_rejects_a_wrong_password()
    {
        var hash = _hasher.Hash("S3cret!exam");
        _hasher.Verify("wrong", hash).ShouldBeFalse();
    }

    [Fact]
    public void Hash_depends_on_the_pepper()
    {
        var a = new ExamPasswordHasher(new ExamSecurityOptions { PasswordPepper = "pepper-a" }).Hash("pw");
        var b = new ExamPasswordHasher(new ExamSecurityOptions { PasswordPepper = "pepper-b" }).Hash("pw");
        a.ShouldNotBe(b);
    }
}

public sealed class ExamSessionTokenTests
{
    private readonly ExamSessionTokenService _tokens = new(new ExamSecurityOptions { SessionSigningKey = "k" });

    [Fact]
    public void Round_trips_a_valid_token()
    {
        var token = _tokens.Issue(candidateId: 4242, DateTimeOffset.UtcNow.AddHours(1));
        _tokens.TryValidate(token, out var candidateId).ShouldBeTrue();
        candidateId.ShouldBe(4242);
    }

    [Fact]
    public void Rejects_an_expired_token()
    {
        var token = _tokens.Issue(1, DateTimeOffset.UtcNow.AddSeconds(-1));
        _tokens.TryValidate(token, out _).ShouldBeFalse();
    }

    [Fact]
    public void Rejects_a_tampered_token()
    {
        var token = _tokens.Issue(1, DateTimeOffset.UtcNow.AddHours(1));
        var tampered = token[..^2] + (token[^1] == 'a' ? "bb" : "aa");
        _tokens.TryValidate(tampered, out _).ShouldBeFalse();
    }

    [Fact]
    public void Rejects_a_token_signed_with_a_different_key()
    {
        var token = _tokens.Issue(1, DateTimeOffset.UtcNow.AddHours(1));
        var other = new ExamSessionTokenService(new ExamSecurityOptions { SessionSigningKey = "different" });
        other.TryValidate(token, out _).ShouldBeFalse();
    }
}
