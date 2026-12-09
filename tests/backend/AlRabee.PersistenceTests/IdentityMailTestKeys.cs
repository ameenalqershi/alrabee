using Microsoft.AspNetCore.DataProtection;
namespace AlRabee.PersistenceTests;

internal static class IdentityMailTestKeys
{
    internal static readonly IDataProtectionProvider Provider = new EphemeralDataProtectionProvider();
}
