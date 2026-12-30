using KadroGol.Api;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

[ApiController]
public sealed class ManagerController(ManagerService service) : ControllerBase
{
    [HttpGet("/api/manager/pitches")]
    [Authorize("Manager")]
    public async Task<IResult> GetManagerPitches()
        => (await service.GetManagerPitches(AuthClaims.UserId(User))).ToHttp();

    [HttpGet("/api/manager/pitches/{id:int}/matches")]
    [Authorize("Manager")]
    public async Task<IResult> GetManagerPitchesMatchesById(int id)
        => (await service.GetManagerPitchesMatchesById(AuthClaims.UserId(User), id)).ToHttp();

    [HttpGet("/api/manager/reports")]
    [Authorize("Manager")]
    public async Task<IResult> GetManagerReports(DateOnly from, DateOnly to)
        => (await service.GetManagerReports(AuthClaims.UserId(User), from, to)).ToHttp();
}
