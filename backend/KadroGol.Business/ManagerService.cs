using Microsoft.EntityFrameworkCore;
using static KadroGol.Api.AuditWriter;

namespace KadroGol.Api;

public sealed class ManagerService(AppDbContext db)
{
    public async Task<ServiceResult> GetManagerPitches(int actorId)
    => ServiceResult.Ok(await db.Pitches.Where(x => x.ManagerId == actorId).Select(x => new { x.Id, x.Name, x.City, x.District, x.Address, x.PricePerHour, x.HasParking, x.HasShower, x.ImageUrl, x.IsRejected, x.IsActive }).ToListAsync());

    public async Task<ServiceResult> GetManagerPitchesMatchesById(int actorId, int id)
    { var owns = await db.Pitches.AnyAsync(x => x.Id == id && x.ManagerId == actorId); if (!owns) return ServiceResult.Forbid(); return ServiceResult.Ok(await db.Matches.Where(x => x.PitchId == id && x.Status != MatchStatus.Cancelled).OrderBy(x => x.MatchDateTime).Select(x => new { x.Id, x.MatchDateTime, x.DurationMinutes, Start = x.MatchDateTime, End = x.MatchDateTime.AddMinutes(x.DurationMinutes), Title = x.Creator.FirstName + " • " + x.RequestedPosition, CreatorEmail = x.Creator.Email, x.TotalPrice, x.CurrentPlayers, x.MaxPlayers, Status = x.Status.ToString(), Creator = x.Creator.FirstName + " " + x.Creator.LastName, Pitch = x.Pitch == null ? null : x.Pitch.Name }).ToListAsync()); }

    public async Task<ServiceResult> GetManagerReports(int actorId, DateOnly from, DateOnly to)
    { var uid = actorId; var begin = new DateTimeOffset(from.ToDateTime(TimeOnly.MinValue), TimeSpan.Zero); var end = new DateTimeOffset(to.AddDays(1).ToDateTime(TimeOnly.MinValue), TimeSpan.Zero); return ServiceResult.Ok(await db.Matches.Where(x => x.Pitch != null && x.Pitch.ManagerId == uid && x.MatchDateTime >= begin && x.MatchDateTime < end && x.Status != MatchStatus.Cancelled).GroupBy(x => 1).Select(g => new { MatchCount = g.Count(), ExpectedRevenue = g.Sum(x => x.TotalPrice) }).SingleOrDefaultAsync() ?? new { MatchCount = 0, ExpectedRevenue = 0m }); }
}
