using Microsoft.EntityFrameworkCore;
using static KadroGol.Api.AuditWriter;

namespace KadroGol.Api;

public sealed class MeService(AppDbContext db, LocationCatalog locations)
{
    public async Task<ServiceResult> GetMe(int actorId)
    {
        var id = actorId;
        var user = await db.Users.AsNoTracking()
            .Where(x => x.Id == id)
            .Select(x => new
            {
                x.Id, x.FirstName, x.LastName, x.Email,
                Role = x.Role.ToString(),
                Profile = x.PlayerProfile == null ? null : new
                {
                    x.PlayerProfile.AvatarUrl, x.PlayerProfile.Bio,
                    x.PlayerProfile.GoalkeeperStar, x.PlayerProfile.DefenderStar,
                    x.PlayerProfile.MidfielderStar, x.PlayerProfile.ForwardStar,
                    x.PlayerProfile.City, x.PlayerProfile.District, x.PlayerProfile.ShowInCommunity
                }
            }).SingleOrDefaultAsync();
        return user is null ? ServiceResult.NotFound() : ServiceResult.Ok(user);
    }

    public async Task<ServiceResult> PutMeProfile(int actorId, ProfileDto input)
    {
        if (input.GoalkeeperStar is < 1 or > 5 || input.DefenderStar is < 1 or > 5 || input.MidfielderStar is < 1 or > 5 || input.ForwardStar is < 1 or > 5) return ServiceResult.BadRequest("Mevki yıldızları 1 ile 5 arasında olmalıdır.");
        var profile = await db.PlayerProfiles.SingleOrDefaultAsync(x => x.UserId == actorId); if (profile is null) return ServiceResult.NotFound();
        if (input.City is not null || input.District is not null)
        {
            if (string.IsNullOrWhiteSpace(input.City) && string.IsNullOrWhiteSpace(input.District))
            {
                profile.City = null;
                profile.District = null;
            }
            else if (locations.TryResolve(input.City, input.District, out var province, out var district))
            {
                profile.City = province.Name;
                profile.District = district.Name;
            }
            else return ServiceResult.BadRequest("İl ve ilçe Türkiye konum kataloğundan seçilmelidir.");
        }
        profile.Bio = input.Bio; profile.AvatarUrl = input.AvatarUrl; profile.AllowEmailSharing = input.AllowEmailSharing; profile.ShowInCommunity = input.ShowInCommunity ?? profile.ShowInCommunity; profile.GoalkeeperStar = input.GoalkeeperStar; profile.DefenderStar = input.DefenderStar; profile.MidfielderStar = input.MidfielderStar; profile.ForwardStar = input.ForwardStar; await db.SaveChangesAsync(); return ServiceResult.Ok(new { profile.AvatarUrl, profile.Bio, profile.AllowEmailSharing, profile.ShowInCommunity, profile.GoalkeeperStar, profile.DefenderStar, profile.MidfielderStar, profile.ForwardStar, profile.City, profile.District });
    }

    public async Task<ServiceResult> GetMeRequests(int actorId)
    => ServiceResult.Ok(await db.MatchRequests.Where(x => x.UserId == actorId).Include(x => x.Match).ThenInclude(x => x.Pitch).Select(x => new { x.Id, x.RequestedPosition, Status = x.Status.ToString(), x.CreatedAt, MatchId = x.MatchId, x.Match.MatchDateTime, Pitch = x.Match.Pitch == null ? null : x.Match.Pitch.Name }).ToListAsync());

    public async Task<ServiceResult> GetMeMatches(int actorId)
    => ServiceResult.Ok(await db.Matches.Where(x => x.CreatorId == actorId).Include(x => x.Pitch).Select(x => new { x.Id, x.MatchDateTime, x.DurationMinutes, x.MaxPlayers, x.CurrentPlayers, Status = x.Status.ToString(), Pitch = x.Pitch == null ? null : x.Pitch.Name }).OrderByDescending(x => x.MatchDateTime).ToListAsync());

    public async Task<ServiceResult> GetMeUpcoming(int actorId)
    {
        var userId = actorId;
        var now = DateTimeOffset.UtcNow;
        return ServiceResult.Ok(await db.MatchPlayers.AsNoTracking()
            .Where(x => x.UserId == userId && x.Match.MatchDateTime > now &&
                (x.Match.Status == MatchStatus.Open || x.Match.Status == MatchStatus.Full))
            .OrderBy(x => x.Match.MatchDateTime)
            .Select(x => new { x.MatchId, x.Match.MatchDateTime, Pitch = x.Match.Pitch == null ? null : x.Match.Pitch.Name })
            .ToListAsync());
    }

    public async Task<ServiceResult> GetMeHistory(int actorId)
    {
        var uid = actorId; var completed = await db.MatchPlayers.Where(x => x.UserId == uid && x.Match.Status == MatchStatus.Completed).Select(x => new { x.MatchId, x.Match.HomeScore, x.Match.AwayScore, x.Match.Status, x.Match.MatchDateTime, Pitch = x.Match.Pitch == null ? null : x.Match.Pitch.Name }).OrderByDescending(x => x.MatchDateTime).ToListAsync();
        var teammates = await db.MatchPlayers.Where(x => x.UserId != uid && x.Match.Status == MatchStatus.Completed && x.Match.Players.Any(p => p.UserId == uid)).GroupBy(x => new { x.UserId, x.User.FirstName, x.User.LastName, AvatarUrl = x.User.PlayerProfile == null ? null : x.User.PlayerProfile.AvatarUrl }).Select(g => new { g.Key.UserId, g.Key.AvatarUrl, Name = g.Key.FirstName + " " + g.Key.LastName, MatchesTogether = g.Count() }).OrderByDescending(x => x.MatchesTogether).ToListAsync(); return ServiceResult.Ok(new { Matches = completed, Teammates = teammates });
    }
}
