namespace AlRabee.Application.Directories;

/// <summary>Public, opt-in listing of a verified organization. Contact details are never part of this projection.</summary>
public sealed record PublicOrganizationSummary(Guid Id, string Name, string? City, string? Sector, string? Website, int OpenJobs);
public sealed record PublicOrganizationPage(IReadOnlyList<PublicOrganizationSummary> Items, Guid? Next);
public sealed record PublicOrganizationJob(Guid Id, string Title, string City, string EmploymentType, string? WorkMode, DateTimeOffset PublishedAt);
public sealed record PublicOrganizationProfile(PublicOrganizationSummary Organization, string? Summary, IReadOnlyList<PublicOrganizationJob> Jobs);

public interface IPublicOrganizationDirectory
{
    Task<PublicOrganizationPage> ListAsync(string? query, string? city, Guid? after, int limit, CancellationToken ct);
    Task<PublicOrganizationProfile?> ReadAsync(Guid id, CancellationToken ct);
}

/// <summary>Administrative account directory row. Erased accounts never expose their former contact data.</summary>
public sealed record StaffAccountSummary(Guid UserId, string DisplayName, string? Email, string Kind, bool EmailConfirmed,
    bool Suspended, bool Erased, DateTimeOffset CreatedAt);
public sealed record StaffAccountPage(IReadOnlyList<StaffAccountSummary> Items, Guid? Next);
public sealed record StaffAccountOrganization(Guid Id, string Name, string Status, string Role);
public sealed record StaffAccountDetail(StaffAccountSummary Account, string? PhoneNumber, long ModerationRevision,
    IReadOnlyList<StaffAccountOrganization> Organizations, int Applications, int StaffingRequests);
public sealed record StaffMemberSummary(Guid UserId, string DisplayName, string Email, bool Enabled, IReadOnlyList<string> Permissions,
    DateTimeOffset CreatedAt, DateTimeOffset? LastSignInAt);

public interface IAdministrationDirectory
{
    /// <summary>Null when the staff session is not valid or lacks ManageUsers.</summary>
    Task<StaffAccountPage?> ListAccountsAsync(Guid actor, Guid session, string? query, string? kind, string? state, Guid? after, int limit, CancellationToken ct);
    /// <summary>Null both for denied access and for an unknown or staff identifier.</summary>
    Task<StaffAccountDetail?> ReadAccountAsync(Guid actor, Guid session, Guid user, CancellationToken ct);
    /// <summary>Null when the staff session is not valid or lacks ManageStaff.</summary>
    Task<IReadOnlyList<StaffMemberSummary>?> ListStaffAsync(Guid actor, Guid session, CancellationToken ct);
}

public static class DirectoryPolicy
{
    public const int MaximumQueryLength = 100;
    public static bool ValidQuery(string? value) => value is null || (value.Length <= MaximumQueryLength && !value.Any(char.IsControl));
    public static bool ValidKind(string? value) => value is null or "Candidate" or "Employer";
    public static bool ValidState(string? value) => value is null or "Active" or "Suspended" or "Unconfirmed";
}
