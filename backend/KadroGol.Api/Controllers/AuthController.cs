using KadroGol.Api;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

[ApiController]
public sealed class AuthController(AuthService service) : ControllerBase
{
    [HttpPost("/api/auth/register")]
    [AllowAnonymous][EnableRateLimiting("auth")]
    public async Task<IResult> PostAuthRegister(RegisterDto input)
        => (await service.PostAuthRegister(input)).ToHttp();

    [HttpPost("/api/auth/login")]
    [AllowAnonymous][EnableRateLimiting("auth")]
    public async Task<IResult> PostAuthLogin(LoginDto input)
        => (await service.PostAuthLogin(input)).ToHttp();

    [HttpPut("/api/admin/me/password")]
    [Authorize("Admin")]
    [EnableRateLimiting("password-change")]
    public async Task<IResult> ChangePassword(ChangePasswordDto input)
        => (await service.ChangePassword(AuthClaims.UserId(User), input)).ToHttp();
}
