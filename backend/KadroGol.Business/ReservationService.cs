namespace KadroGol.Api;

public sealed class ReservationService(IMatchRepository matches)
{
    // Caller holds a serializable transaction until the match is saved.
    public async Task<(Pitch? Pitch, string? Error)> CheckAvailability(int pitchId, DateTimeOffset start, int minutes)
    {
        var pitch = await matches.LockActivePitchForUpdate(pitchId);
        if (pitch == null) return (null, "Aktif saha bulunamadı.");
        if (await matches.Overlaps(pitchId, start, minutes))
            return (null, "Bu saha ve saat aralığında başka bir maç bulunuyor.");
        return (pitch, null);
    }
}
