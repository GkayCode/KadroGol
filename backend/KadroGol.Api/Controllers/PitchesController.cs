using KadroGol.Api;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

[ApiController]
public sealed class PitchesController(PitchesService service) : ControllerBase
{
    [HttpGet("/api/pitches")]
    [AllowAnonymous]
    public async Task<IResult> GetPitches()
        => (await service.GetPitches()).ToHttp();

    [HttpPost("/api/pitches")]
    [Authorize("Manager")]
    public async Task<IResult> PostPitches(PitchDto input)
        => (await service.PostPitches(AuthClaims.UserId(User), input)).ToHttp();

    [HttpPut("/api/pitches/{id:int}")]
    [Authorize("Manager")]
    public async Task<IResult> PutPitchesById(int id, PitchDto input)
        => (await service.PutPitchesById(AuthClaims.UserId(User), id, input)).ToHttp();

    [HttpPost("/api/pitches/{id:int}/image"), Authorize("Manager"), RequestSizeLimit(2200000)]
    public async Task<IResult> Upload(int id, IFormFile image)
    {
        await using var stream = image.OpenReadStream();
        return (await service.Upload(AuthClaims.UserId(User), id, stream)).ToHttp();
    }
}
