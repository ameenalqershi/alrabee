using System.Security.Cryptography;
using System.Text.Json;
using AlRabee.Application.Candidates;
using AlRabee.Domain.Authorization;
using AlRabee.Infrastructure.Candidates;
using AlRabee.Infrastructure.Identity;
using AlRabee.Infrastructure.Persistence;
using AlRabee.Infrastructure.Persistence.Records.Identity;
using AlRabee.Infrastructure.Persistence.Records.Candidates;
using AlRabee.Infrastructure.Privacy;
using AlRabee.Infrastructure.Moderation;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
namespace AlRabee.PersistenceTests;
internal static class PrivacyScenarios
{
    public static async Task VerifyAsync(DbContextOptions<AlRabeeDbContext> options,CvStorage storage,string directory,Guid app,Guid owner,Guid session,Guid other,Guid otherSession,Guid document,Guid quarantine,DateTimeOffset now)
    {
        await using var db=new AlRabeeDbContext(options);
        var staff=Guid.NewGuid();var staffSession=Guid.NewGuid();
        db.Users.Add(new UserRecord{Id=staff,NormalizedEmail="PRIVACY-STAFF@EXAMPLE.INVALID",DisplayName="Synthetic",EmailConfirmed=true,CreatedAt=now});
        db.StaffAccounts.Add(new StaffAccountRecord{UserId=staff,Enabled=true,PasswordHash="synthetic",ProtectedTotpSeed="synthetic"});
        db.StaffSessions.Add(new StaffSessionRecord{Id=staffSession,UserId=staff,Digest=Convert.ToHexString(RandomNumberGenerator.GetBytes(32)),CreatedAt=now.AddMinutes(-1),ExpiresAt=now.AddHours(1)});
        await db.SaveChangesAsync();
        var clock=new MutableClock(now);var protector=new EphemeralDataProtectionProvider();
        async Task<T> Run<T>(Func<EfPrivacyService,Task<T>> work)
        {await using var context=new AlRabeeDbContext(options);return await work(new EfPrivacyService(context,new EfCandidateDocuments(context,storage,new CleanScanner(),clock),protector,clock));}
        var export=await Run(s=>s.ExportAsync(owner,session,default));
        Assert.NotNull(export);
        using var json=JsonDocument.Parse(export.Content);
        Assert.Equal(owner,json.RootElement.GetProperty("account").GetProperty("Id").GetGuid());
        Assert.Contains(app.ToString(),System.Text.Encoding.UTF8.GetString(export.Content));
        Assert.DoesNotContain(other.ToString(),System.Text.Encoding.UTF8.GetString(export.Content));
        Assert.DoesNotContain("PasswordHash",System.Text.Encoding.UTF8.GetString(export.Content));
        Assert.DoesNotContain("StorageKey",System.Text.Encoding.UTF8.GetString(export.Content));
        Assert.Null(await Run(s=>s.ExportAsync(owner,otherSession,default)));
        Assert.Null(await Run(s=>s.IssueCvTicketAsync(owner,session,quarantine,default)));
        var ticket=await Run(s=>s.IssueCvTicketAsync(owner,session,document,default));Assert.NotNull(ticket);
        Assert.NotNull(await Run(s=>s.RedeemCvTicketAsync(owner,session,ticket,default)));
        Assert.Null(await Run(s=>s.RedeemCvTicketAsync(other,otherSession,ticket,default)));
        Assert.Null(await Run(s=>s.RedeemCvTicketAsync(owner,session,ticket+"tampered",default)));
        clock.Now=now.AddMinutes(3);
        Assert.Null(await Run(s=>s.RedeemCvTicketAsync(owner,session,ticket,default)));
        clock.Now=now;
        var id=Guid.NewGuid();
        var race=await Task.WhenAll(Run(s=>s.RequestAsync(owner,session,id,default)),Run(s=>s.RequestAsync(owner,session,id,default)));
        Assert.Single(race,x=>x.Outcome=="Saved");Assert.Single(race,x=>x.Outcome=="Replayed");
        Assert.Equal("Conflict",(await Run(s=>s.RequestAsync(owner,session,Guid.NewGuid(),default))).Outcome);
        Assert.Null(await Run(s=>s.ListAsync(staff,staffSession,default)));
        Assert.Equal("Forbidden",(await Run(s=>s.DecideAsync(staff,staffSession,id,0,true,"reviewed",default))).Outcome);
        db.StaffPermissions.AddRange(new[]{StaffPermission.ManagePrivacy,StaffPermission.ManageUsers,StaffPermission.ManageApplications,StaffPermission.ReadCandidateDocuments}.Select(p=>new StaffPermissionRecord{UserId=staff,Permission=(int)p}));
        await db.SaveChangesAsync();
        Assert.Equal(owner,Assert.Single((await Run(s=>s.ListAsync(staff,staffSession,default)))!).UserId);
        Assert.Equal("Conflict",(await Run(s=>s.DecideAsync(staff,staffSession,id,1,true,"stale",default))).Outcome);
        await using(var context=new AlRabeeDbContext(options))
        {
            var docs=new EfCandidateDocuments(context,storage,new CleanScanner(),clock);
            Assert.NotNull(await docs.DownloadStaffAsync(staff,staffSession,document,default));
            Assert.Null(await docs.DownloadStaffAsync(staff,staffSession,quarantine,default));
        }
        var access=await db.PublicSessions.Where(s=>s.Id==session).Select(s=>s.AccessDigest).SingleAsync();
        Assert.Equal("Saved",(await Run(s=>s.DecideAsync(staff,staffSession,id,0,true,"reviewed",default))).Outcome);
        Assert.Null(await new EfPublicSessionStore(db).AuthenticateAsync(access,now,default));
        Assert.Null(await Run(s=>s.RedeemCvTicketAsync(owner,session,ticket,default)));
        var erased=await db.PublicAccounts.AsNoTracking().SingleAsync(a=>a.UserId==owner);
        Assert.True(erased.Erased&&erased.Suspended);
        Assert.Equal("Conflict".ToUpperInvariant(),(await new EfPlatformModeration(db,clock).ChangeAccountAsync(staff,staffSession,owner,erased.ModerationRevision,false,"reinstate",default)).Outcome.ToString().ToUpperInvariant());
        Assert.True(await db.Applications.AnyAsync(a=>a.Id==app&&a.DocumentId==document));
        Assert.False(await db.Profiles.AnyAsync(p=>p.UserId==owner));
        Assert.False(await db.Notifications.AnyAsync(n=>n.UserId==owner));
        var orphan=Guid.NewGuid();await storage.WriteAsync(orphan,"%PDF-1.7 orphan"u8.ToArray(),default);
        File.SetLastWriteTimeUtc(Path.Combine(directory,CvStorage.Key(orphan)),now.AddDays(-4).UtcDateTime);
        var young=Guid.NewGuid();await storage.WriteAsync(young,"%PDF-1.7 young"u8.ToArray(),default);
        File.SetLastWriteTimeUtc(Path.Combine(directory,CvStorage.Key(young)),now.UtcDateTime);
        await new AttachmentRetention(db,storage,Options.Create(new PrivacyRetentionOptions{BatchSize=100}),clock).SweepAsync(default);
        Assert.False(File.Exists(Path.Combine(directory,CvStorage.Key(orphan))));
        Assert.True(File.Exists(Path.Combine(directory,CvStorage.Key(young))));
        Assert.False(File.Exists(Path.Combine(directory,CvStorage.Key(quarantine))));
        Assert.True(File.Exists(Path.Combine(directory,CvStorage.Key(document))));
        Assert.NotNull(await db.Set<DocumentSecurityRecord>().Where(s=>s.DocumentId==quarantine).Select(s=>s.BytesErasedAt).SingleAsync());
    }
    private sealed class MutableClock(DateTimeOffset now):TimeProvider {public DateTimeOffset Now{get;set;}=now;public override DateTimeOffset GetUtcNow()=>Now;}
    private sealed class CleanScanner:ICvScanner {public Task<CvScanOutcome> ScanAsync(ReadOnlyMemory<byte> content,CancellationToken ct)=>Task.FromResult(CvScanOutcome.Clean);}
}
