using System.Security.Cryptography;
using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using Microsoft.IdentityModel.Tokens;
using KadroGol.Api;

public sealed class TokenIssuer(IConfiguration config) : ITokenIssuer
{
    internal const string PasswordVersionClaim = "password_version";

    internal static string PasswordVersion(string signingKey, string passwordHash) =>
        Convert.ToBase64String(HMACSHA256.HashData(Encoding.UTF8.GetBytes(signingKey),
            Encoding.UTF8.GetBytes("KadroGol.AdminPassword:" + passwordHash)));

    public LoginResponse Issue(User user)
    {
        var claims = new List<Claim> { new Claim(JwtRegisteredClaimNames.Sub, user.Id.ToString()), new Claim(ClaimTypes.NameIdentifier, user.Id.ToString()), new Claim(ClaimTypes.Role, user.Role.ToString()), new Claim(JwtRegisteredClaimNames.Email, user.Email) };
        if (user.Role == UserRole.Admin)
            claims.Add(new Claim(PasswordVersionClaim, PasswordVersion(config["Jwt:Key"]!, user.PasswordHash)));
        var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(config["Jwt:Key"]!)); var token = new JwtSecurityToken(config["Jwt:Issuer"], config["Jwt:Audience"], claims, expires: DateTime.UtcNow.AddHours(2), signingCredentials: new SigningCredentials(key, SecurityAlgorithms.HmacSha256));
        return new(new JwtSecurityTokenHandler().WriteToken(token), token.ValidTo,
            new Account(user.Id, user.FirstName, user.LastName, user.Email, user.Role.ToString()));
    }
}
