using KadroGol.Api;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

[ApiController]
public sealed class MatchesController(MatchesService service) : ControllerBase
{
    [HttpGet("/api/matches")]
    [Authorize("Player")]
    public async Task<IResult> GetMatches(string? city, string? district, bool? allTurkey, DateOnly? date, string? position)
        => (await service.GetMatches(AuthClaims.UserId(User), city, district, allTurkey, date, position)).ToHttp();

    [HttpGet("/api/matches/{id:int}")]
    [AllowAnonymous]
    public async Task<IResult> GetMatchesById(int id)
        => (await service.GetMatchesById(id)).ToHttp();

    [HttpPost("/api/matches")]
    [Authorize("Player")]
    public async Task<IResult> PostMatches(CreateMatchDto input)
        => (await service.PostMatches(AuthClaims.UserId(User), input)).ToHttp();

    [HttpPost("/api/matches/{id:int}/requests")]
    [Authorize("Player")]
    public async Task<IResult> PostMatchesRequestsById(int id, RequestDto input)
        => (await service.PostMatchesRequestsById(AuthClaims.UserId(User), id, input)).ToHttp();

    [HttpGet("/api/matches/{id:int}/requests")]
    [Authorize("Player")]
    public async Task<IResult> GetMatchesRequestsById(int id)
        => (await service.GetMatchesRequestsById(AuthClaims.UserId(User), id)).ToHttp();

    [HttpPost("/api/matches/{matchId:int}/requests/{requestId:int}/decision")]
    [Authorize("Player")]
    public async Task<IResult> PostMatchesRequestsDecisionById(int matchId, int requestId, DecisionDto input)
        => (await service.PostMatchesRequestsDecisionById(AuthClaims.UserId(User), matchId, requestId, input)).ToHttp();

    [HttpPost("/api/matches/{id:int}/status")]
    [Authorize("Player")]
    public async Task<IResult> PostMatchesStatusById(int id, MatchStatusDto input)
        => (await service.PostMatchesStatusById(AuthClaims.UserId(User), id, input)).ToHttp();
}
