using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Options;

namespace AlRabee.IntegrationTests;

public sealed class ConfigurationTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    [Theory]
    [InlineData("Service:Name", "")]
    [InlineData("Service:Version", " ")]
    public void Invalid_required_configuration_fails_at_startup(string key, string value)
    {
        using var host = factory.WithWebHostBuilder(builder => builder.ConfigureAppConfiguration((_, config) =>
            config.AddInMemoryCollection(new Dictionary<string, string?> { [key] = value })));
        var error = Record.Exception(() => { using var client = host.CreateClient(); });
        Assert.NotNull(error);
        Assert.Contains("OptionsValidationException", error.ToString());
    }
}
