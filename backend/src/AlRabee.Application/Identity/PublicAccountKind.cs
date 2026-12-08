namespace AlRabee.Application.Identity;

/// <summary>Public registration can never assign platform staff privileges.</summary>
public enum PublicAccountKind
{
    Candidate = 1,
    Employer = 2
}
