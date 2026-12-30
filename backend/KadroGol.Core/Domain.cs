using System.ComponentModel.DataAnnotations;

namespace KadroGol.Api;

public enum UserRole { Player, Manager, Admin }
public enum MatchStatus { Open, Full, Completed, Cancelled }
public enum RequestStatus { Pending, Approved, Rejected }
public enum Team { TeamA, TeamB }
public enum ContactPreference { InAppOnly, ShareEmailWithApprovedPlayers }
public enum InterestType { Like, Interested }

public sealed class User
{
    public ICollection<MatchPlayer> Participations { get; } = [];
    public ICollection<MatchRequest> Requests { get; } = [];
    public ICollection<Match> CreatedMatches { get; } = [];
    public ICollection<Pitch> ManagedPitches { get; } = [];
    public int Id { get; set; }
    [MaxLength(80)] public required string FirstName { get; set; }
    [MaxLength(80)] public required string LastName { get; set; }
    [MaxLength(256)] public required string Email { get; set; }
    [MaxLength(512)] public required string PasswordHash { get; set; }
    public UserRole Role { get; set; }
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
    public bool IsActive { get; set; } = true;
    public PlayerProfile? PlayerProfile { get; set; }
}

public sealed class PlayerProfile
{
    public int Id { get; set; }
    public int UserId { get; set; }
    [MaxLength(2048)] public string? AvatarUrl { get; set; }
    [MaxLength(1000)] public string? Bio { get; set; }
    [Range(1, 5)] public int GoalkeeperStar { get; set; } = 1;
    [Range(1, 5)] public int DefenderStar { get; set; } = 1;
    [Range(1, 5)] public int MidfielderStar { get; set; } = 1;
    [Range(1, 5)] public int ForwardStar { get; set; } = 1;
    public bool AllowEmailSharing { get; set; }
    public bool ShowInCommunity { get; set; } = true;
    [MaxLength(100)] public string? City { get; set; }
    [MaxLength(100)] public string? District { get; set; }
    public User User { get; set; } = null!;
}

public sealed class Pitch
{
    public bool IsRejected { get; set; }
    public string? ImageUrl { get; set; }
    public int Id { get; set; }
    public int ManagerId { get; set; }
    [MaxLength(140)] public required string Name { get; set; }
    [MaxLength(100)] public required string City { get; set; }
    [MaxLength(100)] public required string District { get; set; }
    [MaxLength(500)] public required string Address { get; set; }
    public decimal PricePerHour { get; set; }
    public bool HasParking { get; set; }
    public bool HasShower { get; set; }
    public bool IsActive { get; set; }
    public User Manager { get; set; } = null!;
    public List<Match> Matches { get; set; } = [];
}

public sealed class Match
{
    public int? HomeScore { get; set; }
    public int? AwayScore { get; set; }
    public int Id { get; set; }
    public int? PitchId { get; set; }
    public int CreatorId { get; set; }
    public DateTimeOffset MatchDateTime { get; set; }
    public int DurationMinutes { get; set; } = 60;
    public decimal TotalPrice { get; set; }
    public int MaxPlayers { get; set; }
    public int CurrentPlayers { get; set; }
    [MaxLength(160)] public required string RequestedPosition { get; set; }
    [MaxLength(100)] public required string City { get; set; }
    [MaxLength(100)] public required string District { get; set; }
    public MatchStatus Status { get; set; } = MatchStatus.Open;
    public byte[] RowVersion { get; set; } = [];
    public Pitch? Pitch { get; set; }
    public User Creator { get; set; } = null!;
    public List<MatchRequest> Requests { get; set; } = [];
    public List<MatchPlayer> Players { get; set; } = [];
    public MatchPost? Post { get; set; }
}

public sealed class MatchPost
{
    public int Id { get; set; }
    public int MatchId { get; set; }
    [MaxLength(500)] public required string Description { get; set; }
    public ContactPreference ContactPreference { get; set; }
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
    public Match Match { get; set; } = null!;
}

public sealed class MatchInterest
{
    public int Id { get; set; }
    public int MatchId { get; set; }
    public int UserId { get; set; }
    public InterestType Type { get; set; }
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
    public Match Match { get; set; } = null!;
    public User User { get; set; } = null!;
}

public sealed class PlayerInvitation
{
    public int Id { get; set; }
    public int MatchId { get; set; }
    public int InviterId { get; set; }
    public int InviteeId { get; set; }
    public RequestStatus Status { get; set; } = RequestStatus.Pending;
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
    public Match Match { get; set; } = null!;
    public User Inviter { get; set; } = null!;
    public User Invitee { get; set; } = null!;
}

public sealed class MatchRequest
{
    public int Id { get; set; }
    public int MatchId { get; set; }
    public int UserId { get; set; }
    [MaxLength(160)] public required string RequestedPosition { get; set; }
    [MaxLength(500)] public string? Message { get; set; }
    public RequestStatus Status { get; set; } = RequestStatus.Pending;
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
    public Match Match { get; set; } = null!;
    public User User { get; set; } = null!;
}

public sealed class MatchPlayer
{
    public int Id { get; set; }
    public int MatchId { get; set; }
    public int UserId { get; set; }
    public Team Team { get; set; }
    public Match Match { get; set; } = null!;
    public User User { get; set; } = null!;
}

public sealed class AuditLog
{
    public long Id { get; set; }
    public int? ActorId { get; set; }
    [MaxLength(100)] public required string Action { get; set; }
    [MaxLength(100)] public required string EntityType { get; set; }
    [MaxLength(100)] public required string EntityId { get; set; }
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
}
