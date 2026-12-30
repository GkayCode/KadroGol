using Microsoft.EntityFrameworkCore;
using static KadroGol.Api.AuditWriter;

namespace KadroGol.Api;

public sealed class PitchesService(AppDbContext db, AutoMapper.IMapper mapper, LocationCatalog locations)
{
    public async Task<ServiceResult> GetPitches()
    => ServiceResult.Ok(await db.Pitches.Where(x => x.IsActive).Select(x => new { x.Id, x.Name, x.City, x.District, x.Address, x.PricePerHour, x.HasParking, x.HasShower, x.ImageUrl }).ToListAsync());

    public async Task<ServiceResult> PostPitches(int actorId, PitchDto input)
    {
        if (input.PricePerHour <= 0) return ServiceResult.BadRequest("Saatlik ücret sıfırdan büyük olmalı.");
        if (!locations.TryResolve(input.City, input.District, out var province, out var district)) return ServiceResult.BadRequest("İl ve ilçe Türkiye konum kataloğundan seçilmelidir.");
        var pitch = mapper.Map<Pitch>(input);
        pitch.ManagerId = actorId;
        pitch.Name = input.Name.Trim(); pitch.Address = input.Address.Trim(); pitch.City = province.Name; pitch.District = district.Name; pitch.IsActive = false;
        db.Pitches.Add(pitch); await db.SaveChangesAsync(); await Audit(db, actorId, "PitchCreated", "Pitch", pitch.Id.ToString()); return ServiceResult.Created($"/api/pitches/{pitch.Id}", mapper.Map<PitchResponse>(pitch));
    }

    public async Task<ServiceResult> PutPitchesById(int actorId, int id, PitchDto input)
    {
        var pitch = await db.Pitches.SingleOrDefaultAsync(x => x.Id == id && x.ManagerId == actorId); if (pitch is null) return ServiceResult.NotFound(); if (input.PricePerHour <= 0) return ServiceResult.BadRequest("Saatlik ücret sıfırdan büyük olmalı.");
        if (!locations.TryResolve(input.City, input.District, out var province, out var district)) return ServiceResult.BadRequest("İl ve ilçe Türkiye konum kataloğundan seçilmelidir.");
        pitch.Name = input.Name.Trim(); pitch.City = province.Name; pitch.District = district.Name; pitch.Address = input.Address.Trim(); pitch.PricePerHour = input.PricePerHour; pitch.HasParking = input.HasParking; pitch.HasShower = input.HasShower; await db.SaveChangesAsync(); return ServiceResult.Ok(mapper.Map<PitchResponse>(pitch));
    }

    public async Task<ServiceResult> Upload(int actorId, int id, Stream image)
    {
        var actor = actorId;
        var pitch = await db.Pitches.SingleOrDefaultAsync(x => x.Id == id && x.ManagerId == actor);
        if (pitch == null) return ServiceResult.NotFound();
        if (image.Length is < 12 or > 2097152)
            return ServiceResult.BadRequest("En fazla 2 MB yükleyebilirsiniz.");
        using var buffer = new MemoryStream();
        await image.CopyToAsync(buffer);
        var bytes = buffer.ToArray();
        var format = bytes.AsSpan().StartsWith(new byte[]{137,80,78,71,13,10,26,10}) ? "png"
            : bytes.AsSpan().StartsWith(new byte[]{255,216,255}) ? "jpeg" : null;
        if (format == null) return ServiceResult.BadRequest("PNG veya JPEG seçin.");
        pitch.ImageUrl = $"data:image/{format};base64,{Convert.ToBase64String(bytes)}";
        await Audit(db, actor, "PitchImage", "Pitch", id.ToString());
        return ServiceResult.NoContent();
    }
}
