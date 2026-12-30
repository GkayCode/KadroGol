using Microsoft.Extensions.Caching.Memory;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;

namespace KadroGol.Api;

public sealed class RegistrationCodes(IMemoryCache cache, TimeProvider clock, IVerificationMail mail) : IRegistrationCodes
{
    private sealed class Challenge(DateTimeOffset issued, byte[] digest)
    {
        public DateTimeOffset Issued { get; } = issued;
        public byte[] Digest { get; } = digest;
        public int Remaining { get; set; } = 5;
    }

    private readonly object gate = new();
    private static readonly TimeSpan Lifetime = TimeSpan.FromMinutes(10);
    private static byte[] Digest(string code) => SHA256.HashData(Encoding.ASCII.GetBytes(code));

    public async Task<bool> SendAsync(string email, CancellationToken cancellationToken)
    {
        var key = ("register", email);
        var code = RandomNumberGenerator.GetInt32(1_000_000).ToString("D6", CultureInfo.InvariantCulture);
        var pending = new Challenge(clock.GetUtcNow(), Digest(code));
        lock (gate)
        {
            if (cache.Get<Challenge>(key) is { } prior && pending.Issued - prior.Issued < TimeSpan.FromMinutes(1))
                return false;
            cache.Set(key, pending, Lifetime);
        }
        try
        {
            await mail.SendAsync(email, code, cancellationToken);
            return true;
        }
        catch
        {
            lock (gate)
                if (cache.Get<Challenge>(key) == pending) cache.Remove(key);
            throw;
        }
    }

    public bool Consume(string email, string code)
    {
        if (code.Length != 6 || !code.All(char.IsAsciiDigit)) return false;
        var key = ("register", email);
        lock (gate)
        {
            if (cache.Get<Challenge>(key) is not { } entry || entry.Remaining == 0
                || clock.GetUtcNow() - entry.Issued >= Lifetime) return false;
            entry.Remaining--;
            if (!CryptographicOperations.FixedTimeEquals(entry.Digest, Digest(code))) return false;
            entry.Remaining = 0;
            return true;
        }
    }
}
