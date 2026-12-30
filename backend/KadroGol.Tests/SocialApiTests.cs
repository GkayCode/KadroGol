using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace KadroGol.Tests;

public sealed class SocialApiTests
{
    [Fact]
    public async Task FeedRequiresPlayerAndDefaultsToTheirProvince()
    {
        await using var factory = new ApiTestFactory();
        await factory.EnsureDatabaseCreatedAsync();
        using var owner = await Register(factory, "Adana", "Seyhan");
        using var other = await Register(factory, "İstanbul", "Kadıköy");
        using var manager = await Register(factory, "", "", "Manager");
        using var anonymous = factory.CreateClient();

        var firstPost = await CreatePost(owner, "Adana", "Seyhan");
        var secondPost = await CreatePost(other, "İstanbul", "Kadıköy");

        Assert.Equal(HttpStatusCode.Unauthorized, (await anonymous.GetAsync("/api/social/feed")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await manager.GetAsync("/api/social/feed")).StatusCode);

        using var homeResponse = await owner.GetAsync("/api/social/feed");
        homeResponse.EnsureSuccessStatusCode();
        using var home = JsonDocument.Parse(await homeResponse.Content.ReadAsStringAsync());
        Assert.Single(home.RootElement.EnumerateArray());
        Assert.Equal(firstPost.MatchId, home.RootElement[0].GetProperty("matchId").GetInt32());

        using var turkeyResponse = await owner.GetAsync("/api/social/feed?allTurkey=true");
        using var turkey = JsonDocument.Parse(await turkeyResponse.Content.ReadAsStringAsync());
        Assert.Equal(2, turkey.RootElement.GetArrayLength());
        Assert.Contains(turkey.RootElement.EnumerateArray(), item => item.GetProperty("matchId").GetInt32() == secondPost.MatchId);

        Assert.Equal(HttpStatusCode.BadRequest, (await owner.GetAsync("/api/social/feed?city=Kocaeli&district=Kad%C4%B1k%C3%B6y")).StatusCode);
    }

