using KadroGol.Api;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

[ApiController]
public sealed class AdminController(AdminService service) : ControllerBase
{
    [HttpGet("/api/admin/stats")]
    [Authorize("Admin")]
    public async Task<IResult> GetAdminStats()
        => (await service.GetAdminStats()).ToHttp();

    [HttpGet("/api/admin/users")]
    [Authorize("Admin")]
    public async Task<IResult> GetAdminUsers(string? search)
        => (await service.GetAdminUsers(search)).ToHttp();

    [HttpPut("/api/admin/users/{id:int}/active")]
    [Authorize("Admin")]
    public async Task<IResult> PutAdminUsersActiveById(int id, ActiveDto input)
        => (await service.PutAdminUsersActiveById(AuthClaims.UserId(User), id, input)).ToHttp();

    [HttpPost("/api/admin/pitches/{id:int}/approve")]
    [Authorize("Admin")]
    public async Task<IResult> PostAdminPitchesApproveById(int id)
        => (await service.PostAdminPitchesApproveById(AuthClaims.UserId(User), id)).ToHttp();

    [HttpGet("/api/admin/pitches/pending")]
    [Authorize("Admin")]
    public async Task<IResult> GetAdminPitchesPending()
        => (await service.GetAdminPitchesPending()).ToHttp();

    [HttpGet("/api/admin/audit")]
    [Authorize("Admin")]
    public async Task<IResult> GetAdminAudit(int? take)
        => (await service.GetAdminAudit(take)).ToHttp();

    [HttpPut("/api/admin/users/{id:int}/role"), Authorize("Admin")]
    public async Task<IResult> ChangeRole(int id, RoleChange input)
        => (await service.ChangeRole(AuthClaims.UserId(User), id, input)).ToHttp();

    [HttpPost("/api/admin/pitches/{id:int}/reject"), Authorize("Admin")]
    public async Task<IResult> Reject(int id)
        => (await service.Reject(AuthClaims.UserId(User), id)).ToHttp();
}
