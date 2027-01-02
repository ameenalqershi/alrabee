using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Serialization;
using AlRabee.Domain.Authorization;
using AlRabee.Infrastructure.Authorization;
using Microsoft.Extensions.Options;

namespace AlRabee.Api.Configuration;

/// <summary>Explicit offline command. Secrets are read from stdin, never command-line arguments.</summary>
internal static class StaffProvisionCommand
{
    private sealed record Input(string Email, string Name, string Password, string SeedHex, string EnrollmentCode, StaffPermission[] Permissions);

    // Permissions are documented by name; numeric values remain accepted for existing runbooks.
    private static readonly JsonSerializerOptions InputJson = new()
    {
        PropertyNameCaseInsensitive = true,
        Converters = { new JsonStringEnumConverter() }
    };

    public static async Task RunAsync(IServiceProvider services)
    {
        if (!services.GetRequiredService<IOptions<StaffAuthenticationOptions>>().Value.Enabled)
            throw new InvalidOperationException("Enable staff authentication and configure encrypted keys first.");
        byte[]? seed = null;
        try
        {
            var input = await JsonSerializer.DeserializeAsync<Input>(Console.OpenStandardInput(), InputJson)
                ?? throw new InvalidOperationException("Missing input.");
            seed = Convert.FromHexString(input.SeedHex);
            await using var scope = services.CreateAsyncScope();
            var id = await scope.ServiceProvider.GetRequiredService<StaffProvisioning>()
                .CreateAsync(input.Email, input.Name, input.Password, seed, input.EnrollmentCode, input.Permissions);
            Console.WriteLine($"Staff account created: {id:D}");
        }
        catch (Exception)
        {
            // Do not print user input, database exception details or enrollment secrets.
            Console.Error.WriteLine("Staff provisioning failed. Verify input, unique email, migration and encrypted key configuration.");
            Environment.ExitCode = 1;
        }
        finally { if (seed is not null) CryptographicOperations.ZeroMemory(seed); }
    }
}
