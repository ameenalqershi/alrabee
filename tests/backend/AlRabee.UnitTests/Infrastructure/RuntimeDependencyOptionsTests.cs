using AlRabee.Infrastructure.Readiness;

namespace AlRabee.UnitTests.Infrastructure;

public sealed class RuntimeDependencyOptionsTests
{
    [Fact]
    public void Disabled_dependencies_need_no_secrets() => Assert.True(new RuntimeDependencyOptions().IsValid());

    [Fact]
    public void Complete_enabled_configuration_is_valid() => Assert.True(Create().IsValid());

    [Theory]
    [InlineData("")]
    [InlineData(" ")]
    public void Missing_password_is_rejected(string password) => Assert.False(Create(password: password).IsValid());

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData(65536)]
    public void Invalid_ports_are_rejected(int port) => Assert.False(Create(port: port).IsValid());

    [Fact]
    public void Relative_storage_root_is_rejected() => Assert.False(Create(root: "relative/storage").IsValid());

    [Fact]
    public void Missing_host_is_rejected() => Assert.False(Create(host: "").IsValid());

    private static RuntimeDependencyOptions Create(string password = "synthetic", int port = 5432, string? root = null, string host = "localhost") =>
        new()
        {
            Enabled = true,
            PostgresHost = host,
            PostgresPort = port,
            PostgresDatabase = "test",
            PostgresUsername = "test",
            PostgresPassword = password,
            StorageRoot = root ?? Path.GetTempPath()
        };
}
