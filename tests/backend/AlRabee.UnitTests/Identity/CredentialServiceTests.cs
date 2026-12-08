using AlRabee.Application.Identity;
using AlRabee.Infrastructure.Identity;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Options;

namespace AlRabee.UnitTests.Identity;

public sealed class CredentialServiceTests
{
    [Fact]
    public void Passwords_are_salted_and_verified_without_trimming()
    {
        var service = new IdentityPasswordCredentialService();
        var password = " a synthetic phrase ";
        var first = service.Hash(password);
        var second = service.Hash(password);
        Assert.NotEqual(first, second);
        Assert.DoesNotContain(password, first);
        Assert.Equal(CredentialVerification.Valid, service.Verify(password, first));
        Assert.Equal(CredentialVerification.Invalid, service.Verify(password.Trim(), first));
        Assert.Equal(CredentialVerification.Invalid, service.Verify("wrong password", second));
    }

    [Fact]
    public void Legacy_identity_hash_requests_rehash()
    {
        var old = new PasswordHasher<object>(Options.Create(new PasswordHasherOptions { IterationCount = 10_000 }));
        var password = "synthetic phrase";
        var hash = old.HashPassword(new object(), password);
        Assert.Equal(CredentialVerification.RequiresRehash, new IdentityPasswordCredentialService().Verify(password, hash));
    }

    [Fact]
    public void Invalid_hash_and_bounds_fail_closed()
    {
        var service = new IdentityPasswordCredentialService();
        Assert.Equal(CredentialVerification.Invalid, service.Verify("synthetic phrase", "not-base64!"));
        Assert.Equal(CredentialVerification.Invalid, service.Verify("", "AAAA"));
        Assert.Equal(CredentialVerification.Invalid, service.Verify("synthetic phrase", ""));
        Assert.Equal(CredentialVerification.Invalid, service.Verify(new string('a', 129), "AAAA"));
        Assert.Equal(CredentialVerification.Invalid, service.Verify("synthetic phrase", new string('A', 1025)));
        Assert.Throws<ArgumentException>(() => service.Hash(""));
    }
}
