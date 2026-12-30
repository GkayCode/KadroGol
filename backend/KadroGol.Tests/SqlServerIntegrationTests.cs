using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using KadroGol.Api;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace KadroGol.Tests;

[CollectionDefinition("SQL Server integration", DisableParallelization = true)]
public sealed class SqlServerIntegrationCollection { }

[Collection("SQL Server integration")]
public sealed class SqlServerIntegrationTests
{
    [SqlServerFact]
    public async Task ReservationCollisionRejectsOverlapAndAllowsAdjacentBooking()
    {
        await using var factory = await CreateFactory();
        using var manager = await Register(factory, "Manager");
        using var player = await Register(factory, "Player");
        var pitchId = await AddActivePitch(factory, UserId(manager));
        var start = DateTimeOffset.UtcNow.AddDays(2).Date.AddHours(18);

        using var first = await CreateMatch(player, pitchId, start);
        first.EnsureSuccessStatusCode();
        using var overlapping = await CreateMatch(player, pitchId, start.AddMinutes(30));
        Assert.Equal(HttpStatusCode.BadRequest, overlapping.StatusCode);
        using var adjacent = await CreateMatch(player, pitchId, start.AddHours(1));
        Assert.Equal(HttpStatusCode.Created, adjacent.StatusCode);

        var simultaneousStart = start.AddHours(3);
        var simultaneous = await Task.WhenAll(CreateMatch(player, pitchId, simultaneousStart), CreateMatch(player, pitchId, simultaneousStart));
        using var firstSimultaneous = simultaneous[0];
        using var secondSimultaneous = simultaneous[1];
        var simultaneousResponses = new[] { firstSimultaneous, secondSimultaneous };
        Assert.Single(simultaneousResponses, response => response.StatusCode == HttpStatusCode.Created);
        Assert.Single(simultaneousResponses, response => response.StatusCode == HttpStatusCode.BadRequest);

        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        Assert.Equal(1, await db.Matches.CountAsync(match => match.PitchId == pitchId && match.MatchDateTime == simultaneousStart));
    }

