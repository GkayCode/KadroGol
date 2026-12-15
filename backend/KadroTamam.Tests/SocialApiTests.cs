using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace KadroTamam.Tests;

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
            var db = scope.ServiceProvider.GetRequiredService<KadroTamam.Api.AppDbContext>();
            KadroTamam.Api.User AddTestPlayer(string firstName, string? city, string? district, bool active = true, bool visible = true, DateTimeOffset? createdAt = null)
            {
                var user = new KadroTamam.Api.User
                {
                    FirstName = firstName, LastName = "Test", Email = $"{Guid.NewGuid():N}@example.test",
                    PasswordHash = "test-only", Role = KadroTamam.Api.UserRole.Player, IsActive = active,
                    CreatedAt = createdAt ?? DateTimeOffset.UtcNow,
                    PlayerProfile = new KadroTamam.Api.PlayerProfile { City = city, District = district, ShowInCommunity = visible }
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
        var db = scope.ServiceProvider.GetRequiredService<KadroTamam.Api.AppDbContext>();
        var acceptedMatch = await db.Matches.FindAsync(fullAfterAccept.MatchId);
        Assert.NotNull(acceptedMatch);
        Assert.Equal(2, acceptedMatch.CurrentPlayers);
        Assert.Equal(KadroTamam.Api.MatchStatus.Full, acceptedMatch.Status);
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
        using var registration = await client.PostAsJsonAsync("/api/auth/register", new
        {
            firstName = "Test", lastName = "Oyuncu", email = $"{suffix}@example.test",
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

    private static int UserId(HttpClient client) => int.Parse(client.DefaultRequestHeaders.GetValues("X-Test-UserId").Single());
}
