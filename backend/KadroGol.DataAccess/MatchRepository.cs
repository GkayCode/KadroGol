using Microsoft.EntityFrameworkCore;

namespace KadroGol.Api;

public sealed class MatchRepository(AppDbContext db) : IMatchRepository
{
public Task<Pitch?> LockActivePitchForUpdate(int pitchId) => db.Database.IsSqlServer()
    ? db.Pitches.FromSqlInterpolated($"SELECT * FROM [Pitches] WITH (UPDLOCK, HOLDLOCK) WHERE [Id] = {pitchId} AND [IsActive] = 1").SingleOrDefaultAsync()
    : db.Pitches.SingleOrDefaultAsync(pitch => pitch.Id == pitchId && pitch.IsActive);
public Task<Match?> LockMatchForUpdate(int matchId) => db.Database.IsSqlServer()
    ? db.Matches.FromSqlInterpolated($"SELECT * FROM [Matches] WITH (UPDLOCK, HOLDLOCK) WHERE [Id] = {matchId}").SingleOrDefaultAsync()
    : db.Matches.SingleOrDefaultAsync(match => match.Id == matchId);
public Task<bool> Overlaps(int pitchId, DateTimeOffset starts, int duration) { var ends = starts.AddMinutes(duration); return db.Matches.AnyAsync(x => x.PitchId == pitchId && x.Status != MatchStatus.Cancelled && x.MatchDateTime < ends && x.MatchDateTime.AddMinutes(x.DurationMinutes) > starts); }
}