    [SqlServerFact]
    public async Task ConcurrentInvitationAcceptanceNeverExceedsMatchCapacity()
    {
        await using var factory = await CreateFactory();
        using var owner = await Register(factory, "Player");
        using var firstPlayer = await Register(factory, "Player");
        using var secondPlayer = await Register(factory, "Player");
        var matchId = await CreateMatchPost(owner, missingPlayers: 1);
        var firstInvitationId = await Invite(owner, matchId, UserId(firstPlayer));
        var secondInvitationId = await Invite(owner, matchId, UserId(secondPlayer));

        var decisions = await Task.WhenAll(
            firstPlayer.PostAsJsonAsync($"/api/social/invitations/{firstInvitationId}/decision", new { accept = true }),
            secondPlayer.PostAsJsonAsync($"/api/social/invitations/{secondInvitationId}/decision", new { accept = true }));
        using var firstResponse = decisions[0];
        using var secondResponse = decisions[1];
        var responses = new[] { firstResponse, secondResponse };
        Assert.Single(responses, response => response.IsSuccessStatusCode);
        Assert.All(responses.Where(response => !response.IsSuccessStatusCode), response => Assert.Contains(response.StatusCode, new[] { HttpStatusCode.BadRequest, HttpStatusCode.Conflict }));

        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var match = await db.Matches.SingleAsync(item => item.Id == matchId);
        Assert.Equal(match.MaxPlayers, match.CurrentPlayers);
        Assert.Equal(match.MaxPlayers, await db.MatchPlayers.CountAsync(item => item.MatchId == matchId));

        var requestMatchId = await CreateMatchPost(owner, missingPlayers: 1);
        using (var requestResponse = await firstPlayer.PostAsJsonAsync($"/api/matches/{requestMatchId}/requests", new { requestedPosition = "Defans", message = "SQL test" })) requestResponse.EnsureSuccessStatusCode();
        using (var requestResponse = await secondPlayer.PostAsJsonAsync($"/api/matches/{requestMatchId}/requests", new { requestedPosition = "Forvet", message = "SQL test" })) requestResponse.EnsureSuccessStatusCode();
        await using var requestScope = factory.Services.CreateAsyncScope();
        var requestDb = requestScope.ServiceProvider.GetRequiredService<AppDbContext>();
        var requests = await requestDb.MatchRequests.Where(item => item.MatchId == requestMatchId).Select(item => new { item.Id, item.UserId }).ToListAsync();
        var approvals = await Task.WhenAll(requests.Select(request => owner.PostAsJsonAsync($"/api/matches/{requestMatchId}/requests/{request.Id}/decision", new { approve = true })));
        using var firstApproval = approvals[0];
        using var secondApproval = approvals[1];
        var approvalResponses = new[] { firstApproval, secondApproval };
        Assert.Single(approvalResponses, response => response.IsSuccessStatusCode);
        Assert.All(approvalResponses.Where(response => !response.IsSuccessStatusCode), response => Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode));
        var requestedMatch = await requestDb.Matches.SingleAsync(item => item.Id == requestMatchId);
        Assert.Equal(requestedMatch.MaxPlayers, requestedMatch.CurrentPlayers);
        Assert.Equal(requestedMatch.MaxPlayers, await requestDb.MatchPlayers.CountAsync(item => item.MatchId == requestMatchId));
    }

    private static async Task<SqlServerApiTestFactory> CreateFactory()
    {
        var connectionString = Environment.GetEnvironmentVariable("KADROGOL_TEST_SQLSERVER");
        if (string.IsNullOrWhiteSpace(connectionString))
            throw new InvalidOperationException("SQL Server testleri için KADROGOL_TEST_SQLSERVER bağlantı dizesini ayarlayın.");

        var factory = new SqlServerApiTestFactory(connectionString);
        try
        {
            await factory.ApplyMigrationsAsync();
            return factory;
        }
        catch
        {
            await factory.DisposeAsync();
            throw;
        }
    }

    private static async Task<HttpClient> Register(SqlServerApiTestFactory factory, string role)
    {
        var client = factory.CreateClient();
        var suffix = Guid.NewGuid().ToString("N");
        var verificationCode = await TestMailbox.RequestAsync(client, factory.Services, $"{suffix}@example.test");
        using var registration = await client.PostAsJsonAsync("/api/auth/register", new
        {
            verificationCode, firstName = "SQL", lastName = "Test", email = $"{suffix}@example.test",
            password = "test-only-password-2026", role, city = "Kocaeli", district = "İzmit"
        });
        registration.EnsureSuccessStatusCode();
        using var registered = JsonDocument.Parse(await registration.Content.ReadAsStringAsync());
        var id = registered.RootElement.GetProperty("id").GetInt32();
        using var login = await client.PostAsJsonAsync("/api/auth/login", new { email = $"{suffix}@example.test", password = "test-only-password-2026" });
        login.EnsureSuccessStatusCode();
        using var auth = JsonDocument.Parse(await login.Content.ReadAsStringAsync());
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", auth.RootElement.GetProperty("accessToken").GetString());
        client.DefaultRequestHeaders.Add("X-Test-UserId", id.ToString());
        return client;
    }

    private static async Task<int> AddActivePitch(SqlServerApiTestFactory factory, int managerId)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var pitch = new Pitch { ManagerId = managerId, Name = "SQL Test Sahası", City = "Kocaeli", District = "İzmit", Address = "Test adresi", PricePerHour = 1000, IsActive = true };
        db.Pitches.Add(pitch);
        await db.SaveChangesAsync();
        return pitch.Id;
    }

    private static async Task<HttpResponseMessage> CreateMatch(HttpClient player, int pitchId, DateTimeOffset start) =>
        await player.PostAsJsonAsync("/api/matches", new { pitchId, matchDateTime = start, durationMinutes = 60, totalPrice = 1400m, maxPlayers = 14, requestedPosition = "Defans" });

    private static async Task<int> CreateMatchPost(HttpClient owner, int missingPlayers)
    {
        using var response = await owner.PostAsJsonAsync("/api/social/posts", new
        {
            description = "SQL Server kapasite testi", city = "Kocaeli", district = "İzmit", pitchId = (int?)null,
            matchDateTime = DateTimeOffset.UtcNow.AddDays(2), missingPlayers, positions = "Defans",
            perPlayerFee = 40m, contactPreference = "InAppOnly", durationMinutes = 60
        });
        response.EnsureSuccessStatusCode();
        using var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        return body.RootElement.GetProperty("matchId").GetInt32();
    }

    private static async Task<int> Invite(HttpClient owner, int matchId, int playerId)
    {
        using var response = await owner.PostAsJsonAsync($"/api/social/matches/{matchId}/invitations", new { playerId });
        response.EnsureSuccessStatusCode();
        using var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        return body.RootElement.GetProperty("id").GetInt32();
    }

    private static int UserId(HttpClient client) => int.Parse(client.DefaultRequestHeaders.GetValues("X-Test-UserId").Single());
}

public sealed class SqlServerFactAttribute : FactAttribute
{
    public SqlServerFactAttribute()
    {
        if (string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("KADROGOL_TEST_SQLSERVER")))
            Skip = "SQL Server testleri için KADROGOL_TEST_SQLSERVER bağlantı dizesini ayarlayın.";
    }
}
