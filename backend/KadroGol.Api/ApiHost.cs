using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using System.Text.Json.Serialization;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using KadroGol.Api;
using Microsoft.IdentityModel.Tokens;
using Microsoft.OpenApi;
using Microsoft.Extensions.DependencyInjection.Extensions;

public static class ApiHost
{
    public static async Task<WebApplication> BuildAsync(WebApplicationBuilder builder)
    {
        var jwtKey = builder.Configuration["Jwt:Key"];
        if (string.IsNullOrWhiteSpace(jwtKey) || Encoding.UTF8.GetByteCount(jwtKey) < 32)
            throw new InvalidOperationException("Jwt:Key en az 32 bayt olmalı; user-secrets veya ortam değişkeni kullanın.");

        builder.Services.AddScoped<ITokenIssuer, TokenIssuer>();
        builder.Services.AddScoped<AdminService>();
        builder.Services.AddScoped<AuthService>();
        builder.Services.AddMemoryCache();
        builder.Services.AddSingleton(TimeProvider.System);
        builder.Services.AddSingleton(sp => new RegistrationOptions(
            sp.GetRequiredService<IConfiguration>().GetValue("Mail:RequireVerification", true)));
        builder.Services.AddSingleton<IRegistrationCodes, RegistrationCodes>();
        builder.Services.TryAddSingleton<IVerificationMail, VerificationMail>();
        builder.Services.AddScoped<ManagerService>();
        builder.Services.AddScoped<MatchesService>();
        builder.Services.AddScoped<MeService>();
        builder.Services.AddScoped<PitchesService>();
        builder.Services.AddScoped<SocialService>();
        builder.Services.AddScoped<IMatchRepository, MatchRepository>();
        builder.Services.AddScoped<ReservationService>();
        builder.Services.AddSingleton(LocationCatalog.LoadEmbedded());
        builder.Services.ConfigureHttpJsonOptions(options => options.SerializerOptions.Converters.Add(new JsonStringEnumConverter()));
        builder.Services.AddScoped<IPasswordHasher<User>, PasswordHasher<User>>();
        builder.Services.AddCors(o => o.AddPolicy("frontend", p => p.WithOrigins(builder.Configuration.GetSection("AllowedOrigins").Get<string[]>() ?? ["http://localhost:5173"]).AllowAnyHeader().AllowAnyMethod()));
        builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme).AddJwtBearer(o => o.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true, ValidateAudience = true, ValidateLifetime = true, ValidateIssuerSigningKey = true,
            ValidIssuer = builder.Configuration["Jwt:Issuer"], ValidAudience = builder.Configuration["Jwt:Audience"],
            IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwtKey)), ClockSkew = TimeSpan.FromSeconds(30),
            NameClaimType = ClaimTypes.NameIdentifier, RoleClaimType = ClaimTypes.Role
        });
        builder.Services.PostConfigure<JwtBearerOptions>(JwtBearerDefaults.AuthenticationScheme, options => options.Events = new JwtBearerEvents
        {
            OnTokenValidated = async context =>
            {
                var idClaim = context.Principal?.FindFirstValue(ClaimTypes.NameIdentifier);
                if (!int.TryParse(idClaim, out var userId)) { context.Fail("Token kullanıcı bilgisi geçersiz."); return; }
                var db = context.HttpContext.RequestServices.GetRequiredService<AppDbContext>();
                var account = await db.Users.Where(x => x.Id == userId && x.IsActive)
                    .Select(x => new { x.Role, Hash = x.Role == UserRole.Admin ? x.PasswordHash : null })
                    .SingleOrDefaultAsync();
                if (account is null || !context.Principal!.IsInRole(account.Role.ToString()) ||
                    (account.Hash != null && context.Principal.FindFirstValue(TokenIssuer.PasswordVersionClaim)
                        != TokenIssuer.PasswordVersion(jwtKey, account.Hash)))
                    context.Fail("Oturum geçersiz. Yeniden giriş yapın.");
            }
        });
        builder.Services.AddAuthorization(o => { o.AddPolicy("Player", p => p.RequireRole("Player")); o.AddPolicy("Manager", p => p.RequireRole("Manager")); o.AddPolicy("Admin", p => p.RequireRole("Admin")); });
        builder.Services.AddRateLimiter(o => o.AddPolicy("password-change", context =>
            RateLimitPartition.GetFixedWindowLimiter(context.User.FindFirstValue(ClaimTypes.NameIdentifier) ?? "anonymous",
                _ => new FixedWindowRateLimiterOptions { PermitLimit = 5, Window = TimeSpan.FromMinutes(1), QueueLimit = 0 })));
        builder.Services.AddRateLimiter(o =>
        {
            o.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
            o.AddPolicy("verification", context => RateLimitPartition.GetFixedWindowLimiter(
                context.Connection.RemoteIpAddress?.ToString() ?? "unknown",
                _ => new FixedWindowRateLimiterOptions { PermitLimit = 6, Window = TimeSpan.FromMinutes(1) }));
        });
        builder.Services.AddRateLimiter(o => o.AddFixedWindowLimiter("auth", options => { options.PermitLimit = 10; options.Window = TimeSpan.FromMinutes(1); options.QueueLimit = 0; options.AutoReplenishment = true; }));
        builder.Services.AddAutoMapper(cfg => {
            cfg.LicenseKey = builder.Configuration["AutoMapper:LicenseKey"];
            cfg.CreateMap<PitchDto, Pitch>(AutoMapper.MemberList.Source);
            cfg.CreateMap<Pitch, PitchResponse>();
        });
        builder.Services.AddControllers().AddApplicationPart(typeof(ApiHost).Assembly).AddJsonOptions(o => o.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter()))
            .ConfigureApiBehaviorOptions(o => o.InvalidModelStateResponseFactory = _ =>
                new Microsoft.AspNetCore.Mvc.BadRequestObjectResult(new { success = false, message = "İstek alanları eksik veya geçersiz." }));
        builder.Services.AddEndpointsApiExplorer();
        builder.Services.AddSwaggerGen(o => o.SwaggerDoc("v1", new OpenApiInfo { Title = "KadroGol API", Version = "v1", Description = "Halı saha maç ve oyuncu eşleştirme API'si" }));
        var app = builder.Build();
        if (app.Environment.IsDevelopment())
        {
            var playerEmail = app.Configuration["SeedPlayer:Email"];
            var playerPassword = app.Configuration["SeedPlayer:Password"];
            var playerFirstName = app.Configuration["SeedPlayer:FirstName"];
            var playerLastName = app.Configuration["SeedPlayer:LastName"];
            if (!string.IsNullOrWhiteSpace(playerEmail) && !string.IsNullOrWhiteSpace(playerPassword) &&
                !string.IsNullOrWhiteSpace(playerFirstName) && !string.IsNullOrWhiteSpace(playerLastName))
            {
                await using var scope = app.Services.CreateAsyncScope();
                var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
                var email = playerEmail.Trim().ToLowerInvariant();
                if (!await db.Users.AnyAsync(x => x.Email == email))
                {
                    var hasher = scope.ServiceProvider.GetRequiredService<IPasswordHasher<User>>();
                    var player = new User { FirstName = playerFirstName.Trim(), LastName = playerLastName.Trim(), Email = email, PasswordHash = "pending", Role = UserRole.Player, PlayerProfile = new PlayerProfile() };
                    player.PasswordHash = hasher.HashPassword(player, playerPassword);
                    db.Users.Add(player);
                    await db.SaveChangesAsync();
                }
            }
            var adminEmail = app.Configuration["SeedAdmin:Email"];
            var adminPassword = app.Configuration["SeedAdmin:Password"];
            if (!string.IsNullOrWhiteSpace(adminEmail) && !string.IsNullOrWhiteSpace(adminPassword) && adminPassword.Length >= 10)
            {
                await using var scope = app.Services.CreateAsyncScope();
                var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
                if (!await db.Users.AnyAsync(x => x.Email == adminEmail.Trim().ToLowerInvariant()))
                {
                    var hasher = scope.ServiceProvider.GetRequiredService<IPasswordHasher<User>>();
                    var admin = new User { FirstName = "Sistem", LastName = "Yöneticisi", Email = adminEmail.Trim().ToLowerInvariant(), PasswordHash = "pending", Role = UserRole.Admin };
                    admin.PasswordHash = hasher.HashPassword(admin, adminPassword);
                    db.Users.Add(admin);
                    await db.SaveChangesAsync();
                }
            }
        }
        app.UseExceptionHandler(handler => handler.Run(async context =>
        {
            try
            {
                await using var scope = app.Services.CreateAsyncScope();
                var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
                db.AuditLogs.Add(new AuditLog { Action = "SystemError", EntityType = "Request", EntityId = context.TraceIdentifier });
                await db.SaveChangesAsync();
            }
            catch (Exception ex) { app.Logger.LogError(ex, "Hata kaydı yazılamadı"); }
            context.Response.StatusCode = 500;
            await context.Response.WriteAsJsonAsync(new { success = false, message = "Beklenmeyen bir sunucu hatası oluştu." });
        }));
        app.UseStatusCodePages(c => c.HttpContext.Response.WriteAsJsonAsync(new {
            success = false, message = c.HttpContext.Response.StatusCode switch {
                401 => "Oturum geçersiz.", 403 => "Yetkiniz yok.", 404 => "Kayıt bulunamadı.", 429 => "Çok fazla istek.", _ => "İstek işlenemedi."
            }
        }));
        app.UseRouting();
        app.UseCors("frontend");
        app.UseAuthentication();
        app.UseRateLimiter();
        app.UseAuthorization();
        if (app.Environment.IsDevelopment()) { app.UseSwagger(); app.UseSwaggerUI(); }

        app.MapControllers();
        return app;
    }
}
