using AlRabee.Application.Identity;

namespace AlRabee.UnitTests.Identity;

public sealed class RegistrationRulesTests
{
    private const string ExamplePassword = "synthetic phrase 123";

    [Theory]
    [InlineData(null)]
    [InlineData("2025550100")]
    [InlineData("+12025550100")]
    public void Contact_phone_is_optional_and_not_inferred(string? phone)
    {
        var result = RegistrationRules.Validate("a@example.invalid", "اسم تجريبي", "Candidate", ExamplePassword, phone);
        Assert.True(result.IsSuccess);
        Assert.Equal(phone, result.Value.PhoneNumber);
    }

    [Theory]
    [InlineData("")]
    [InlineData("123456")]
    [InlineData("1234567890123456")]
    [InlineData("+123 456789")]
    [InlineData("++123456789")]
    [InlineData("123456789x")]
    public void Invalid_contact_phone_is_rejected(string phone) =>
        Assert.Equal("registration.invalid_phone", RegistrationRules.Validate("a@example.invalid", "اسم", "Employer", ExamplePassword, phone).Error.Code);

    [Theory]
    [InlineData("Candidate", PublicAccountKind.Candidate)]
    [InlineData("Employer", PublicAccountKind.Employer)]
    public void Public_registration_normalizes_email_and_preserves_Arabic_name(string kind, PublicAccountKind expected)
    {
        var result = RegistrationRules.Validate(" User@Example.invalid ", "  أحمد محمد  ", kind, ExamplePassword);
        Assert.True(result.IsSuccess);
        Assert.Equal("USER@EXAMPLE.INVALID", result.Value.NormalizedEmail);
        Assert.Equal("User@Example.invalid", result.Value.Email);
        Assert.Equal("أحمد محمد", result.Value.DisplayName);
        Assert.Equal(expected, result.Value.Kind);
        Assert.DoesNotContain(ExamplePassword, result.Value.ToString());
    }

    [Theory]
    [InlineData("Admin")]
    [InlineData("PlatformAdmin")]
    [InlineData("Moderator")]
    [InlineData("Recruiter")]
    [InlineData("Owner")]
    [InlineData("1")]
    [InlineData("candidate")]
    [InlineData(null)]
    public void Public_registration_never_grants_privileged_or_unknown_roles(string? kind) =>
        Assert.Equal("registration.invalid_account_kind", RegistrationRules.Validate("a@example.invalid", "Ahmed", kind, ExamplePassword).Error.Code);

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("not-email")]
    [InlineData("Name <a@example.invalid>")]
    [InlineData("a@example.invalid\r\n")]
    [InlineData("a b@example.invalid")]
    [InlineData("أحمد@example.invalid")]
    public void Invalid_email_rejected(string? email) =>
        Assert.Equal("registration.invalid_email", RegistrationRules.Validate(email, "Ahmed", "Candidate", ExamplePassword).Error.Code);

    [Theory]
    [InlineData(null)]
    [InlineData(" ")]
    [InlineData("Ahmed\nName")]
    public void Invalid_name_rejected(string? name) =>
        Assert.Equal("registration.invalid_name", RegistrationRules.Validate("a@example.invalid", name, "Candidate", ExamplePassword).Error.Code);

    [Fact]
    public void Field_length_boundaries()
    {
        Assert.True(RegistrationRules.Validate("a@example.invalid", new string('a', 160), "Candidate", new string('p', 12)).IsSuccess);
        Assert.True(RegistrationRules.Validate("a@example.invalid", "Ahmed", "Candidate", new string('p', 128)).IsSuccess);
        Assert.Equal("registration.invalid_name", RegistrationRules.Validate("a@example.invalid", new string('a', 161), "Candidate", ExamplePassword).Error.Code);
        Assert.Equal("registration.invalid_email", RegistrationRules.Validate(new string('a', 65) + "@example.invalid", "Ahmed", "Candidate", ExamplePassword).Error.Code);
        Assert.Equal("registration.invalid_email", RegistrationRules.Validate(new string('a', 255), "Ahmed", "Candidate", ExamplePassword).Error.Code);
        Assert.Equal("registration.invalid_password", RegistrationRules.Validate("a@example.invalid", "Ahmed", "Candidate", new string('p', 129)).Error.Code);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("short")]
    [InlineData("            ")]
    [InlineData("long enough\nphrase")]
    public void Invalid_password_rejected(string? password) =>
        Assert.Equal("registration.invalid_password", RegistrationRules.Validate("a@example.invalid", "Ahmed", "Employer", password).Error.Code);
}
