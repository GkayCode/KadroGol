using Microsoft.EntityFrameworkCore;
using static KadroGol.Api.AuditWriter;
using Microsoft.AspNetCore.Identity;

namespace KadroGol.Api;

public sealed class AuthService(AppDbContext db, LocationCatalog locations, IPasswordHasher<User> hasher, ITokenIssuer tokens, IRegistrationCodes codes, RegistrationOptions registration)
{
    private static bool ValidEmail(string email) => new System.ComponentModel.DataAnnotations.EmailAddressAttribute().IsValid(email);

    public async Task<ServiceResult> PostAuthRegister(RegisterDto input)
    {
        if (!ValidEmail(input.Email) || input.Password.Length < 10 || string.IsNullOrWhiteSpace(input.FirstName) || string.IsNullOrWhiteSpace(input.LastName)) return ServiceResult.BadRequest("Geçerli e-posta, ad, soyad ve en az 10 karakterli parola gerekli.");
        ProvinceLocation? province = null;
        DistrictLocation? district = null;
        if (input.Role != UserRole.Manager && (!string.IsNullOrWhiteSpace(input.City) || !string.IsNullOrWhiteSpace(input.District)))
        {
            if (!locations.TryResolve(input.City, input.District, out var resolvedProvince, out var resolvedDistrict))
                return ServiceResult.BadRequest("İl ve ilçe Türkiye konum kataloğundan seçilmelidir.");
            province = resolvedProvince;
            district = resolvedDistrict;
        }
        var email = input.Email.Trim().ToLowerInvariant();
        if (registration.RequireVerification && (input.VerificationCode is null || !codes.Consume(email, input.VerificationCode))) return ServiceResult.BadRequest("Kod hatalı, süresi dolmuş veya deneme hakkı tükenmiş. Yeni bir kod isteyebilirsin.");
        if (await db.Users.AnyAsync(x => x.Email == email)) return ServiceResult.Conflict("Bu e-posta zaten kayıtlı.");
        var user = new User { FirstName = input.FirstName.Trim(), LastName = input.LastName.Trim(), Email = email, PasswordHash = "pending", Role = input.Role == UserRole.Manager ? UserRole.Manager : UserRole.Player };
        user.PasswordHash = hasher.HashPassword(user, input.Password);
        if (user.Role == UserRole.Player) user.PlayerProfile = new PlayerProfile { City = province?.Name, District = district?.Name };
        db.Users.Add(user); await db.SaveChangesAsync(); await Audit(db, user.Id, "Register", "User", user.Id.ToString());
        return ServiceResult.Created($"/api/users/{user.Id}", new { user.Id, user.Email, Role = user.Role.ToString() });
    }

    public async Task<ServiceResult> PostAuthLogin(LoginDto input)
    {
        var email = input.Email.Trim().ToLowerInvariant(); var user = await db.Users.SingleOrDefaultAsync(x => x.Email == email);
        if (user is null || !user.IsActive || hasher.VerifyHashedPassword(user, user.PasswordHash, input.Password) == PasswordVerificationResult.Failed) return ServiceResult.Unauthorized();
        var response = tokens.Issue(user);
        await Audit(db, user.Id, "Login", "User", user.Id.ToString());
        return ServiceResult.Ok(response);
    }

    public async Task<ServiceResult> ChangePassword(int actorId, ChangePasswordDto input)
    {
        if (string.IsNullOrWhiteSpace(input.NewPassword) || input.NewPassword.Length is < 10 or > 256)
            return ServiceResult.BadRequest("Yeni şifre 10 ile 256 karakter arasında olmalıdır.");

        var user = await db.Users.SingleOrDefaultAsync(u => u.Id == actorId && u.IsActive && u.Role == UserRole.Admin);
        if (user is null) return ServiceResult.Forbid();
        if (hasher.VerifyHashedPassword(user, user.PasswordHash, input.CurrentPassword) == PasswordVerificationResult.Failed)
            return ServiceResult.BadRequest("Mevcut şifre hatalı.");
        if (input.CurrentPassword == input.NewPassword)
            return ServiceResult.BadRequest("Yeni şifre mevcut şifreden farklı olmalıdır.");

        user.PasswordHash = hasher.HashPassword(user, input.NewPassword);
        try
        {
            await Audit(db, actorId, "PasswordChanged", "User", actorId.ToString());
        }
        catch (DbUpdateConcurrencyException)
        {
            return ServiceResult.Conflict("Hesap değişti. Yeniden giriş yapın.");
        }
        return ServiceResult.NoContent();
    }
}
