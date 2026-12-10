using AlRabee.Application.Candidates;
using AlRabee.Application.Identity;
using AlRabee.Domain.Candidates;
using AlRabee.Infrastructure.Candidates;
using AlRabee.Infrastructure.Identity;
using AlRabee.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace AlRabee.PersistenceTests;

internal static class CandidateProfileScenarios
{
    public static async Task VerifyAsync(DbContextOptions<AlRabeeDbContext> options)
    {
        var clock = TimeProvider.System;
        var credentials = new IdentityPasswordCredentialService();
        var tokens = new EmailVerificationTokens(clock);
        async Task<Guid> Register(string email, string kind)
        {
            await using var db = new AlRabeeDbContext(options);
            const string password = "synthetic candidate passphrase";
            var outcome = await new RegistrationService(new EfRegistrationStore(db, IdentityMailTestKeys.Provider, clock), credentials, tokens)
                .RegisterAsync(email, "Synthetic", kind, password);
            Assert.True(await new ConfirmEmailService(new EfRegistrationStore(db, IdentityMailTestKeys.Provider, clock), tokens, credentials, clock)
                .ConfirmAsync(outcome.Value.DeliveryToken!.Secret, password));
            return await db.Users.Where(x => x.NormalizedEmail == email.ToUpperInvariant()).Select(x => x.Id).SingleAsync();
        }
        var owner = await Register("profile-owner@example.invalid", "Candidate");
        var other = await Register("profile-other@example.invalid", "Candidate");
        var employer = await Register("profile-employer@example.invalid", "Employer");
        await using var read = new AlRabeeDbContext(options);
        var profiles = new EfCandidateProfiles(read, clock);
        Assert.Equal(0L, (await profiles.ReadAsync(owner, default))!.Version);
        Assert.Equal("Synthetic", (await profiles.ReadAsync(owner, default))!.DisplayName);
        Assert.Null(await profiles.ReadAsync(employer, default));
        Assert.Null(await profiles.ReadAsync(Guid.NewGuid(), default));
        var today = DateOnly.FromDateTime(clock.GetUtcNow().UtcDateTime);
        var profile = CandidateProfile.Create("مطور برمجيات", "نبذة", "عدن",
            [new ExperienceEntry("Synthetic company", "Engineer", today.AddYears(-1), null, "Description")],
            [new EducationEntry("Synthetic school", "Degree", today.AddYears(-5), today.AddYears(-2))],
            ["C#", "SQL"], new CandidatePreferences("Engineer", "عدن", "FullTime", true), today).Value;
        async Task<ProfileWriteOutcome> Write(Guid id, long version)
        {
            await using var db = new AlRabeeDbContext(options);
            return await new EfCandidateProfiles(db, clock).SaveAsync(id, version, profile, default, "اسم تجريبي");
        }
        Assert.Equal(ProfileWriteOutcome.Forbidden, await Write(employer, 0));
        var race = await Task.WhenAll(Write(owner, 0), Write(owner, 0));
        Assert.Single(race, x => x == ProfileWriteOutcome.Saved);
        Assert.Single(race, x => x == ProfileWriteOutcome.Conflict);
        var saved = (await profiles.ReadAsync(owner, default))!;
        Assert.Equal(1L, saved.Version);
        Assert.Equal("اسم تجريبي", saved.DisplayName);
        Assert.Equal("Synthetic", (await profiles.ReadAsync(other, default))!.DisplayName);
        Assert.Equal("مطور برمجيات", saved.Profile.Headline);
        Assert.Equal("Engineer", Assert.Single(saved.Profile.Experience).Title);
        Assert.Equal("Degree", Assert.Single(saved.Profile.Education).Qualification);
        Assert.Equal(new[] { "C#", "SQL" }, saved.Profile.Skills);
        Assert.True(saved.Profile.Preferences.Remote);
        Assert.Null(saved.Profile.Preferences.WorkMode);
        Assert.Equal(0L, (await profiles.ReadAsync(other, default))!.Version);
        Assert.Equal(ProfileWriteOutcome.Conflict, await Write(owner, 0));
        Assert.Equal(ProfileWriteOutcome.Saved, await Write(owner, 1));
        Assert.Equal(2L, (await profiles.ReadAsync(owner, default))!.Version);
        var updated = CandidateProfile.Create(null, null, null, null, null, null, new("Engineer", "عدن", "FullTime", false, "Hybrid"), today).Value;
        await using (var context = new AlRabeeDbContext(options))
            Assert.Equal(ProfileWriteOutcome.Saved, await new EfCandidateProfiles(context, clock).SaveAsync(owner, 2, updated, default));
        Assert.Equal("Hybrid", (await profiles.ReadAsync(owner, default))!.Profile.Preferences.WorkMode);
        Assert.Equal("اسم تجريبي", (await profiles.ReadAsync(owner, default))!.DisplayName);
    }
}
