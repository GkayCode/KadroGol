namespace KadroGol.Api;

public interface IRegistrationCodes
{
    Task<bool> SendAsync(string email, CancellationToken cancellationToken);
    bool Consume(string email, string code);
}