    [Fact]
    public async Task NewPlayersAreRecentVisibleActivePlayersFilteredByHomeProvince()
    {
        await using var factory = new ApiTestFactory();
        await factory.EnsureDatabaseCreatedAsync();
        using var viewer = await Register(factory, "Adana", "Seyhan");
        using var sameProvince = await Register(factory, "Adana", "Çukurova");
        var sameProvinceId = UserId(sameProvince);
        int otherProvinceId;
        int noLocationId;
        int hiddenId;
        int oldId;
        int inactiveId;
        await using (var scope = factory.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<KadroGol.Api.AppDbContext>();
            KadroGol.Api.User AddTestPlayer(string firstName, string? city, string? district, bool active = true, bool visible = true, DateTimeOffset? createdAt = null)
            {
                var user = new KadroGol.Api.User
                {
                    FirstName = firstName, LastName = "Test", Email = $"{Guid.NewGuid():N}@example.test",
                    PasswordHash = "test-only", Role = KadroGol.Api.UserRole.Player, IsActive = active,
                    CreatedAt = createdAt ?? DateTimeOffset.UtcNow,
                    PlayerProfile = new KadroGol.Api.PlayerProfile { City = city, District = district, ShowInCommunity = visible }
                };
                db.Users.Add(user);
                return user;
            }
            otherProvinceId = AddTestPlayer("Uzak", "İstanbul", "Kadıköy").Id;
            noLocationId = AddTestPlayer("Konumsuz", null, null).Id;
            hiddenId = AddTestPlayer("Gizli", "Adana", "Yüreğir", visible: false).Id;
            oldId = AddTestPlayer("Eski", "Adana", "Ceyhan", createdAt: DateTimeOffset.UtcNow.AddDays(-31)).Id;
            inactiveId = AddTestPlayer("Pasif", "Adana", "Sarıçam", active: false).Id;
            await db.SaveChangesAsync();
        }

        using var homeResponse = await viewer.GetAsync("/api/social/new-players");
        homeResponse.EnsureSuccessStatusCode();
        using var home = JsonDocument.Parse(await homeResponse.Content.ReadAsStringAsync());
        Assert.Equal(new[] { sameProvinceId }, home.RootElement.EnumerateArray().Select(item => item.GetProperty("id").GetInt32()));
        Assert.False(home.RootElement[0].TryGetProperty("email", out _));
        Assert.Equal("Adana", home.RootElement[0].GetProperty("city").GetString());
        Assert.Equal("Çukurova", home.RootElement[0].GetProperty("district").GetString());

        using (var hideProfile = await sameProvince.PutAsJsonAsync("/api/me/profile", new
        {
            avatarUrl = (string?)null, bio = "", goalkeeperStar = 1, defenderStar = 1, midfielderStar = 1,
            forwardStar = 1, allowEmailSharing = false, showInCommunity = false, city = "Adana", district = "Çukurova"
        })) hideProfile.EnsureSuccessStatusCode();

        using var turkeyResponse = await viewer.GetAsync("/api/social/new-players?allTurkey=true");
        turkeyResponse.EnsureSuccessStatusCode();
        using var turkey = JsonDocument.Parse(await turkeyResponse.Content.ReadAsStringAsync());
        var turkeyIds = turkey.RootElement.EnumerateArray().Select(item => item.GetProperty("id").GetInt32()).ToArray();
        Assert.Contains(otherProvinceId, turkeyIds);
        Assert.Contains(noLocationId, turkeyIds);
        Assert.DoesNotContain(sameProvinceId, turkeyIds);
        var noLocationEntry = turkey.RootElement.EnumerateArray().Single(item => item.GetProperty("id").GetInt32() == noLocationId);
        Assert.Equal(JsonValueKind.Null, noLocationEntry.GetProperty("city").ValueKind);
        Assert.Equal(JsonValueKind.Null, noLocationEntry.GetProperty("district").ValueKind);
        Assert.DoesNotContain(hiddenId, turkeyIds);
        Assert.DoesNotContain(oldId, turkeyIds);
        Assert.DoesNotContain(inactiveId, turkeyIds);

        using var noHome = await Register(factory, "", "");
        using var noHomeResponse = await noHome.GetAsync("/api/social/new-players");
        noHomeResponse.EnsureSuccessStatusCode();
        var noHomePlayers = await noHomeResponse.Content.ReadFromJsonAsync<JsonElement[]>();
        Assert.NotNull(noHomePlayers);
        Assert.Empty(noHomePlayers);
    }

