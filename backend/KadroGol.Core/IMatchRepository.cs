namespace KadroGol.Api;

public interface IMatchRepository
{
    Task<Pitch?> LockActivePitchForUpdate(int pitchId);
    Task<Match?> LockMatchForUpdate(int matchId);
    Task<bool> Overlaps(int pitchId, DateTimeOffset starts, int duration);
}
