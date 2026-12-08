namespace AlRabee.Application.Identity.Sessions;

/// <summary>Public sessions only. Staff identities and privileges are not inferred from company membership.</summary>
public sealed class PublicSessionService(ISessionStore store, IPasswordCredentialService passwords,
    ISessionTokens tokens, LoginTimingCredential dummy, TimeProvider clock)
{
    public async Task<SessionGrant?> LoginAsync(string? email, string? password, CancellationToken cancellationToken = default)
    {
        var address = PublicEmail.NormalizeInput(email);
        if (address is null || !RegistrationRules.IsValidPassword(password))
            return null;
        var account = await store.FindAsync(address.ToUpperInvariant(), cancellationToken);
        var actualHash = account is { Confirmed: true, PasswordHash: not null } ? account.PasswordHash : dummy.Hash;
        var verification = passwords.Verify(password!, actualHash);
        if (account is null || !account.Confirmed || account.PasswordHash is null ||
            account.Kind is not ("Candidate" or "Employer") || verification == CredentialVerification.Invalid)
            return null;
        var upgrade = verification == CredentialVerification.RequiresRehash ? passwords.Hash(password!) : null;
        var pair = tokens.Issue();
        var identity = await store.CreateAsync(account.UserId, account.PasswordHash, upgrade,
            pair.AccessDigest, pair.RefreshDigest, clock.GetUtcNow(), cancellationToken);
        return identity is null ? null : new SessionGrant(identity, pair);
    }

    public async Task<SessionGrant?> RefreshAsync(string? refreshToken, CancellationToken cancellationToken = default)
    {
        var digest = tokens.DigestOf(refreshToken, SessionTokenKind.Refresh);
        if (digest is null) return null;
        var pair = tokens.Issue();
        var identity = await store.RotateAsync(digest, pair.AccessDigest, pair.RefreshDigest, clock.GetUtcNow(), cancellationToken);
        return identity is null ? null : new SessionGrant(identity, pair);
    }

    public async Task<SessionIdentity?> AuthenticateAsync(string? accessToken, CancellationToken cancellationToken = default)
    {
        var digest = tokens.DigestOf(accessToken, SessionTokenKind.Access);
        return digest is null ? null : await store.AuthenticateAsync(digest, clock.GetUtcNow(), cancellationToken);
    }

    public async Task<bool> LogoutAsync(string? accessToken, CancellationToken cancellationToken = default)
    {
        var digest = tokens.DigestOf(accessToken, SessionTokenKind.Access);
        return digest is not null && await store.RevokeAsync(digest, clock.GetUtcNow(), cancellationToken);
    }
}
