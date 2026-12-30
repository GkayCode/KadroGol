using Microsoft.EntityFrameworkCore;
using static KadroGol.Api.AuditWriter;

namespace KadroGol.Api;

public sealed class SocialService(AppDbContext db, IMatchRepository repository, ReservationService reservations, LocationCatalog locations)
{
    public async Task<ServiceResult> GetSocialFeed(int actorId, string? city, string? district, bool? allTurkey, DateOnly? from, DateOnly? to, string? position)
    {
        var viewerId = actorId;
        if (from.HasValue && to.HasValue && from.Value > to.Value) return ServiceResult.BadRequest("Başlangıç tarihi bitiş tarihinden sonra olamaz.");
        var query = db.MatchPosts.AsNoTracking().Where(post =>
            post.Match.Status == MatchStatus.Open && post.Match.CurrentPlayers < post.Match.MaxPlayers && post.Match.MatchDateTime > DateTimeOffset.UtcNow);
        if (allTurkey != true)
        {
            var requestedCity = city;
            if (string.IsNullOrWhiteSpace(requestedCity) && string.IsNullOrWhiteSpace(district))
                requestedCity = await db.PlayerProfiles.Where(x => x.UserId == viewerId).Select(x => x.City).SingleOrDefaultAsync();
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
                query = query.Where(post => post.Match.City == province.Name);
                if (canonicalDistrict is not null) query = query.Where(post => post.Match.District == canonicalDistrict);
            }
        }
        if (!string.IsNullOrWhiteSpace(position)) query = query.Where(post => post.Match.RequestedPosition.Contains(position));
        if (from.HasValue) { var start = new DateTimeOffset(from.Value.ToDateTime(TimeOnly.MinValue), TimeSpan.Zero); query = query.Where(post => post.Match.MatchDateTime >= start); }
        if (to.HasValue) { var end = new DateTimeOffset(to.Value.AddDays(1).ToDateTime(TimeOnly.MinValue), TimeSpan.Zero); query = query.Where(post => post.Match.MatchDateTime < end); }
        var feed = await query.OrderBy(post => post.Match.MatchDateTime).Select(post => new
        {
            post.Id, post.Description, ContactPreference = post.ContactPreference.ToString(), post.CreatedAt,
            MatchId = post.MatchId, post.Match.City, post.Match.District, Pitch = post.Match.Pitch == null ? null : post.Match.Pitch.Name,
            post.Match.MatchDateTime, MissingPlayers = post.Match.MaxPlayers - post.Match.CurrentPlayers,
            PerPlayerFee = post.Match.TotalPrice / post.Match.MaxPlayers, post.Match.RequestedPosition,
            Status = post.Match.Status.ToString(), OwnerId = post.Match.CreatorId,
            Owner = post.Match.Creator.FirstName + " " + post.Match.Creator.LastName,
            AvatarUrl = post.Match.Creator.PlayerProfile == null ? null : post.Match.Creator.PlayerProfile.AvatarUrl,
            GoalkeeperStar = post.Match.Creator.PlayerProfile == null ? 1 : post.Match.Creator.PlayerProfile.GoalkeeperStar,
            DefenderStar = post.Match.Creator.PlayerProfile == null ? 1 : post.Match.Creator.PlayerProfile.DefenderStar,
            MidfielderStar = post.Match.Creator.PlayerProfile == null ? 1 : post.Match.Creator.PlayerProfile.MidfielderStar,
            ForwardStar = post.Match.Creator.PlayerProfile == null ? 1 : post.Match.Creator.PlayerProfile.ForwardStar,
            SharedMatches = viewerId == 0 ? 0 : db.MatchPlayers.Count(player => player.UserId == viewerId && player.Match.Status == MatchStatus.Completed && player.Match.Players.Any(other => other.UserId == post.Match.CreatorId)),
            Likes = db.MatchInterests.Count(interest => interest.MatchId == post.MatchId && interest.Type == InterestType.Like),
            Interested = db.MatchInterests.Count(interest => interest.MatchId == post.MatchId && interest.Type == InterestType.Interested),
            LikedByMe = db.MatchInterests.Any(interest => interest.MatchId == post.MatchId && interest.UserId == viewerId && interest.Type == InterestType.Like),
            MarkedInterestedByMe = db.MatchInterests.Any(interest => interest.MatchId == post.MatchId && interest.UserId == viewerId && interest.Type == InterestType.Interested)
        }).ToListAsync();
        return ServiceResult.Ok(feed);
    }

    public async Task<ServiceResult> GetSocialNewPlayers(int actorId, string? city, string? district, bool? allTurkey)
    {
        var viewerId = actorId;
        var cutoff = DateTimeOffset.UtcNow.AddDays(-30);
        var query = db.Users.AsNoTracking().Where(user =>
            user.Id != viewerId && user.IsActive && user.Role == UserRole.Player && user.CreatedAt >= cutoff &&
            (user.PlayerProfile == null || user.PlayerProfile.ShowInCommunity));

        if (allTurkey != true)
        {
            var requestedCity = city;
            if (string.IsNullOrWhiteSpace(requestedCity) && string.IsNullOrWhiteSpace(district))
                requestedCity = await db.PlayerProfiles.Where(profile => profile.UserId == viewerId).Select(profile => profile.City).SingleOrDefaultAsync();
            if (!string.IsNullOrWhiteSpace(district) && string.IsNullOrWhiteSpace(requestedCity))
                return ServiceResult.BadRequest("İlçe filtresi için önce il seçin.");
            if (!string.IsNullOrWhiteSpace(requestedCity))
            {
                if (!locations.TryGetProvince(requestedCity, out var province)) return ServiceResult.BadRequest("Geçerli bir il seçin.");
                var canonicalDistrict = (string?)null;
                if (!string.IsNullOrWhiteSpace(district))
                {
                    if (!locations.TryResolve(province.Name, district, out _, out var selectedDistrict))
                        return ServiceResult.BadRequest("Seçilen ilçe bu ile bağlı değil.");
                    canonicalDistrict = selectedDistrict.Name;
                }
                query = query.Where(user => user.PlayerProfile != null && user.PlayerProfile.City == province.Name);
                if (canonicalDistrict is not null) query = query.Where(user => user.PlayerProfile!.District == canonicalDistrict);
            }
            else
            {
                // Konumu olmayan ziyaretçiye varsayılan olarak Türkiye geneli üye listesi gösterme.
                query = query.Where(_ => false);
            }
        }

        var players = await query.OrderByDescending(user => user.CreatedAt).Take(24).Select(user => new
        {
            user.Id, user.FirstName, user.LastName, user.CreatedAt,
            AvatarUrl = user.PlayerProfile == null ? null : user.PlayerProfile.AvatarUrl,
            Bio = user.PlayerProfile == null ? null : user.PlayerProfile.Bio,
            City = user.PlayerProfile == null ? null : user.PlayerProfile.City,
            District = user.PlayerProfile == null ? null : user.PlayerProfile.District,
            GoalkeeperStar = user.PlayerProfile == null ? 1 : user.PlayerProfile.GoalkeeperStar,
            DefenderStar = user.PlayerProfile == null ? 1 : user.PlayerProfile.DefenderStar,
            MidfielderStar = user.PlayerProfile == null ? 1 : user.PlayerProfile.MidfielderStar,
            ForwardStar = user.PlayerProfile == null ? 1 : user.PlayerProfile.ForwardStar
        }).ToListAsync();
        return ServiceResult.Ok(players);
    }

    public async Task<ServiceResult> PostSocialPosts(int actorId, SocialPostDto input)
    {
        if (string.IsNullOrWhiteSpace(input.Description) || input.Description.Length > 500 || string.IsNullOrWhiteSpace(input.City) || string.IsNullOrWhiteSpace(input.District) || string.IsNullOrWhiteSpace(input.Positions) || input.Positions.Length > 160 || input.MissingPlayers is < 1 or > 29 || input.PerPlayerFee < 0 || input.MatchDateTime <= DateTimeOffset.UtcNow || input.DurationMinutes is < 30 or > 180 || !Enum.IsDefined(input.ContactPreference))
            return ServiceResult.BadRequest("İlan bilgilerini kontrol edin. Açıklama 500, mevki listesi 160 karakteri geçemez.");
        var pitch = input.PitchId.HasValue ? await db.Pitches.SingleOrDefaultAsync(x => x.Id == input.PitchId && x.IsActive) : null;
        if (input.PitchId.HasValue && pitch is null) return ServiceResult.BadRequest("Aktif saha bulunamadı.");
        ProvinceLocation? selectedProvince = null;
        DistrictLocation? selectedDistrict = null;
        if (pitch is null)
        {
            if (!locations.TryResolve(input.City, input.District, out var resolvedProvince, out var resolvedDistrict))
                return ServiceResult.BadRequest("İl ve ilçe Türkiye konum kataloğundan seçilmelidir.");
            selectedProvince = resolvedProvince;
            selectedDistrict = resolvedDistrict;
        }
        var userId = actorId;
        await using var transaction = await db.Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable);
        if (pitch != null)
        {
            var result = await reservations.CheckAvailability(pitch.Id, input.MatchDateTime, input.DurationMinutes);
            if (result.Pitch == null) return ServiceResult.BadRequest(result.Error ?? throw new InvalidOperationException("Saha kontrolü sonuç döndürmedi."));
            pitch = result.Pitch;
        }
        var match = new Match
        {
            PitchId = pitch?.Id, City = pitch?.City ?? selectedProvince!.Name, District = pitch?.District ?? selectedDistrict!.Name,
            CreatorId = userId, MatchDateTime = input.MatchDateTime, DurationMinutes = input.DurationMinutes,
            MaxPlayers = input.MissingPlayers + 1, CurrentPlayers = 1, TotalPrice = input.PerPlayerFee * (input.MissingPlayers + 1),
            RequestedPosition = input.Positions.Trim()
        };
        match.Players.Add(new MatchPlayer { UserId = userId, Team = Team.TeamA });
        match.Post = new MatchPost { Description = input.Description.Trim(), ContactPreference = input.ContactPreference };
        db.Matches.Add(match);
        await db.SaveChangesAsync();
        await Audit(db, match.CreatorId, "MatchCreated", "Match", match.Id.ToString());
        await transaction.CommitAsync();
        return ServiceResult.Created($"/api/social/feed/{match.Post.Id}", new { match.Post.Id, MatchId = match.Id });
    }

    public async Task<ServiceResult> PutSocialPostsInterestsById(int actorId, int postId, string type)
    {
        if (!Enum.TryParse<InterestType>(type, true, out var interestType)) return ServiceResult.BadRequest("İlgi türü Like veya Interested olmalı.");
        var post = await db.MatchPosts.Include(x => x.Match).SingleOrDefaultAsync(x => x.Id == postId && x.Match.Status == MatchStatus.Open);
        if (post is null) return ServiceResult.NotFound();
        var userId = actorId;
        if (post.Match.CreatorId == userId) return ServiceResult.BadRequest("Kendi ilanınıza ilgi belirtemezsiniz.");
        var existing = await db.MatchInterests.SingleOrDefaultAsync(x => x.MatchId == post.MatchId && x.UserId == userId && x.Type == interestType);
        if (existing is null) db.MatchInterests.Add(new MatchInterest { MatchId = post.MatchId, UserId = userId, Type = interestType }); else db.MatchInterests.Remove(existing);
        await db.SaveChangesAsync();
        return ServiceResult.Ok(new { Active = existing is null });
    }

    public async Task<ServiceResult> GetSocialPlayers(int actorId, string? search)
    {
        var userId = actorId;
        var players = db.Users.AsNoTracking().Where(user => user.Role == UserRole.Player && user.IsActive && user.Id != userId);
        if (!string.IsNullOrWhiteSpace(search)) players = players.Where(user => user.FirstName.Contains(search) || user.LastName.Contains(search));
        return ServiceResult.Ok(await players.OrderBy(user => user.FirstName).Take(30).Select(user => new
        {
            user.Id, user.FirstName, user.LastName,
            AvatarUrl = user.PlayerProfile == null ? null : user.PlayerProfile.AvatarUrl,
            SharedMatches = db.MatchPlayers.Count(player => player.UserId == userId && player.Match.Status == MatchStatus.Completed && player.Match.Players.Any(other => other.UserId == user.Id))
        }).ToListAsync());
    }

    public async Task<ServiceResult> PostSocialMatchesInvitationsById(int actorId, int matchId, InvitePlayerDto input)
    {
        var inviterId = actorId;
        var match = await db.Matches.SingleOrDefaultAsync(item => item.Id == matchId && item.Status == MatchStatus.Open && item.CurrentPlayers < item.MaxPlayers);
        if (match is null) return ServiceResult.BadRequest("Maç açık değil veya kadro dolu.");
        if (input.PlayerId == inviterId || !await db.MatchPlayers.AnyAsync(item => item.MatchId == matchId && item.UserId == inviterId))
            return ServiceResult.Forbid();
        if (!await db.Users.AnyAsync(user => user.Id == input.PlayerId && user.Role == UserRole.Player && user.IsActive)) return ServiceResult.NotFound();
        if (await db.MatchPlayers.AnyAsync(item => item.MatchId == matchId && item.UserId == input.PlayerId))
            return ServiceResult.Conflict("Bu oyuncu zaten maç kadrosunda.");
        if (await db.PlayerInvitations.AnyAsync(invitation => invitation.MatchId == matchId && invitation.InviteeId == input.PlayerId))
            return ServiceResult.Conflict("Bu oyuncuya bu maç için zaten davet gönderilmiş.");
        var invitation = new PlayerInvitation { MatchId = matchId, InviterId = inviterId, InviteeId = input.PlayerId };
        db.PlayerInvitations.Add(invitation);
        await db.SaveChangesAsync();
        return ServiceResult.Created($"/api/social/invitations/{invitation.Id}", new { invitation.Id, Status = invitation.Status.ToString() });
    }

    public async Task<ServiceResult> GetSocialInvitations(int actorId)
    {
        var userId = actorId;
        return ServiceResult.Ok(await db.PlayerInvitations.Where(item => item.InviteeId == userId)
            .Select(item => new { item.Id, item.MatchId, item.InviterId, item.InviteeId, Status = item.Status.ToString(), item.CreatedAt, item.Match.City, item.Match.District, item.Match.MatchDateTime, Inviter = item.Inviter.FirstName + " " + item.Inviter.LastName })
            .OrderByDescending(item => item.CreatedAt).ToListAsync());
    }

    public async Task<ServiceResult> PostSocialInvitationsDecisionById(int actorId, int id, InvitationDecisionDto input)
    {
        var userId = actorId;
        var matchId = await db.PlayerInvitations.AsNoTracking().Where(item => item.Id == id && item.InviteeId == userId && item.Status == RequestStatus.Pending).Select(item => (int?)item.MatchId).SingleOrDefaultAsync();
        if (matchId is null) return ServiceResult.NotFound();
        await using var transaction = await db.Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable);
        var match = await repository.LockMatchForUpdate(matchId.Value);
        if (match is null) return ServiceResult.NotFound();
        var invite = await db.PlayerInvitations.SingleOrDefaultAsync(item => item.Id == id && item.MatchId == match.Id && item.InviteeId == userId && item.Status == RequestStatus.Pending);
        if (invite is null) return ServiceResult.NotFound();
        if (!input.Accept) invite.Status = RequestStatus.Rejected;
        else
        {
            if (!MatchRules.CanApprove(match.CurrentPlayers, match.MaxPlayers) || match.Status != MatchStatus.Open)
                return ServiceResult.BadRequest("Maç kadrosu dolmuş veya kapanmış.");
            if (await db.MatchPlayers.AnyAsync(item => item.MatchId == invite.MatchId && item.UserId == userId))
                return ServiceResult.Conflict("Oyuncu zaten maç kadrosunda.");
            invite.Status = RequestStatus.Approved;
            match.CurrentPlayers++;
            match.Players.Add(new MatchPlayer { MatchId = invite.MatchId, UserId = userId, Team = match.CurrentPlayers % 2 == 0 ? Team.TeamA : Team.TeamB });
            var pendingRequest = await db.MatchRequests.SingleOrDefaultAsync(item => item.MatchId == invite.MatchId && item.UserId == userId && item.Status == RequestStatus.Pending);
            if (pendingRequest is not null) pendingRequest.Status = RequestStatus.Approved;
            if (match.CurrentPlayers >= match.MaxPlayers) match.Status = MatchStatus.Full;
        }
        await db.SaveChangesAsync();
        await transaction.CommitAsync();
        return ServiceResult.Ok(new { Status = invite.Status.ToString() });
    }

    public async Task<ServiceResult> GetSocialPostsContactById(int actorId, int postId)
    {
        var userId = actorId;
        var post = await db.MatchPosts.Include(item => item.Match).ThenInclude(match => match.Creator).ThenInclude(user => user.PlayerProfile).SingleOrDefaultAsync(item => item.Id == postId);
        if (post is null) return ServiceResult.NotFound();
        var allowed = post.Match.CreatorId == userId || await db.MatchPlayers.AnyAsync(item => item.MatchId == post.MatchId && item.UserId == userId);
        if (!allowed || post.ContactPreference != ContactPreference.ShareEmailWithApprovedPlayers || post.Match.Creator.PlayerProfile?.AllowEmailSharing != true)
            return ServiceResult.Forbid();
        return ServiceResult.Ok(new { Email = post.Match.Creator.Email });
    }

    public async Task<ServiceResult> Player(int id)
    {
        var player = await db.Users.Where(u => u.Id == id && u.IsActive && u.Role == UserRole.Player &&
            u.PlayerProfile != null && u.PlayerProfile.ShowInCommunity)
            .Select(u => new { Name = u.FirstName + " " + u.LastName, u.PlayerProfile!.Bio, u.PlayerProfile.AvatarUrl,
                u.PlayerProfile.City, u.PlayerProfile.District }).SingleOrDefaultAsync();
        if (player == null) return ServiceResult.NotFound();
        var teammates = await db.MatchPlayers.Where(x => x.UserId != id && x.User.IsActive &&
            x.User.PlayerProfile != null && x.User.PlayerProfile.ShowInCommunity &&
            x.Match.Status == MatchStatus.Completed && x.Match.Players.Any(p => p.UserId == id))
            .GroupBy(x => new { x.UserId, x.User.FirstName, x.User.LastName, x.User.PlayerProfile!.AvatarUrl })
            .Select(g => new { g.Key.UserId, Name = g.Key.FirstName + " " + g.Key.LastName, g.Key.AvatarUrl, MatchesTogether = g.Count() })
            .OrderByDescending(x => x.MatchesTogether).ToListAsync();
        return ServiceResult.Ok(new { player, teammates });
    }
}
