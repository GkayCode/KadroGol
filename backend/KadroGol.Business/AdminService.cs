using Microsoft.EntityFrameworkCore;
using static KadroGol.Api.AuditWriter;

namespace KadroGol.Api;

public sealed class AdminService(AppDbContext db)
{
    public async Task<ServiceResult> GetAdminStats()
    {
        var now = DateTimeOffset.UtcNow.ToOffset(TimeSpan.FromHours(3));
        var monday = new DateTimeOffset(now.Date, now.Offset).AddDays(-(((int)now.DayOfWeek + 6) % 7));
        return ServiceResult.Ok(new { Players = await db.Users.CountAsync(x => x.Role == UserRole.Player),
            WeeklyMatches = await db.Matches.CountAsync(x => x.Status == MatchStatus.Completed && x.MatchDateTime >= monday && x.MatchDateTime <= now), Users = await db.Users.CountAsync(), ActiveUsers = await db.Users.CountAsync(x => x.IsActive), Pitches = await db.Pitches.CountAsync(), PendingPitches = await db.Pitches.CountAsync(x => !x.IsActive && !x.IsRejected), Matches = await db.Matches.CountAsync() }); }

    public async Task<ServiceResult> GetAdminUsers(string? search)
    { var q = db.Users.AsNoTracking(); if (!string.IsNullOrWhiteSpace(search)) q = q.Where(x => x.Email.Contains(search) || (x.FirstName + " " + x.LastName).Contains(search)); return ServiceResult.Ok(await q.OrderBy(x => x.Id).Select(x => new { x.Id, x.FirstName, x.LastName, x.Email, Role = x.Role.ToString(), x.IsActive, x.CreatedAt }).ToListAsync()); }

    public async Task<ServiceResult> PutAdminUsersActiveById(int actorId, int id, ActiveDto input)
    { var user = await db.Users.SingleOrDefaultAsync(x => x.Id == id); if (user is null) return ServiceResult.NotFound(); if (id == actorId && !input.IsActive) return ServiceResult.BadRequest("Kendi hesabınızı devre dışı bırakamazsınız."); user.IsActive = input.IsActive; await db.SaveChangesAsync(); await Audit(db, actorId, input.IsActive ? "UserActivated" : "UserDeactivated", "User", id.ToString()); return ServiceResult.NoContent(); }

    public async Task<ServiceResult> PostAdminPitchesApproveById(int actorId, int id)
    { var pitch = await db.Pitches.SingleOrDefaultAsync(x => x.Id == id); if (pitch is null) return ServiceResult.NotFound(); pitch.IsRejected = false; pitch.IsActive = true; await db.SaveChangesAsync(); await Audit(db, actorId, "PitchApproved", "Pitch", id.ToString()); return ServiceResult.NoContent(); }

    public async Task<ServiceResult> GetAdminPitchesPending()
    => ServiceResult.Ok(await db.Pitches.Where(x => !x.IsActive && !x.IsRejected).Include(x => x.Manager).Select(x => new { x.Id, x.Name, x.City, x.District, Manager = x.Manager.FirstName + " " + x.Manager.LastName, x.PricePerHour }).ToListAsync());

    public async Task<ServiceResult> GetAdminAudit(int? take)
    => ServiceResult.Ok(await db.AuditLogs.OrderByDescending(x => x.CreatedAt).Take(Math.Clamp(take ?? 100, 1, 500)).ToListAsync());

    public async Task<ServiceResult> ChangeRole(int actorId, int id, RoleChange input)
    {
        var actor = actorId;
        if (id == actor || !Enum.IsDefined(input.Role))
            return ServiceResult.BadRequest("Bu rol değişikliği yapılamaz.");
        var user = await db.Users.Include(x => x.PlayerProfile).SingleOrDefaultAsync(x => x.Id == id);
        if (user == null) return ServiceResult.NotFound();
        user.Role = input.Role;
        if (user.Role == UserRole.Player) user.PlayerProfile ??= new PlayerProfile();
        await Audit(db, actor, "RoleChanged:" + input.Role, "User", id.ToString());
        return ServiceResult.NoContent();
    }

    public async Task<ServiceResult> Reject(int actorId, int id)
    {
        var pitch = await db.Pitches.SingleOrDefaultAsync(x => x.Id == id && !x.IsActive && !x.IsRejected);
        if (pitch == null) return ServiceResult.NotFound();
        pitch.IsRejected = true;
        await Audit(db, actorId, "PitchRejected", "Pitch", id.ToString());
        return ServiceResult.NoContent();
    }
}
