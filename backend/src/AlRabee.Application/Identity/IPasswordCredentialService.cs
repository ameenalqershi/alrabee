namespace AlRabee.Application.Identity;

public interface IPasswordCredentialService
{
    string Hash(string password);
    CredentialVerification Verify(string password, string encodedHash);
}
