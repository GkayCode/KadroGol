using KadroTamam.Api;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace KadroTamam.Tests;

public sealed class MatchRulesTests
{
    [Theory]
    [InlineData(1200, 12, 100)]
    [InlineData(1000, 11, 90.90909090909091)]
    [InlineData(0, 10, 0)]
    public void PerPlayerFee_UsesPlannedCapacity(decimal total, int players, decimal expected) =>
        Assert.InRange(Math.Abs(expected - MatchRules.PerPlayerFee(total, players)), 0, 0.0000000001m);

    [Theory]
    [InlineData(-1, 8)]
    [InlineData(100, 1)]
    [InlineData(100, 0)]
    public void PerPlayerFee_RejectsInvalidInput(decimal total, int players) =>
        Assert.Throws<ArgumentOutOfRangeException>(() => MatchRules.PerPlayerFee(total, players));

    [Theory]
    [InlineData(2, true)]
    [InlineData(30, true)]
    [InlineData(1, false)]
    [InlineData(31, false)]
    public void Capacity_IsBounded(int players, bool expected) => Assert.Equal(expected, MatchRules.IsValidCapacity(players));

    [Fact]
    public void Overlap_RejectsIntersectingIntervalsAndAllowsAdjacentMatches()
    {
        var start = new DateTimeOffset(2026, 12, 10, 18, 0, 0, TimeSpan.Zero);
        Assert.True(MatchRules.HasOverlap(start, 60, start.AddMinutes(30), 60));
        Assert.False(MatchRules.HasOverlap(start, 60, start.AddMinutes(60), 60));
        Assert.False(MatchRules.HasOverlap(start, 60, start.AddMinutes(-60), 60));
    }

    [Theory]
    [InlineData(30, true)]
    [InlineData(180, true)]
    [InlineData(29, false)]
    [InlineData(181, false)]
    public void Duration_IsBounded(int minutes, bool expected) => Assert.Equal(expected, MatchRules.IsValidDuration(minutes));

    [Theory]
    [InlineData(9, 10, true)]
    [InlineData(10, 10, false)]
    [InlineData(0, 2, true)]
    public void Approval_EnforcesRemainingCapacity(int current, int max, bool expected) => Assert.Equal(expected, MatchRules.CanApprove(current, max));

    [Fact]
    public void MatchCanOnlyCompleteAfterItsDuration()
    {
        var startsAt = new DateTimeOffset(2026, 12, 10, 18, 0, 0, TimeSpan.Zero);
        Assert.False(MatchRules.CanComplete(MatchStatus.Open, startsAt, 60, startsAt.AddMinutes(59)));
        Assert.True(MatchRules.CanComplete(MatchStatus.Full, startsAt, 60, startsAt.AddMinutes(60)));
        Assert.False(MatchRules.CanComplete(MatchStatus.Cancelled, startsAt, 60, startsAt.AddHours(2)));
        Assert.False(MatchRules.CanCancel(MatchStatus.Completed));
    }

    [Fact]
    public void MatchRequest_HasUniqueMatchAndUserIndex()
    {
        var options = new DbContextOptionsBuilder<AppDbContext>().UseSqlServer("Server=localhost;Database=unused;TrustServerCertificate=True").Options;
        using var db = new AppDbContext(options);
        var index = db.Model.FindEntityType(typeof(MatchRequest))!.GetIndexes().Single(i => i.Properties.Select(p => p.Name).SequenceEqual([nameof(MatchRequest.MatchId), nameof(MatchRequest.UserId)]));
        Assert.True(index.IsUnique);
    }

    [Fact]
    public void PasswordHasher_StoresOnlyVerifiableHash()
    {
        var user = new User { FirstName = "Ayşe", LastName = "Yılmaz", Email = "ayse@example.test", PasswordHash = "pending", Role = UserRole.Player };
        var hasher = new PasswordHasher<User>();
        user.PasswordHash = hasher.HashPassword(user, "Guv3nli-Parola-2026!");
        Assert.NotEqual("Guv3nli-Parola-2026!", user.PasswordHash);
        Assert.Equal(PasswordVerificationResult.Success, hasher.VerifyHashedPassword(user, user.PasswordHash, "Guv3nli-Parola-2026!"));
        Assert.Equal(PasswordVerificationResult.Failed, hasher.VerifyHashedPassword(user, user.PasswordHash, "yanlis"));
    }
}
