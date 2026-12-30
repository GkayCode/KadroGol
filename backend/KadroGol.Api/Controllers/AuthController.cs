using KadroGol.Api;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

public sealed record SendCodeDto(string Email);

[ApiController]
public sealed class AuthController(AuthService service, IRegistrationCodes codes, RegistrationOptions registration) : ControllerBase
{
    [HttpGet("/api/auth/registration-options")]
    [AllowAnonymous]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public RegistrationOptions GetRegistrationOptions() => registration;

    [HttpPost("/api/auth/verification-code")]
    [AllowAnonymous][EnableRateLimiting("verification")]
    public async Task<IResult> SendCode(SendCodeDto input, CancellationToken cancellationToken)
    {
        if (!registration.RequireVerification) return Results.NotFound();
        var email = input.Email.Trim().ToLowerInvariant();
        if (email.Length > 254 || !System.Net.Mail.MailAddress.TryCreate(email, out var address)
            || address.Address != email || !address.Host.Contains('.') || email.Any(char.IsControl))
            return Results.BadRequest(new { message = "Geçerli bir e-posta adresi girin." });
        try
        {
            return await codes.SendAsync(email, cancellationToken)
                ? Results.NoContent()
                : Results.Json(new { message = "Yeni kod için bir dakika bekleyin." }, statusCode: 429);
        }
        catch (MailDeliveryException)
        {
            return Results.Json(new { message = "Doğrulama e-postası gönderilemedi. Lütfen daha sonra tekrar deneyin." }, statusCode: 503);
        }
    }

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
