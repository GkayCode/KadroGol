using Microsoft.EntityFrameworkCore;
using static KadroGol.Api.AuditWriter;

namespace KadroGol.Api;

public sealed class MatchesService(AppDbContext db, IMatchRepository repository, ReservationService reservations, LocationCatalog locations)
{
    public async Task<ServiceResult> GetMatches(int actorId, string? city, string? district, bool? allTurkey, DateOnly? date, string? position)
    {
        var q = db.Matches.AsNoTracking().Include(x => x.Pitch).Where(x => x.Status == MatchStatus.Open && x.CurrentPlayers < x.MaxPlayers && x.MatchDateTime > DateTimeOffset.UtcNow && (x.Pitch == null || x.Pitch.IsActive));
        if (allTurkey != true)
        {
            var requestedCity = city;
            if (string.IsNullOrWhiteSpace(requestedCity) && string.IsNullOrWhiteSpace(district))
                requestedCity = await db.PlayerProfiles.Where(x => x.UserId == actorId).Select(x => x.City).SingleOrDefaultAsync();
            if (!string.IsNullOrWhiteSpace(district) && string.IsNullOrWhiteSpace(requestedCity)) return ServiceResult.BadRequest("İlçe filtresi için önce il seçin.");
            if (!string.IsNullOrWhiteSpace(requestedCity))
            {
                if (!locations.TryGetProvince(requestedCity, out var province)) return ServiceResult.BadRequest("Geçerli bir il seçin.");
                var canonicalDistrict = (string?)null;
                if (!string.IsNullOrWhiteSpace(district))
                {
                    if (!locations.TryResolve(province.Name, district, out _, out var selectedDistrict)) return ServiceResult.BadRequest("Seçilen ilçe bu ile bağlı değil.");
                    canonicalDistrict = selectedDistrict.Name;
                }
                q = q.Where(x => x.City == province.Name);
                if (canonicalDistrict is not null) q = q.Where(x => x.District == canonicalDistrict);
            }
        }
        if (date.HasValue) q = q.Where(x => x.MatchDateTime.Date == date.Value.ToDateTime(TimeOnly.MinValue).Date);
        if (!string.IsNullOrWhiteSpace(position)) q = q.Where(x => x.RequestedPosition.Contains(position.Trim()));
        var matches = await q.OrderBy(x => x.MatchDateTime).Select(x => new { x.Id, x.MatchDateTime, x.DurationMinutes, x.TotalPrice, PerPlayerFee = MatchRules.PerPlayerFee(x.TotalPrice, x.MaxPlayers), x.MaxPlayers, x.CurrentPlayers, x.Status, Pitch = x.Pitch == null ? null : x.Pitch.Name, x.City, x.District, x.RequestedPosition }).ToListAsync(); return ServiceResult.Ok(matches);
    }

    public async Task<ServiceResult> GetMatchesById(int id)
    { var m = await db.Matches.Include(x => x.Pitch).Include(x => x.Creator).SingleOrDefaultAsync(x => x.Id == id); return m is null ? ServiceResult.NotFound() : ServiceResult.Ok(new { m.Id, m.MatchDateTime, m.DurationMinutes, m.TotalPrice, m.MaxPlayers, m.CurrentPlayers, PerPlayerFee = MatchRules.PerPlayerFee(m.TotalPrice, m.MaxPlayers), Status = m.Status.ToString(), Pitch = m.Pitch?.Name, m.City, m.District, Creator = $"{m.Creator.FirstName} {m.Creator.LastName}" }); }

