using AlRabee.Application.Identity;
using AlRabee.Infrastructure.Identity;

namespace AlRabee.UnitTests.Identity;

public sealed class RegistrationUseCaseTests
{
    [Fact]
    public async Task Invalid_registration_never_hashes_or_writes()
    {
        var store = new Store();
        var passwords = new Credentials();
        var service = new RegistrationService(store, passwords, new EmailVerificationTokens(TimeProvider.System));
        var result = await service.RegisterAsync("a@example.invalid", "Ahmed", "Admin", "synthetic phrase");
        Assert.True(result.IsFailure);
        Assert.Equal(0, passwords.Calls);
        Assert.Equal(0, store.Calls);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Registration_delivers_only_for_a_committed_account(bool created)
    {
        var store = new Store { Created = created };
        var passwords = new Credentials();
        var service = new RegistrationService(store, passwords, new EmailVerificationTokens(TimeProvider.System));
        var result = await service.RegisterAsync(" a@example.invalid ", "Ahmed", "Candidate", "synthetic phrase");
        Assert.True(result.IsSuccess);
        Assert.Equal(created, result.Value.DeliveryToken is not null);
        Assert.Equal(1, passwords.Calls);
        Assert.Equal(1, store.Calls);
        Assert.Equal("A@EXAMPLE.INVALID", store.Email);
        Assert.Equal("encoded-credential", store.Hash);
        Assert.Equal(64, store.Digest!.Length);
        if (created)
            Assert.Equal(result.Value.DeliveryToken!.Digest, store.Digest);
    }

    [Fact]
    public async Task Confirmation_rejects_malformed_secrets_without_accessing_store()
    {
        var store = new Store();
        var service = new ConfirmEmailService(store, new EmailVerificationTokens(TimeProvider.System), new Credentials(), TimeProvider.System);
        Assert.False(await service.ConfirmAsync(null, "synthetic phrase"));
        Assert.False(await service.ConfirmAsync(new string('z', 64), "synthetic phrase"));
        Assert.Equal(0, store.Calls);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("short")]
    public async Task Confirmation_requires_valid_mailbox_owner_password(string? password)
    {
        var store = new Store();
        var credentials = new Credentials();
        var tokens = new EmailVerificationTokens(TimeProvider.System);
        var service = new ConfirmEmailService(store, tokens, credentials, TimeProvider.System);
        Assert.False(await service.ConfirmAsync(tokens.Issue().Secret, password));
        Assert.Equal(0, credentials.Calls);
        Assert.Equal(0, store.Calls);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Confirmation_passes_only_the_digest_and_returns_store_outcome(bool confirmed)
    {
        var store = new Store { Confirmed = confirmed };
        var tokens = new EmailVerificationTokens(TimeProvider.System);
        var token = tokens.Issue();
        var service = new ConfirmEmailService(store, tokens, new Credentials(), TimeProvider.System);
        Assert.Equal(confirmed, await service.ConfirmAsync(token.Secret, "synthetic final phrase"));
        Assert.Equal(token.Digest, store.Digest);
        Assert.NotEqual(token.Secret, store.Digest);
        Assert.Equal("encoded-credential", store.Hash);
    }

    [Fact]
    public async Task Resend_rejects_invalid_address_without_accessing_store()
    {
        var store = new Store();
        var service = new ResendVerificationService(store, new EmailVerificationTokens(TimeProvider.System));
        Assert.Null(await service.ResendAsync("invalid"));
        Assert.Equal(0, store.Calls);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("Original@Example.invalid")]
    public async Task Resend_delivers_only_to_the_registered_address(string? recipient)
    {
        var store = new Store { Recipient = recipient };
        var service = new ResendVerificationService(store, new EmailVerificationTokens(TimeProvider.System));
        var delivery = await service.ResendAsync(" original@example.invalid ");
        Assert.Equal("ORIGINAL@EXAMPLE.INVALID", store.Email);
        Assert.Equal(TimeSpan.FromMinutes(2), store.Interval);
        Assert.Equal(recipient, delivery?.Email);
        if (delivery is not null)
            Assert.Equal(store.Digest, delivery.Token.Digest);
    }

    private sealed class Credentials : IPasswordCredentialService
    {
        public int Calls { get; private set; }
        public string Hash(string password) { Calls++; return "encoded-credential"; }
        public CredentialVerification Verify(string password, string encodedHash) => throw new NotSupportedException();
    }

    private sealed class Store : IRegistrationStore
    {
        public bool Created { get; init; }
        public bool Confirmed { get; init; }
        public string? Recipient { get; init; }
        public int Calls { get; private set; }
        public string? Email { get; private set; }
        public string? Hash { get; private set; }
        public string? Digest { get; private set; }
        public TimeSpan Interval { get; private set; }

        public Task<bool> TryCreateAsync(RegistrationDetails details, string passwordHash, string digest,
            DateTimeOffset issuedAt, DateTimeOffset expiresAt, CancellationToken cancellationToken = default)
        {
            Calls++;
            Email = details.NormalizedEmail;
            Hash = passwordHash;
            Digest = digest;
            return Task.FromResult(Created);
        }

        public Task<bool> TryConfirmAsync(string digest, string finalPasswordHash, DateTimeOffset now, CancellationToken cancellationToken = default)
        {
            Calls++;
            Digest = digest;
            Hash = finalPasswordHash;
            return Task.FromResult(Confirmed);
        }

        public Task<string?> TryRotateAsync(string normalizedEmail, string digest, DateTimeOffset issuedAt,
            DateTimeOffset expiresAt, DateTimeOffset issuedBeforeOrAt, CancellationToken cancellationToken = default)
        {
            Calls++;
            Email = normalizedEmail;
            Digest = digest;
            Interval = issuedAt - issuedBeforeOrAt;
            return Task.FromResult(Recipient);
        }
    }
}
