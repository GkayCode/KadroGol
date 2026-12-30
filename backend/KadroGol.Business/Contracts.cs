namespace KadroGol.Api;

public sealed record RegistrationOptions(bool RequireVerification);
public sealed record RegisterDto(string FirstName, string LastName, string Email, string Password, UserRole Role = UserRole.Player, string? City = null, string? District = null, string? VerificationCode = null);
public sealed record LoginDto(string Email, string Password);
public sealed record ProfileDto(string? AvatarUrl, string? Bio, int GoalkeeperStar, int DefenderStar, int MidfielderStar, int ForwardStar, bool AllowEmailSharing = false, string? City = null, string? District = null, bool? ShowInCommunity = null);
public sealed record PitchDto(string Name, string City, string District, string Address, decimal PricePerHour, bool HasParking, bool HasShower);
public sealed record CreateMatchDto(int PitchId, DateTimeOffset MatchDateTime, int DurationMinutes, decimal TotalPrice, int MaxPlayers, string RequestedPosition, int? MissingPlayers = null);
public sealed record RequestDto(string RequestedPosition, string? Message);
public sealed record DecisionDto(bool Approve);
public sealed record ActiveDto(bool IsActive);
public sealed record MatchStatusDto(string Status, int? HomeScore = null, int? AwayScore = null);
public sealed record SocialPostDto(string Description, string City, string District, int? PitchId, DateTimeOffset MatchDateTime, int MissingPlayers, string Positions, decimal PerPlayerFee, ContactPreference ContactPreference, int DurationMinutes = 60);
public sealed record InvitePlayerDto(int PlayerId);
public sealed record InvitationDecisionDto(bool Accept);

public sealed record PitchResponse(int Id, string Name, string City, string District, string Address, decimal PricePerHour, bool HasParking, bool HasShower, bool IsActive, bool IsRejected, string? ImageUrl);
public sealed record RoleChange([property: System.Text.Json.Serialization.JsonRequired] UserRole Role);

public interface ITokenIssuer
{
    LoginResponse Issue(User user);
}

public sealed record LoginResponse(string AccessToken, DateTime ExpiresAt, Account User);
public sealed record Account(int Id, string FirstName, string LastName, string Email, string Role);

public sealed record ChangePasswordDto(string CurrentPassword, string NewPassword);
