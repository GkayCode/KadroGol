using KadroGol.Api;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

[ApiController]
public sealed class MeController(MeService service) : ControllerBase
{
    [HttpGet("/api/me")]
    [Authorize()]
    public async Task<IResult> GetMe()
        => (await service.GetMe(AuthClaims.UserId(User))).ToHttp();

    [HttpPut("/api/me/profile")]
    [Authorize("Player")]
    public async Task<IResult> PutMeProfile(ProfileDto input)
        => (await service.PutMeProfile(AuthClaims.UserId(User), input)).ToHttp();

    [HttpGet("/api/me/requests")]
    [Authorize("Player")]
    public async Task<IResult> GetMeRequests()
        => (await service.GetMeRequests(AuthClaims.UserId(User))).ToHttp();

    [HttpGet("/api/me/matches")]
    [Authorize("Player")]
    public async Task<IResult> GetMeMatches()
        => (await service.GetMeMatches(AuthClaims.UserId(User))).ToHttp();

    [HttpGet("/api/me/upcoming")]
    [Authorize("Player")]
    public async Task<IResult> GetMeUpcoming()
        => (await service.GetMeUpcoming(AuthClaims.UserId(User))).ToHttp();

    [HttpGet("/api/me/history")]
    [Authorize("Player")]
    public async Task<IResult> GetMeHistory()
        => (await service.GetMeHistory(AuthClaims.UserId(User))).ToHttp();
}
