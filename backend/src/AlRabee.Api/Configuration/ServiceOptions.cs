using System.ComponentModel.DataAnnotations;

namespace AlRabee.Api.Configuration;

public sealed class ServiceOptions
{
    public const string SectionName = "Service";
    [Required, MaxLength(80)]
    public string Name { get; init; } = "AlRabee API";
    [Required, MaxLength(32)]
    public string Version { get; init; } = "1.0";
}
