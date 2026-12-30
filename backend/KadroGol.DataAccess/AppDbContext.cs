using Microsoft.EntityFrameworkCore;

namespace KadroGol.Api;

public sealed class AppDbContext(DbContextOptions<AppDbContext> options) : DbContext(options)
{
    public DbSet<User> Users => Set<User>();
    public DbSet<PlayerProfile> PlayerProfiles => Set<PlayerProfile>();
    public DbSet<Pitch> Pitches => Set<Pitch>();
    public DbSet<Match> Matches => Set<Match>();
    public DbSet<MatchRequest> MatchRequests => Set<MatchRequest>();
    public DbSet<MatchPlayer> MatchPlayers => Set<MatchPlayer>();
    public DbSet<AuditLog> AuditLogs => Set<AuditLog>();
    public DbSet<MatchPost> MatchPosts => Set<MatchPost>();
    public DbSet<MatchInterest> MatchInterests => Set<MatchInterest>();
    public DbSet<PlayerInvitation> PlayerInvitations => Set<PlayerInvitation>();

    protected override void OnModelCreating(ModelBuilder b)
    {
        b.Entity<User>().Property(x => x.PasswordHash).IsConcurrencyToken();
        b.Entity<User>().HasIndex(x => x.Email).IsUnique();
        b.Entity<User>().Property(x => x.Role).HasConversion<string>().HasMaxLength(20);
        b.Entity<User>().HasOne(x => x.PlayerProfile).WithOne(x => x.User).HasForeignKey<PlayerProfile>(x => x.UserId).OnDelete(DeleteBehavior.Cascade);
        b.Entity<PlayerProfile>().Property(x => x.ShowInCommunity).HasDefaultValue(true);
        b.Entity<Pitch>().Property(x => x.PricePerHour).HasPrecision(10, 2);
        b.Entity<Pitch>().HasOne(x => x.Manager).WithMany(x => x.ManagedPitches).HasForeignKey(x => x.ManagerId).OnDelete(DeleteBehavior.Restrict);
        b.Entity<Match>().Property(x => x.TotalPrice).HasPrecision(10, 2);
        b.Entity<Match>().Property(x => x.Status).HasConversion<string>().HasMaxLength(20);
        b.Entity<Match>().Property(x => x.RowVersion).IsRowVersion();
        b.Entity<Match>().HasIndex(x => new { x.PitchId, x.MatchDateTime });
        b.Entity<Match>().HasOne(x => x.Pitch).WithMany(x => x.Matches).HasForeignKey(x => x.PitchId).OnDelete(DeleteBehavior.Restrict);
        b.Entity<Match>().HasOne(x => x.Creator).WithMany(x => x.CreatedMatches).HasForeignKey(x => x.CreatorId).OnDelete(DeleteBehavior.Restrict);
        b.Entity<MatchRequest>().Property(x => x.Status).HasConversion<string>().HasMaxLength(20);
        b.Entity<MatchRequest>().Property(x => x.RequestedPosition).HasMaxLength(160);
        b.Entity<MatchRequest>().HasIndex(x => new { x.MatchId, x.UserId }).IsUnique();
        b.Entity<MatchRequest>().HasOne(x => x.Match).WithMany(x => x.Requests).HasForeignKey(x => x.MatchId).OnDelete(DeleteBehavior.Cascade);
        b.Entity<MatchRequest>().HasOne(x => x.User).WithMany(x => x.Requests).HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Restrict);
        b.Entity<MatchPlayer>().Property(x => x.Team).HasConversion<string>().HasMaxLength(20);
        b.Entity<MatchPlayer>().HasIndex(x => new { x.MatchId, x.UserId }).IsUnique();
        b.Entity<MatchPlayer>().HasOne(x => x.Match).WithMany(x => x.Players).HasForeignKey(x => x.MatchId).OnDelete(DeleteBehavior.Cascade);
        b.Entity<MatchPlayer>().HasOne(x => x.User).WithMany(x => x.Participations).HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Restrict);
        b.Entity<MatchPost>().HasIndex(x => x.MatchId).IsUnique();
        b.Entity<MatchPost>().Property(x => x.ContactPreference).HasConversion<string>().HasMaxLength(40);
        b.Entity<MatchPost>().HasOne(x => x.Match).WithOne(x => x.Post).HasForeignKey<MatchPost>(x => x.MatchId).OnDelete(DeleteBehavior.Cascade);
        b.Entity<MatchInterest>().Property(x => x.Type).HasConversion<string>().HasMaxLength(20);
        b.Entity<MatchInterest>().HasIndex(x => new { x.MatchId, x.UserId, x.Type }).IsUnique();
        b.Entity<MatchInterest>().HasOne(x => x.Match).WithMany().HasForeignKey(x => x.MatchId).OnDelete(DeleteBehavior.Cascade);
        b.Entity<MatchInterest>().HasOne(x => x.User).WithMany().HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Restrict);
        b.Entity<PlayerInvitation>().Property(x => x.Status).HasConversion<string>().HasMaxLength(20);
        b.Entity<PlayerInvitation>().HasIndex(x => new { x.MatchId, x.InviteeId }).IsUnique();
        b.Entity<PlayerInvitation>().HasOne(x => x.Match).WithMany().HasForeignKey(x => x.MatchId).OnDelete(DeleteBehavior.Cascade);
        b.Entity<PlayerInvitation>().HasOne(x => x.Inviter).WithMany().HasForeignKey(x => x.InviterId).OnDelete(DeleteBehavior.Restrict);
        b.Entity<PlayerInvitation>().HasOne(x => x.Invitee).WithMany().HasForeignKey(x => x.InviteeId).OnDelete(DeleteBehavior.Restrict);
        b.Entity<AuditLog>().HasOne<User>().WithMany().HasForeignKey(x => x.ActorId).OnDelete(DeleteBehavior.SetNull);
    }
}
