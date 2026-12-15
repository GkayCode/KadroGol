namespace KadroTamam.Api;

public static class MatchRules
{
    public static decimal PerPlayerFee(decimal totalPrice, int maxPlayers)
    {
        if (totalPrice < 0) throw new ArgumentOutOfRangeException(nameof(totalPrice));
        if (maxPlayers < 2) throw new ArgumentOutOfRangeException(nameof(maxPlayers));
        return totalPrice / maxPlayers;
    }

    public static bool IsValidCapacity(int maxPlayers) => maxPlayers is >= 2 and <= 30;
    public static bool CanApprove(int currentPlayers, int maxPlayers) => IsValidCapacity(maxPlayers) && currentPlayers >= 0 && currentPlayers < maxPlayers;
    public static bool IsValidDuration(int durationMinutes) => durationMinutes is >= 30 and <= 180;
    public static bool CanCancel(MatchStatus status) => status is MatchStatus.Open or MatchStatus.Full;
    public static bool CanComplete(MatchStatus status, DateTimeOffset startsAt, int durationMinutes, DateTimeOffset now) =>
        CanCancel(status) && startsAt.AddMinutes(durationMinutes) <= now;
    public static bool HasOverlap(DateTimeOffset startA, int durationA, DateTimeOffset startB, int durationB) =>
        startA < startB.AddMinutes(durationB) && startA.AddMinutes(durationA) > startB;
}
