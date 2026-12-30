using KadroGol.Api;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

[ApiController]
public sealed class SocialController(SocialService service) : ControllerBase
{
    [HttpGet("/api/social/feed")]
    [Authorize("Player")]
    public async Task<IResult> GetSocialFeed(string? city, string? district, bool? allTurkey, DateOnly? from, DateOnly? to, string? position)
        => (await service.GetSocialFeed(AuthClaims.UserId(User), city, district, allTurkey, from, to, position)).ToHttp();

    [HttpGet("/api/social/new-players")]
    [Authorize("Player")]
    public async Task<IResult> GetSocialNewPlayers(string? city, string? district, bool? allTurkey)
        => (await service.GetSocialNewPlayers(AuthClaims.UserId(User), city, district, allTurkey)).ToHttp();

    [HttpPost("/api/social/posts")]
    [Authorize("Player")]
    public async Task<IResult> PostSocialPosts(SocialPostDto input)
        => (await service.PostSocialPosts(AuthClaims.UserId(User), input)).ToHttp();

    [HttpPut("/api/social/posts/{postId:int}/interests/{type}")]
    [Authorize("Player")]
    public async Task<IResult> PutSocialPostsInterestsById(int postId, string type)
        => (await service.PutSocialPostsInterestsById(AuthClaims.UserId(User), postId, type)).ToHttp();

    [HttpGet("/api/social/players")]
    [Authorize("Player")]
    public async Task<IResult> GetSocialPlayers(string? search)
        => (await service.GetSocialPlayers(AuthClaims.UserId(User), search)).ToHttp();

    [HttpPost("/api/social/matches/{matchId:int}/invitations")]
    [Authorize("Player")]
    public async Task<IResult> PostSocialMatchesInvitationsById(int matchId, InvitePlayerDto input)
        => (await service.PostSocialMatchesInvitationsById(AuthClaims.UserId(User), matchId, input)).ToHttp();

    [HttpGet("/api/social/invitations")]
    [Authorize("Player")]
    public async Task<IResult> GetSocialInvitations()
        => (await service.GetSocialInvitations(AuthClaims.UserId(User))).ToHttp();

    [HttpPost("/api/social/invitations/{id:int}/decision")]
    [Authorize("Player")]
    public async Task<IResult> PostSocialInvitationsDecisionById(int id, InvitationDecisionDto input)
        => (await service.PostSocialInvitationsDecisionById(AuthClaims.UserId(User), id, input)).ToHttp();

    [HttpGet("/api/social/posts/{postId:int}/contact")]
    [Authorize("Player")]
    public async Task<IResult> GetSocialPostsContactById(int postId)
        => (await service.GetSocialPostsContactById(AuthClaims.UserId(User), postId)).ToHttp();

    [HttpGet("/api/social/players/{id:int}"), Authorize("Player")]
    public async Task<IResult> Player(int id)
        => (await service.Player(id)).ToHttp();
}