    [Fact]
    public async Task JoinRequestRejectsDuplicateAndRoleMismatch()
    {
        await using var factory = new ApiTestFactory();
        await factory.EnsureDatabaseCreatedAsync();
        using var owner = await Register(factory, "Kocaeli", "İzmit");
        using var player = await Register(factory, "Kocaeli", "Gebze");
        using var manager = await Register(factory, "", "", "Manager");
        var post = await CreatePost(owner, "Kocaeli", "İzmit");
        var request = new { requestedPosition = "Defans", message = "Hazırım" };

        Assert.Equal(HttpStatusCode.Forbidden, (await manager.PostAsJsonAsync($"/api/matches/{post.MatchId}/requests", request)).StatusCode);
        Assert.Equal(HttpStatusCode.Created, (await player.PostAsJsonAsync($"/api/matches/{post.MatchId}/requests", request)).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await player.PostAsJsonAsync($"/api/matches/{post.MatchId}/requests", request)).StatusCode);
    }

    [Fact]
    public async Task InvitationRecipientCanAcceptOrRejectAndCapacityIsUpdated()
    {
        await using var factory = new ApiTestFactory();
        await factory.EnsureDatabaseCreatedAsync();
        using var owner = await Register(factory, "Kocaeli", "İzmit");
        using var accepter = await Register(factory, "Kocaeli", "Gebze");
        using var rejecter = await Register(factory, "Kocaeli", "Kartepe");
        using var stranger = await Register(factory, "Kocaeli", "Başiskele");
        var fullAfterAccept = await CreatePost(owner, "Kocaeli", "İzmit", missingPlayers: 1);
        var rejectPost = await CreatePost(owner, "Kocaeli", "İzmit", missingPlayers: 2);

        var accepterId = UserId(accepter);
        var rejecterId = UserId(rejecter);
        var acceptedInvitation = await Invite(owner, fullAfterAccept.MatchId, accepterId);
        Assert.Equal(HttpStatusCode.Conflict, (await owner.PostAsJsonAsync($"/api/social/matches/{fullAfterAccept.MatchId}/invitations", new { playerId = accepterId })).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await stranger.PostAsJsonAsync($"/api/social/invitations/{acceptedInvitation.Id}/decision", new { accept = true })).StatusCode);
        using (var acceptResponse = await accepter.PostAsJsonAsync($"/api/social/invitations/{acceptedInvitation.Id}/decision", new { accept = true }))
        {
            acceptResponse.EnsureSuccessStatusCode();
            using var result = JsonDocument.Parse(await acceptResponse.Content.ReadAsStringAsync());
            Assert.Equal("Approved", result.RootElement.GetProperty("status").GetString());
        }

        var rejectedInvitation = await Invite(owner, rejectPost.MatchId, rejecterId);
        using (var rejectResponse = await rejecter.PostAsJsonAsync($"/api/social/invitations/{rejectedInvitation.Id}/decision", new { accept = false }))
        {
            rejectResponse.EnsureSuccessStatusCode();
            using var result = JsonDocument.Parse(await rejectResponse.Content.ReadAsStringAsync());
            Assert.Equal("Rejected", result.RootElement.GetProperty("status").GetString());
        }

        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<KadroGol.Api.AppDbContext>();
        var acceptedMatch = await db.Matches.FindAsync(fullAfterAccept.MatchId);
        Assert.NotNull(acceptedMatch);
        Assert.Equal(2, acceptedMatch.CurrentPlayers);
        Assert.Equal(KadroGol.Api.MatchStatus.Full, acceptedMatch.Status);
        Assert.Contains(db.MatchPlayers, item => item.MatchId == fullAfterAccept.MatchId && item.UserId == accepterId);
    }

    [Fact]
    public async Task ApiRejectsLocationValuesOutsideTheCatalog()
    {
        await using var factory = new ApiTestFactory();
        await factory.EnsureDatabaseCreatedAsync();
        using var player = await Register(factory, "", "");
        var provinces = await player.GetFromJsonAsync<JsonElement[]> ("/api/locations/provinces");
        Assert.NotNull(provinces);
        Assert.Equal(81, provinces.Length);
        Assert.Contains(provinces, item => item.GetProperty("name").GetString() == "Kocaeli");

        using var invalidPost = await player.PostAsJsonAsync("/api/social/posts", new
        {
            description = "Geçersiz konum kontrolü", city = "Kocaeli", district = "Kadıköy", pitchId = (int?)null,
            matchDateTime = DateTimeOffset.UtcNow.AddDays(1), missingPlayers = 1, positions = "Defans",
            perPlayerFee = 10m, contactPreference = "InAppOnly", durationMinutes = 60
        });
        Assert.Equal(HttpStatusCode.BadRequest, invalidPost.StatusCode);
    }

    private static async Task<HttpClient> Register(ApiTestFactory factory, string city, string district, string role = "Player")
    {
        var client = factory.CreateClient();
        var suffix = Guid.NewGuid().ToString("N");
        var verificationCode = await TestMailbox.RequestAsync(client, factory.Services, $"{suffix}@example.test");
        using var registration = await client.PostAsJsonAsync("/api/auth/register", new
        {
            verificationCode, firstName = "Test", lastName = "Oyuncu", email = $"{suffix}@example.test",
            password = "test-only-password-2026", role, city, district
        });
        registration.EnsureSuccessStatusCode();
        using var body = JsonDocument.Parse(await registration.Content.ReadAsStringAsync());
        var id = body.RootElement.GetProperty("id").GetInt32();
        var email = body.RootElement.GetProperty("email").GetString();
        using var login = await client.PostAsJsonAsync("/api/auth/login", new { email, password = "test-only-password-2026" });
        login.EnsureSuccessStatusCode();
        using var auth = JsonDocument.Parse(await login.Content.ReadAsStringAsync());
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", auth.RootElement.GetProperty("accessToken").GetString());
        client.DefaultRequestHeaders.Add("X-Test-UserId", id.ToString());
        return client;
    }

    private static async Task<(int Id, int MatchId)> CreatePost(HttpClient owner, string city, string district, int missingPlayers = 3)
    {
        using var response = await owner.PostAsJsonAsync("/api/social/posts", new
        {
            description = "Akşam maçı için oyuncu arıyoruz", city, district, pitchId = (int?)null,
            matchDateTime = DateTimeOffset.UtcNow.AddDays(1), missingPlayers, positions = "Defans, Orta saha",
            perPlayerFee = 40m, contactPreference = "InAppOnly", durationMinutes = 60
        });
        response.EnsureSuccessStatusCode();
        using var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        return (body.RootElement.GetProperty("id").GetInt32(), body.RootElement.GetProperty("matchId").GetInt32());
    }

    private static async Task<(int Id, int MatchId)> Invite(HttpClient owner, int matchId, int inviteeId)
    {
        using var response = await owner.PostAsJsonAsync($"/api/social/matches/{matchId}/invitations", new { playerId = inviteeId });
        response.EnsureSuccessStatusCode();
        using var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        return (body.RootElement.GetProperty("id").GetInt32(), matchId);
    }

    [Fact]
    public async Task SearchIncludesPitchlessPostsWithPartialPositionAndComputedFee()
    {
        await using var factory = new ApiTestFactory();
        await factory.EnsureDatabaseCreatedAsync();
        using var owner = await Register(factory, "Adana", "Seyhan");
        var post = await CreatePost(owner, "Adana", "Seyhan");
        var matches = await owner.GetFromJsonAsync<JsonElement[]>("/api/matches?position=Defans");
        var result = Assert.Single(matches!);
        Assert.Equal(post.MatchId, result.GetProperty("id").GetInt32());
        Assert.Equal(40m, result.GetProperty("perPlayerFee").GetDecimal());
        Assert.Equal(JsonValueKind.Null, result.GetProperty("pitch").ValueKind);
        Assert.Empty((await owner.GetFromJsonAsync<JsonElement[]>("/api/matches?position=Kaleci"))!);
    }

    [Fact]
    public async Task InvalidInputAndMissingAuthenticationUseSameErrorContract()
    {
        await using var factory = new ApiTestFactory();
        using var client = factory.CreateClient();
        using var invalid = await client.PostAsJsonAsync("/api/auth/register", new { });
        using var missing = await client.GetAsync("/api/me");
        Assert.Equal(HttpStatusCode.BadRequest, invalid.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, missing.StatusCode);
        foreach (var response in new[] { invalid, missing })
        {
            var body = await response.Content.ReadFromJsonAsync<JsonElement>();
            Assert.False(body.GetProperty("success").GetBoolean());
            Assert.False(string.IsNullOrWhiteSpace(body.GetProperty("message").GetString()));
        }
    }

    [Fact]
    public async Task PitchResponseDoesNotExposeManagerAndUploadRequiresOwnership()
    {
        await using var factory = new ApiTestFactory();
        await factory.EnsureDatabaseCreatedAsync();
        using var manager = await Register(factory, "", "", "Manager");
        using var other = await Register(factory, "", "", "Manager");
        using var response = await manager.PostAsJsonAsync("/api/pitches", new {
            name = "Test", city = "Adana", district = "Seyhan", address = "Saha", pricePerHour = 300
        });
        response.EnsureSuccessStatusCode();
        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.False(body.TryGetProperty("manager", out _));
        Assert.False(body.TryGetProperty("managerId", out _));
        var path = "/api/pitches/" + body.GetProperty("id").GetInt32() + "/image";
        using var file = new MultipartFormDataContent();
        file.Add(new ByteArrayContent(new byte[24]), "image", "fake.png");
        Assert.Equal(HttpStatusCode.NotFound, (await other.PostAsync(path, file)).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await manager.PostAsync(path, file)).StatusCode);
    }

    [Fact]
    public async Task OnlyFinishedGamesExposeScoresAndOnlyCreatorCanRecordThem()
    {
        await using var factory = new ApiTestFactory();
        await factory.EnsureDatabaseCreatedAsync();
        using var owner = await Register(factory, "Adana", "Seyhan");
        using var other = await Register(factory, "Adana", "Seyhan");
        var post = await CreatePost(owner, "Adana", "Seyhan");
        var upcoming = Assert.Single((await owner.GetFromJsonAsync<JsonElement[]>("/api/me/upcoming"))!);
        Assert.False(upcoming.TryGetProperty("homeScore", out _));
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<KadroGol.Api.AppDbContext>();
        var game = await db.Matches.FindAsync(post.MatchId);
        game!.MatchDateTime = DateTimeOffset.UtcNow.AddDays(-1);
        await db.SaveChangesAsync();
        var url = $"/api/matches/{post.MatchId}/status";
        var score = new { status = "Completed", homeScore = 3, awayScore = 0 };
        Assert.Equal(HttpStatusCode.Forbidden, (await other.PostAsJsonAsync(url, score)).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await owner.PostAsJsonAsync(url, new { status = "Completed", homeScore = -1 })).StatusCode);
        (await owner.PostAsJsonAsync(url, score)).EnsureSuccessStatusCode();
        var history = await owner.GetFromJsonAsync<JsonElement>("/api/me/history");
        var result = Assert.Single(history.GetProperty("matches").EnumerateArray());
        Assert.Equal(3, result.GetProperty("homeScore").GetInt32());
        Assert.Equal(0, result.GetProperty("awayScore").GetInt32());
    }

    [Fact]
    public async Task AdminPasswordChangeRevokesSessionsAndRejectsOldPassword()
    {
        await using var factory = new ApiTestFactory();
        await factory.EnsureDatabaseCreatedAsync();
        using var client = await Register(factory, "Adana", "Seyhan");
        const string endpoint = "/api/admin/me/password";
        var input = new { currentPassword = "test-only-password-2026", newPassword = "replacement-only-2026!" };
        Assert.Equal(HttpStatusCode.Forbidden, (await client.PutAsJsonAsync(endpoint, input)).StatusCode);
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<KadroGol.Api.AppDbContext>();
        var admin = await db.Users.FindAsync(UserId(client));
        admin!.Role = KadroGol.Api.UserRole.Admin;
        await db.SaveChangesAsync();
        using var session = factory.CreateClient();
        Task<HttpResponseMessage> Login(string password) =>
            session.PostAsJsonAsync("/api/auth/login", new { admin.Email, password });
        using var login = await Login(input.currentPassword);
        login.EnsureSuccessStatusCode();
        var token = (await login.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("accessToken").GetString();
        session.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        using var shortPassword = await session.PutAsJsonAsync(endpoint, new { input.currentPassword, newPassword = "abc" });
        Assert.Equal(HttpStatusCode.BadRequest, shortPassword.StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await session.PutAsJsonAsync(endpoint, input)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await session.GetAsync("/api/admin/stats")).StatusCode);
        session.DefaultRequestHeaders.Authorization = null;
        Assert.Equal(HttpStatusCode.Unauthorized, (await Login(input.currentPassword)).StatusCode);
        (await Login(input.newPassword)).EnsureSuccessStatusCode();
        Assert.Single(db.AuditLogs.Where(x => x.Action == "PasswordChanged" && x.ActorId == admin.Id));
    }

    private static int UserId(HttpClient client) => int.Parse(client.DefaultRequestHeaders.GetValues("X-Test-UserId").Single());
}
