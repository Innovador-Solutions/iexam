using iExam.Infrastructure.Security;
using iExam.Modules.Registration.Application;
using Shouldly;
using Xunit;

namespace iExam.Tests.Unit;

public sealed class ExamCredentialProtectorTests
{
    private readonly ExamCredentialProtector _p = new(new ExamCredentialOptions { Pepper = "p", EncryptionKey = "k" });

    [Fact]
    public void Generated_password_uses_unambiguous_alphabet_and_length()
    {
        var pw = _p.Generate();
        pw.Length.ShouldBe(10);
        pw.ShouldNotContain("0");
        pw.ShouldNotContain("O");
        pw.ShouldNotContain("1");
        pw.ShouldNotContain("I");
    }

    [Fact]
    public void Generated_passwords_are_distinct()
    {
        var set = new HashSet<string>();
        for (var i = 0; i < 500; i++)
        {
            set.Add(_p.Generate());
        }

        set.Count.ShouldBe(500);
    }

    [Fact]
    public void Hmac_verifies_and_rejects()
    {
        var pw = _p.Generate();
        var h = _p.Hmac(pw);
        _p.Verify(pw, h).ShouldBeTrue();
        _p.Verify("WRONGVALUE", h).ShouldBeFalse();
    }

    [Fact]
    public void Encrypt_decrypt_round_trips()
    {
        var pw = _p.Generate();
        _p.Decrypt(_p.Encrypt(pw)).ShouldBe(pw);
    }

    [Fact]
    public void Hmac_depends_on_pepper()
    {
        var pw = "SAMEPASS12";
        var a = new ExamCredentialProtector(new ExamCredentialOptions { Pepper = "a" }).Hmac(pw);
        var b = new ExamCredentialProtector(new ExamCredentialOptions { Pepper = "b" }).Hmac(pw);
        a.ShouldNotBe(b);
    }
}

public sealed class QrTokenServiceTests
{
    private readonly QrTokenService _qr = new(new ExamCredentialProtector(new ExamCredentialOptions { Pepper = "qr" }));

    [Fact]
    public void Issued_token_resolves_to_the_registration()
    {
        var issued = _qr.Issue(registrationId: 777, admitCardVersion: 1);
        _qr.TryResolve(issued.Token).ShouldBe(777);
    }

    [Fact]
    public void Tampered_token_is_rejected()
    {
        var issued = _qr.Issue(777, 1);
        var tampered = issued.Token[..^2] + (issued.Token[^1] == 'a' ? "bb" : "aa");
        _qr.TryResolve(tampered).ShouldBeNull();
    }

    [Fact]
    public void Token_signed_with_another_key_is_rejected()
    {
        var issued = _qr.Issue(777, 1);
        var other = new QrTokenService(new ExamCredentialProtector(new ExamCredentialOptions { Pepper = "different" }));
        other.TryResolve(issued.Token).ShouldBeNull();
    }

    [Fact]
    public void Changing_registration_id_in_the_token_breaks_the_signature()
    {
        var issued = _qr.Issue(777, 1);
        var forged = "888" + issued.Token[3..];
        _qr.TryResolve(forged).ShouldBeNull();
    }
}