    public async Task<ServiceResult> PostMatches(int actorId, CreateMatchDto input)
    {
        if (!MatchRules.IsValidDuration(input.DurationMinutes) || !MatchRules.IsValidCapacity(input.MaxPlayers) || input.MissingPlayers is < 1 || input.MissingPlayers >= input.MaxPlayers || input.TotalPrice < 0 || input.MatchDateTime <= DateTimeOffset.UtcNow || string.IsNullOrWhiteSpace(input.RequestedPosition) || input.RequestedPosition.Length > 160) return ServiceResult.BadRequest("Tarih, süre, mevki, kapasite veya ücret geçersiz.");
        await using var tx = await db.Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable);
        var (pitch, error) = await reservations.CheckAvailability(input.PitchId, input.MatchDateTime, input.DurationMinutes);
        if (pitch == null) return ServiceResult.BadRequest(error ?? throw new InvalidOperationException("Saha kontrolü sonuç döndürmedi."));
        var match = new Match { PitchId = pitch.Id, City = pitch.City, District = pitch.District, CreatorId = actorId, MatchDateTime = input.MatchDateTime, DurationMinutes = input.DurationMinutes, TotalPrice = input.TotalPrice, MaxPlayers = input.MaxPlayers, CurrentPlayers = input.MaxPlayers - (input.MissingPlayers ?? input.MaxPlayers - 1), RequestedPosition = input.RequestedPosition };
        match.Players.Add(new MatchPlayer { UserId = match.CreatorId, Team = Team.TeamA }); db.Matches.Add(match); await db.SaveChangesAsync(); await Audit(db, match.CreatorId, "MatchCreated", "Match", match.Id.ToString());
        await tx.CommitAsync(); return ServiceResult.Created($"/api/matches/{match.Id}", new { match.Id, Status = match.Status.ToString() });
    }

    public async Task<ServiceResult> PostMatchesRequestsById(int actorId, int id, RequestDto input)
    {
        var uid = actorId; var match = await db.Matches.SingleOrDefaultAsync(x => x.Id == id && x.MatchDateTime > DateTimeOffset.UtcNow && x.Status == MatchStatus.Open && x.CurrentPlayers < x.MaxPlayers); if (match is null) return ServiceResult.BadRequest("Maç açık değil veya kapasitesi dolu.");
        if (match.CreatorId == uid || await db.MatchPlayers.AnyAsync(x => x.MatchId == id && x.UserId == uid) || await db.MatchRequests.AnyAsync(x => x.MatchId == id && x.UserId == uid)) return ServiceResult.Conflict("Bu maça zaten katıldınız veya isteğiniz mevcut.");
        if (string.IsNullOrWhiteSpace(input.RequestedPosition) || input.RequestedPosition.Length > 160 || input.Message?.Length > 500)
            return ServiceResult.BadRequest("Mevki veya mesaj geçersiz.");
        var req = new MatchRequest { MatchId = id, UserId = uid, RequestedPosition = input.RequestedPosition, Message = input.Message }; db.MatchRequests.Add(req); await db.SaveChangesAsync(); await Audit(db, uid, "MatchRequested", "Request", req.Id.ToString());
        return ServiceResult.Created($"/api/matches/{id}/requests", new { req.Id, req.MatchId, Status = req.Status.ToString() });
    }

    public async Task<ServiceResult> GetMatchesRequestsById(int actorId, int id)
    { var owned = await db.Matches.AnyAsync(x => x.Id == id && x.CreatorId == actorId); return owned ? ServiceResult.Ok(await db.MatchRequests.Where(x => x.MatchId == id).Include(x => x.User).Select(x => new { x.Id, x.RequestedPosition, x.Message, Status = x.Status.ToString(), x.CreatedAt, User = $"{x.User.FirstName} {x.User.LastName}" }).ToListAsync()) : ServiceResult.Forbid(); }

    public async Task<ServiceResult> PostMatchesRequestsDecisionById(int actorId, int matchId, int requestId, DecisionDto input)
    {
        var ownerId = await db.Matches.AsNoTracking().Where(item => item.Id == matchId).Select(item => (int?)item.CreatorId).SingleOrDefaultAsync();
        if (ownerId is null) return ServiceResult.NotFound();
        if (ownerId != actorId) return ServiceResult.Forbid();
        await using var tx = await db.Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable);
        var match = await repository.LockMatchForUpdate(matchId); if (match is null) return ServiceResult.NotFound();
        var request = await db.MatchRequests.SingleOrDefaultAsync(x => x.Id == requestId && x.MatchId == matchId && x.Status == RequestStatus.Pending); if (request is null) return ServiceResult.NotFound();
        if (!input.Approve) request.Status = RequestStatus.Rejected;
        else { if (!MatchRules.CanApprove(match.CurrentPlayers, match.MaxPlayers) || match.Status != MatchStatus.Open) return ServiceResult.BadRequest("Maç kapasitesi dolu."); request.Status = RequestStatus.Approved; match.CurrentPlayers++; match.Players.Add(new MatchPlayer { UserId = request.UserId, Team = match.Players.Count % 2 == 0 ? Team.TeamA : Team.TeamB }); if (match.CurrentPlayers >= match.MaxPlayers) match.Status = MatchStatus.Full; }
        await db.SaveChangesAsync(); await Audit(db, match.CreatorId, input.Approve ? "RequestApproved" : "RequestRejected", "Request", request.Id.ToString());
        await tx.CommitAsync(); return ServiceResult.Ok(new { request.Status, match.CurrentPlayers, MatchStatus = match.Status.ToString() });
    }

    public async Task<ServiceResult> PostMatchesStatusById(int actorId, int id, MatchStatusDto input)
    {
        if (!Enum.TryParse<MatchStatus>(input.Status, true, out var requestedStatus) || requestedStatus is not (MatchStatus.Completed or MatchStatus.Cancelled))
            return ServiceResult.BadRequest("Maç yalnızca tamamlanabilir veya iptal edilebilir.");

        await using var transaction = await db.Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable);
        var match = await db.Matches.SingleOrDefaultAsync(x => x.Id == id);
        if (match is null) return ServiceResult.NotFound();
        if (match.CreatorId != actorId) return ServiceResult.Forbid();

        var allowed = requestedStatus == MatchStatus.Cancelled
            ? MatchRules.CanCancel(match.Status)
            : MatchRules.CanComplete(match.Status, match.MatchDateTime, match.DurationMinutes, DateTimeOffset.UtcNow);
        if (!allowed)
            return ServiceResult.BadRequest(requestedStatus == MatchStatus.Completed
                ? "Maç süresi bitmeden tamamlanamaz veya maç zaten kapatılmıştır."
                : "Tamamlanmış veya iptal edilmiş maç yeniden iptal edilemez.");

        if (requestedStatus == MatchStatus.Completed)
        {
            if (input.HomeScore is < 0 or > 99 || input.AwayScore is < 0 or > 99 || input.HomeScore.HasValue != input.AwayScore.HasValue)
                return ServiceResult.BadRequest("Skor geçersiz.");
            match.HomeScore = input.HomeScore;
            match.AwayScore = input.AwayScore;
        }
        match.Status = requestedStatus;
        var pendingRequests = await db.MatchRequests
            .Where(x => x.MatchId == id && x.Status == RequestStatus.Pending)
            .ToListAsync();
        foreach (var request in pendingRequests) request.Status = RequestStatus.Rejected;
        db.AuditLogs.Add(new AuditLog
        {
            ActorId = match.CreatorId,
            Action = requestedStatus == MatchStatus.Completed ? "MatchCompleted" : "MatchCancelled",
            EntityType = "Match",
            EntityId = id.ToString()
        });
        await db.SaveChangesAsync();
        await transaction.CommitAsync();
        return ServiceResult.Ok(new { Status = match.Status.ToString() });
    }
}
