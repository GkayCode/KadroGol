using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using System.Text.Json.Serialization;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using KadroTamam.Api;
using Microsoft.IdentityModel.Tokens;
using Microsoft.OpenApi;

var builder = WebApplication.CreateBuilder(args);
var jwtKey = builder.Configuration["Jwt:Key"];
if (string.IsNullOrWhiteSpace(jwtKey) || Encoding.UTF8.GetByteCount(jwtKey) < 32)
    throw new InvalidOperationException("Jwt:Key en az 32 bayt olmalı; user-secrets veya ortam değişkeni kullanın.");
builder.Services.AddDbContext<AppDbContext>(o => o.UseSqlServer(builder.Configuration.GetConnectionString("Default")));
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
        if (!await db.Users.AnyAsync(x => x.Id == userId && x.IsActive)) context.Fail("Kullanıcı hesabı etkin değil.");
    }
});
builder.Services.AddAuthorization(o => { o.AddPolicy("Player", p => p.RequireRole("Player")); o.AddPolicy("Manager", p => p.RequireRole("Manager")); o.AddPolicy("Admin", p => p.RequireRole("Admin")); });
builder.Services.AddRateLimiter(o => o.AddFixedWindowLimiter("auth", options => { options.PermitLimit = 10; options.Window = TimeSpan.FromMinutes(1); options.QueueLimit = 0; options.AutoReplenishment = true; }));
builder.Services.AddOpenApi();
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(o => o.SwaggerDoc("v1", new OpenApiInfo { Title = "KadroTamam API", Version = "v1", Description = "Halı saha maç ve oyuncu eşleştirme API'si" }));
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
app.UseExceptionHandler(handler => handler.Run(async context => { context.Response.StatusCode = 500; context.Response.ContentType = "application/problem+json"; await context.Response.WriteAsJsonAsync(new Microsoft.AspNetCore.Mvc.ProblemDetails { Status = 500, Title = "Beklenmeyen bir sunucu hatası oluştu." }); }));
app.UseRateLimiter(); app.UseCors("frontend"); app.UseAuthentication(); app.UseAuthorization();
if (app.Environment.IsDevelopment()) { app.UseSwagger(); app.UseSwaggerUI(); }

app.MapGet("/api/locations/provinces", (LocationCatalog locations) => Results.Ok(locations.Provinces.Select(province => new { province.Id, province.Name })))
    .AllowAnonymous().WithSummary("Türkiye'nin 81 ilini getirir.");
app.MapGet("/api/locations/provinces/{provinceId:int}/districts", (int provinceId, LocationCatalog locations) =>
    locations.TryGetProvince(provinceId, out var province)
        ? Results.Ok(province.Districts.Select(district => new { district.Id, district.Name, district.ProvinceId }))
        : Results.NotFound(new { message = "İl bulunamadı." }))
    .AllowAnonymous().WithSummary("Seçilen ile bağlı ilçeleri getirir.");

app.MapPost("/api/auth/register", async (RegisterDto input, AppDbContext db, IPasswordHasher<User> hasher, LocationCatalog locations) =>
{
    if (!ValidEmail(input.Email) || input.Password.Length < 10 || string.IsNullOrWhiteSpace(input.FirstName) || string.IsNullOrWhiteSpace(input.LastName)) return Results.ValidationProblem(new Dictionary<string, string[]> { ["register"] = ["Geçerli e-posta, ad, soyad ve en az 10 karakterli parola gerekli."] });
    ProvinceLocation? province = null;
    DistrictLocation? district = null;
    if (input.Role != UserRole.Manager && (!string.IsNullOrWhiteSpace(input.City) || !string.IsNullOrWhiteSpace(input.District)))
    {
        if (!locations.TryResolve(input.City, input.District, out var resolvedProvince, out var resolvedDistrict))
            return Results.BadRequest(new { message = "İl ve ilçe Türkiye konum kataloğundan seçilmelidir." });
        province = resolvedProvince;
        district = resolvedDistrict;
    }
    var email = input.Email.Trim().ToLowerInvariant();
    if (await db.Users.AnyAsync(x => x.Email == email)) return Results.Conflict(new { message = "Bu e-posta zaten kayıtlı." });
    var user = new User { FirstName = input.FirstName.Trim(), LastName = input.LastName.Trim(), Email = email, PasswordHash = "pending", Role = input.Role == UserRole.Manager ? UserRole.Manager : UserRole.Player };
    user.PasswordHash = hasher.HashPassword(user, input.Password);
    if (user.Role == UserRole.Player) user.PlayerProfile = new PlayerProfile { City = province?.Name, District = district?.Name };
    db.Users.Add(user); await db.SaveChangesAsync(); return Results.Created($"/api/users/{user.Id}", new { user.Id, user.Email, Role = user.Role.ToString() });
}).AllowAnonymous().RequireRateLimiting("auth").WithSummary("Oyuncu veya saha yöneticisi hesabı oluşturur.");

app.MapPost("/api/auth/login", async (LoginDto input, AppDbContext db, IPasswordHasher<User> hasher, IConfiguration config) =>
{
    var email = input.Email.Trim().ToLowerInvariant(); var user = await db.Users.SingleOrDefaultAsync(x => x.Email == email);
    if (user is null || !user.IsActive || hasher.VerifyHashedPassword(user, user.PasswordHash, input.Password) == PasswordVerificationResult.Failed) return Results.Unauthorized();
    var claims = new[] { new Claim(JwtRegisteredClaimNames.Sub, user.Id.ToString()), new Claim(ClaimTypes.NameIdentifier, user.Id.ToString()), new Claim(ClaimTypes.Role, user.Role.ToString()), new Claim(JwtRegisteredClaimNames.Email, user.Email) };
    var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(config["Jwt:Key"]!)); var token = new JwtSecurityToken(config["Jwt:Issuer"], config["Jwt:Audience"], claims, expires: DateTime.UtcNow.AddHours(2), signingCredentials: new SigningCredentials(key, SecurityAlgorithms.HmacSha256));
    return Results.Ok(new { accessToken = new JwtSecurityTokenHandler().WriteToken(token), expiresAt = token.ValidTo, user = new { user.Id, user.FirstName, user.LastName, user.Email, Role = user.Role.ToString() } });
}).AllowAnonymous().RequireRateLimiting("auth").WithSummary("JWT access token üretir.");

app.MapGet("/api/me", async (ClaimsPrincipal principal, AppDbContext db) =>
{
    var id = AuthClaims.UserId(principal);
    var user = await db.Users.AsNoTracking()
        .Where(x => x.Id == id)
        .Select(x => new
        {
            x.Id, x.FirstName, x.LastName, x.Email,
            Role = x.Role.ToString(),
            Profile = x.PlayerProfile == null ? null : new
            {
                x.PlayerProfile.AvatarUrl, x.PlayerProfile.Bio,
                x.PlayerProfile.GoalkeeperStar, x.PlayerProfile.DefenderStar,
                x.PlayerProfile.MidfielderStar, x.PlayerProfile.ForwardStar,
                x.PlayerProfile.City, x.PlayerProfile.District, x.PlayerProfile.ShowInCommunity
            }
        }).SingleOrDefaultAsync();
    return user is null ? Results.NotFound() : Results.Ok(user);
}).RequireAuthorization();
app.MapPut("/api/me/profile", async (ProfileDto input, ClaimsPrincipal principal, AppDbContext db, LocationCatalog locations) =>
{
    if (input.GoalkeeperStar is < 1 or > 5 || input.DefenderStar is < 1 or > 5 || input.MidfielderStar is < 1 or > 5 || input.ForwardStar is < 1 or > 5) return Results.ValidationProblem(new Dictionary<string, string[]> { ["stars"] = ["Mevki yıldızları 1 ile 5 arasında olmalıdır."] });
    var profile = await db.PlayerProfiles.SingleOrDefaultAsync(x => x.UserId == AuthClaims.UserId(principal)); if (profile is null) return Results.NotFound();
    if (input.City is not null || input.District is not null)
    {
        if (string.IsNullOrWhiteSpace(input.City) && string.IsNullOrWhiteSpace(input.District))
        {
            profile.City = null;
            profile.District = null;
        }
        else if (locations.TryResolve(input.City, input.District, out var province, out var district))
        {
            profile.City = province.Name;
            profile.District = district.Name;
        }
        else return Results.BadRequest(new { message = "İl ve ilçe Türkiye konum kataloğundan seçilmelidir." });
    }
    profile.Bio = input.Bio; profile.AvatarUrl = input.AvatarUrl; profile.AllowEmailSharing = input.AllowEmailSharing; profile.ShowInCommunity = input.ShowInCommunity ?? profile.ShowInCommunity; profile.GoalkeeperStar = input.GoalkeeperStar; profile.DefenderStar = input.DefenderStar; profile.MidfielderStar = input.MidfielderStar; profile.ForwardStar = input.ForwardStar; await db.SaveChangesAsync(); return Results.Ok(new { profile.AvatarUrl, profile.Bio, profile.AllowEmailSharing, profile.ShowInCommunity, profile.GoalkeeperStar, profile.DefenderStar, profile.MidfielderStar, profile.ForwardStar, profile.City, profile.District });
}).RequireAuthorization("Player");

app.MapGet("/api/pitches", async (AppDbContext db) => Results.Ok(await db.Pitches.Where(x => x.IsActive).Select(x => new { x.Id, x.Name, x.City, x.District, x.Address, x.PricePerHour, x.HasParking, x.HasShower }).ToListAsync())).AllowAnonymous();
app.MapPost("/api/pitches", async (PitchDto input, ClaimsPrincipal principal, AppDbContext db, LocationCatalog locations) =>
{
    if (input.PricePerHour <= 0) return Results.BadRequest(new { message = "Saatlik ücret sıfırdan büyük olmalı." });
    if (!locations.TryResolve(input.City, input.District, out var province, out var district)) return Results.BadRequest(new { message = "İl ve ilçe Türkiye konum kataloğundan seçilmelidir." });
    var pitch = new Pitch { ManagerId = AuthClaims.UserId(principal), Name = input.Name.Trim(), City = province.Name, District = district.Name, Address = input.Address.Trim(), PricePerHour = input.PricePerHour, HasParking = input.HasParking, HasShower = input.HasShower, IsActive = false };
    db.Pitches.Add(pitch); await db.SaveChangesAsync(); await Audit(db, AuthClaims.UserId(principal), "PitchCreated", "Pitch", pitch.Id.ToString()); return Results.Created($"/api/pitches/{pitch.Id}", pitch);
}).RequireAuthorization("Manager");
app.MapPut("/api/pitches/{id:int}", async (int id, PitchDto input, ClaimsPrincipal principal, AppDbContext db, LocationCatalog locations) =>
{
    var pitch = await db.Pitches.SingleOrDefaultAsync(x => x.Id == id && x.ManagerId == AuthClaims.UserId(principal)); if (pitch is null) return Results.NotFound(); if (input.PricePerHour <= 0) return Results.BadRequest(new { message = "Saatlik ücret sıfırdan büyük olmalı." });
    if (!locations.TryResolve(input.City, input.District, out var province, out var district)) return Results.BadRequest(new { message = "İl ve ilçe Türkiye konum kataloğundan seçilmelidir." });
    pitch.Name = input.Name.Trim(); pitch.City = province.Name; pitch.District = district.Name; pitch.Address = input.Address.Trim(); pitch.PricePerHour = input.PricePerHour; pitch.HasParking = input.HasParking; pitch.HasShower = input.HasShower; await db.SaveChangesAsync(); return Results.Ok(pitch);
}).RequireAuthorization("Manager");

app.MapGet("/api/matches", async (string? city, string? district, bool? allTurkey, DateOnly? date, string? position, ClaimsPrincipal principal, AppDbContext db, LocationCatalog locations) =>
{
    var q = db.Matches.AsNoTracking().Include(x => x.Pitch).Where(x => x.Status == MatchStatus.Open && x.CurrentPlayers < x.MaxPlayers && x.MatchDateTime > DateTimeOffset.UtcNow && x.Pitch != null && x.Pitch.IsActive);
    if (allTurkey != true)
    {
        var requestedCity = city;
        if (string.IsNullOrWhiteSpace(requestedCity) && string.IsNullOrWhiteSpace(district))
            requestedCity = await db.PlayerProfiles.Where(x => x.UserId == AuthClaims.UserId(principal)).Select(x => x.City).SingleOrDefaultAsync();
        if (!string.IsNullOrWhiteSpace(district) && string.IsNullOrWhiteSpace(requestedCity)) return Results.BadRequest(new { message = "İlçe filtresi için önce il seçin." });
        if (!string.IsNullOrWhiteSpace(requestedCity))
        {
            if (!locations.TryGetProvince(requestedCity, out var province)) return Results.BadRequest(new { message = "Geçerli bir il seçin." });
            var canonicalDistrict = (string?)null;
            if (!string.IsNullOrWhiteSpace(district))
            {
                if (!locations.TryResolve(province.Name, district, out _, out var selectedDistrict)) return Results.BadRequest(new { message = "Seçilen ilçe bu ile bağlı değil." });
                canonicalDistrict = selectedDistrict.Name;
            }
            q = q.Where(x => x.Pitch != null && x.Pitch.City == province.Name);
            if (canonicalDistrict is not null) q = q.Where(x => x.Pitch != null && x.Pitch.District == canonicalDistrict);
        }
    }
    if (date.HasValue) q = q.Where(x => x.MatchDateTime.Date == date.Value.ToDateTime(TimeOnly.MinValue).Date);
    if (!string.IsNullOrWhiteSpace(position)) q = q.Where(x => x.RequestedPosition == position);
    var matches = await q.OrderBy(x => x.MatchDateTime).Select(x => new { x.Id, x.MatchDateTime, x.DurationMinutes, x.TotalPrice, x.MaxPlayers, x.CurrentPlayers, x.Status, Pitch = x.Pitch == null ? null : x.Pitch.Name, x.City, x.District, x.RequestedPosition }).ToListAsync(); return Results.Ok(matches);
}).RequireAuthorization("Player").WithSummary("Varsayılan olarak oyuncunun ilindeki aktif saha maçlarını listeler; allTurkey=true ile Türkiye geneline açılır.");
app.MapGet("/api/matches/{id:int}", async (int id, AppDbContext db) => { var m = await db.Matches.Include(x => x.Pitch).Include(x => x.Creator).SingleOrDefaultAsync(x => x.Id == id); return m is null ? Results.NotFound() : Results.Ok(new { m.Id, m.MatchDateTime, m.DurationMinutes, m.TotalPrice, m.MaxPlayers, m.CurrentPlayers, PerPlayerFee = MatchRules.PerPlayerFee(m.TotalPrice, m.MaxPlayers), Status = m.Status.ToString(), Pitch = m.Pitch?.Name, m.City, m.District, Creator = $"{m.Creator.FirstName} {m.Creator.LastName}" }); }).AllowAnonymous();
app.MapPost("/api/matches", async (CreateMatchDto input, ClaimsPrincipal principal, AppDbContext db) =>
{
    if (!MatchRules.IsValidDuration(input.DurationMinutes) || !MatchRules.IsValidCapacity(input.MaxPlayers) || input.TotalPrice < 0 || input.MatchDateTime <= DateTimeOffset.UtcNow || string.IsNullOrWhiteSpace(input.RequestedPosition)) return Results.BadRequest(new { message = "Tarih, süre, mevki, kapasite veya ücret geçersiz." });
    var pitch = await db.Pitches.SingleOrDefaultAsync(x => x.Id == input.PitchId && x.IsActive); if (pitch is null) return Results.BadRequest(new { message = "Aktif saha bulunamadı." });
    await using var tx = await db.Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable);
    pitch = await LockActivePitchForUpdate(db, input.PitchId); if (pitch is null) return Results.BadRequest(new { message = "Aktif saha bulunamadı." });
    if (await Overlaps(db, input.PitchId, input.MatchDateTime, input.DurationMinutes)) return Results.BadRequest(new { message = "Bu saha ve saat aralığında başka bir maç bulunuyor." });
    var match = new Match { PitchId = pitch.Id, City = pitch.City, District = pitch.District, CreatorId = AuthClaims.UserId(principal), MatchDateTime = input.MatchDateTime, DurationMinutes = input.DurationMinutes, TotalPrice = input.TotalPrice, MaxPlayers = input.MaxPlayers, CurrentPlayers = 1, RequestedPosition = input.RequestedPosition };
    match.Players.Add(new MatchPlayer { UserId = match.CreatorId, Team = Team.TeamA }); db.Matches.Add(match); await db.SaveChangesAsync(); await tx.CommitAsync(); return Results.Created($"/api/matches/{match.Id}", new { match.Id, Status = match.Status.ToString() });
}).RequireAuthorization("Player");

app.MapGet("/api/social/feed", async (string? city, string? district, bool? allTurkey, DateOnly? from, DateOnly? to, string? position, ClaimsPrincipal principal, AppDbContext db, LocationCatalog locations) =>
{
    var viewerId = int.TryParse(principal.FindFirstValue(ClaimTypes.NameIdentifier), out var parsedViewerId) ? parsedViewerId : 0;
    if (from.HasValue && to.HasValue && from.Value > to.Value) return Results.BadRequest(new { message = "Başlangıç tarihi bitiş tarihinden sonra olamaz." });
    var query = db.MatchPosts.AsNoTracking().Where(post =>
        post.Match.Status == MatchStatus.Open && post.Match.CurrentPlayers < post.Match.MaxPlayers && post.Match.MatchDateTime > DateTimeOffset.UtcNow);
    if (allTurkey != true)
    {
        var requestedCity = city;
        if (string.IsNullOrWhiteSpace(requestedCity) && string.IsNullOrWhiteSpace(district))
            requestedCity = await db.PlayerProfiles.Where(x => x.UserId == viewerId).Select(x => x.City).SingleOrDefaultAsync();
        if (!string.IsNullOrWhiteSpace(district) && string.IsNullOrWhiteSpace(requestedCity)) return Results.BadRequest(new { message = "İlçe filtresi için önce il seçin." });
        if (!string.IsNullOrWhiteSpace(requestedCity))
        {
            if (!locations.TryGetProvince(requestedCity, out var province)) return Results.BadRequest(new { message = "Geçerli bir il seçin." });
            var canonicalDistrict = (string?)null;
            if (!string.IsNullOrWhiteSpace(district))
            {
                if (!locations.TryResolve(province.Name, district, out _, out var selectedDistrict)) return Results.BadRequest(new { message = "Seçilen ilçe bu ile bağlı değil." });
                canonicalDistrict = selectedDistrict.Name;
            }
            query = query.Where(post => post.Match.City == province.Name);
            if (canonicalDistrict is not null) query = query.Where(post => post.Match.District == canonicalDistrict);
        }
    }
    if (!string.IsNullOrWhiteSpace(position)) query = query.Where(post => post.Match.RequestedPosition.Contains(position));
    if (from.HasValue) { var start = new DateTimeOffset(from.Value.ToDateTime(TimeOnly.MinValue), TimeSpan.Zero); query = query.Where(post => post.Match.MatchDateTime >= start); }
    if (to.HasValue) { var end = new DateTimeOffset(to.Value.AddDays(1).ToDateTime(TimeOnly.MinValue), TimeSpan.Zero); query = query.Where(post => post.Match.MatchDateTime < end); }
    var feed = await query.OrderBy(post => post.Match.MatchDateTime).Select(post => new
    {
        post.Id, post.Description, ContactPreference = post.ContactPreference.ToString(), post.CreatedAt,
        MatchId = post.MatchId, post.Match.City, post.Match.District, Pitch = post.Match.Pitch == null ? null : post.Match.Pitch.Name,
        post.Match.MatchDateTime, MissingPlayers = post.Match.MaxPlayers - post.Match.CurrentPlayers,
        PerPlayerFee = post.Match.TotalPrice / post.Match.MaxPlayers, post.Match.RequestedPosition,
        Status = post.Match.Status.ToString(), OwnerId = post.Match.CreatorId,
        Owner = post.Match.Creator.FirstName + " " + post.Match.Creator.LastName,
        AvatarUrl = post.Match.Creator.PlayerProfile == null ? null : post.Match.Creator.PlayerProfile.AvatarUrl,
        GoalkeeperStar = post.Match.Creator.PlayerProfile == null ? 1 : post.Match.Creator.PlayerProfile.GoalkeeperStar,
        DefenderStar = post.Match.Creator.PlayerProfile == null ? 1 : post.Match.Creator.PlayerProfile.DefenderStar,
        MidfielderStar = post.Match.Creator.PlayerProfile == null ? 1 : post.Match.Creator.PlayerProfile.MidfielderStar,
        ForwardStar = post.Match.Creator.PlayerProfile == null ? 1 : post.Match.Creator.PlayerProfile.ForwardStar,
        SharedMatches = viewerId == 0 ? 0 : db.MatchPlayers.Count(player => player.UserId == viewerId && player.Match.Status == MatchStatus.Completed && player.Match.Players.Any(other => other.UserId == post.Match.CreatorId)),
        Likes = db.MatchInterests.Count(interest => interest.MatchId == post.MatchId && interest.Type == InterestType.Like),
        Interested = db.MatchInterests.Count(interest => interest.MatchId == post.MatchId && interest.Type == InterestType.Interested),
        LikedByMe = db.MatchInterests.Any(interest => interest.MatchId == post.MatchId && interest.UserId == viewerId && interest.Type == InterestType.Like),
        MarkedInterestedByMe = db.MatchInterests.Any(interest => interest.MatchId == post.MatchId && interest.UserId == viewerId && interest.Type == InterestType.Interested)
    }).ToListAsync();
    return Results.Ok(feed);
}).RequireAuthorization("Player").WithSummary("Oyuncular için sosyal maç ilanlarını gizli iletişim bilgisi içermeden listeler.");

app.MapGet("/api/social/new-players", async (string? city, string? district, bool? allTurkey, ClaimsPrincipal principal, AppDbContext db, LocationCatalog locations) =>
{
    var viewerId = AuthClaims.UserId(principal);
    var cutoff = DateTimeOffset.UtcNow.AddDays(-30);
    var query = db.Users.AsNoTracking().Where(user =>
        user.Id != viewerId && user.IsActive && user.Role == UserRole.Player && user.CreatedAt >= cutoff &&
        (user.PlayerProfile == null || user.PlayerProfile.ShowInCommunity));

    if (allTurkey != true)
    {
        var requestedCity = city;
        if (string.IsNullOrWhiteSpace(requestedCity) && string.IsNullOrWhiteSpace(district))
            requestedCity = await db.PlayerProfiles.Where(profile => profile.UserId == viewerId).Select(profile => profile.City).SingleOrDefaultAsync();
        if (!string.IsNullOrWhiteSpace(district) && string.IsNullOrWhiteSpace(requestedCity))
            return Results.BadRequest(new { message = "İlçe filtresi için önce il seçin." });
        if (!string.IsNullOrWhiteSpace(requestedCity))
        {
            if (!locations.TryGetProvince(requestedCity, out var province)) return Results.BadRequest(new { message = "Geçerli bir il seçin." });
            var canonicalDistrict = (string?)null;
            if (!string.IsNullOrWhiteSpace(district))
            {
                if (!locations.TryResolve(province.Name, district, out _, out var selectedDistrict))
                    return Results.BadRequest(new { message = "Seçilen ilçe bu ile bağlı değil." });
                canonicalDistrict = selectedDistrict.Name;
            }
            query = query.Where(user => user.PlayerProfile != null && user.PlayerProfile.City == province.Name);
            if (canonicalDistrict is not null) query = query.Where(user => user.PlayerProfile!.District == canonicalDistrict);
        }
        else
        {
            // Konumu olmayan ziyaretçiye varsayılan olarak Türkiye geneli üye listesi gösterme.
            query = query.Where(_ => false);
        }
    }

    var players = await query.OrderByDescending(user => user.CreatedAt).Take(24).Select(user => new
    {
        user.Id, user.FirstName, user.LastName, user.CreatedAt,
        AvatarUrl = user.PlayerProfile == null ? null : user.PlayerProfile.AvatarUrl,
        Bio = user.PlayerProfile == null ? null : user.PlayerProfile.Bio,
        City = user.PlayerProfile == null ? null : user.PlayerProfile.City,
        District = user.PlayerProfile == null ? null : user.PlayerProfile.District,
        GoalkeeperStar = user.PlayerProfile == null ? 1 : user.PlayerProfile.GoalkeeperStar,
        DefenderStar = user.PlayerProfile == null ? 1 : user.PlayerProfile.DefenderStar,
        MidfielderStar = user.PlayerProfile == null ? 1 : user.PlayerProfile.MidfielderStar,
        ForwardStar = user.PlayerProfile == null ? 1 : user.PlayerProfile.ForwardStar
    }).ToListAsync();
    return Results.Ok(players);
}).RequireAuthorization("Player").WithSummary("Son 30 günde kaydolan, toplulukta görünmeyi seçen aktif oyuncuları konuma göre listeler.");

app.MapPost("/api/social/posts", async (SocialPostDto input, ClaimsPrincipal principal, AppDbContext db, LocationCatalog locations) =>
{
    if (string.IsNullOrWhiteSpace(input.Description) || input.Description.Length > 500 || string.IsNullOrWhiteSpace(input.City) || string.IsNullOrWhiteSpace(input.District) || string.IsNullOrWhiteSpace(input.Positions) || input.Positions.Length > 160 || input.MissingPlayers is < 1 or > 29 || input.PerPlayerFee < 0 || input.MatchDateTime <= DateTimeOffset.UtcNow || input.DurationMinutes is < 30 or > 180 || !Enum.IsDefined(input.ContactPreference))
        return Results.BadRequest(new { message = "İlan bilgilerini kontrol edin. Açıklama 500, mevki listesi 160 karakteri geçemez." });
    var pitch = input.PitchId.HasValue ? await db.Pitches.SingleOrDefaultAsync(x => x.Id == input.PitchId && x.IsActive) : null;
    if (input.PitchId.HasValue && pitch is null) return Results.BadRequest(new { message = "Aktif saha bulunamadı." });
    ProvinceLocation? selectedProvince = null;
    DistrictLocation? selectedDistrict = null;
    if (pitch is null)
    {
        if (!locations.TryResolve(input.City, input.District, out var resolvedProvince, out var resolvedDistrict))
            return Results.BadRequest(new { message = "İl ve ilçe Türkiye konum kataloğundan seçilmelidir." });
        selectedProvince = resolvedProvince;
        selectedDistrict = resolvedDistrict;
    }
    var userId = AuthClaims.UserId(principal);
    await using var transaction = await db.Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable);
    if (pitch is not null && await Overlaps(db, pitch.Id, input.MatchDateTime, input.DurationMinutes))
        return Results.BadRequest(new { message = "Bu saha ve saat aralığında başka bir maç bulunuyor." });
    var match = new Match
    {
        PitchId = pitch?.Id, City = pitch?.City ?? selectedProvince!.Name, District = pitch?.District ?? selectedDistrict!.Name,
        CreatorId = userId, MatchDateTime = input.MatchDateTime, DurationMinutes = input.DurationMinutes,
        MaxPlayers = input.MissingPlayers + 1, CurrentPlayers = 1, TotalPrice = input.PerPlayerFee * (input.MissingPlayers + 1),
        RequestedPosition = input.Positions.Trim()
    };
    match.Players.Add(new MatchPlayer { UserId = userId, Team = Team.TeamA });
    match.Post = new MatchPost { Description = input.Description.Trim(), ContactPreference = input.ContactPreference };
    db.Matches.Add(match);
    await db.SaveChangesAsync();
    await transaction.CommitAsync();
    return Results.Created($"/api/social/feed/{match.Post.Id}", new { match.Post.Id, MatchId = match.Id });
}).RequireAuthorization("Player");

app.MapPut("/api/social/posts/{postId:int}/interests/{type}", async (int postId, string type, ClaimsPrincipal principal, AppDbContext db) =>
{
    if (!Enum.TryParse<InterestType>(type, true, out var interestType)) return Results.BadRequest(new { message = "İlgi türü Like veya Interested olmalı." });
    var post = await db.MatchPosts.Include(x => x.Match).SingleOrDefaultAsync(x => x.Id == postId && x.Match.Status == MatchStatus.Open);
    if (post is null) return Results.NotFound();
    var userId = AuthClaims.UserId(principal);
    if (post.Match.CreatorId == userId) return Results.BadRequest(new { message = "Kendi ilanınıza ilgi belirtemezsiniz." });
    var existing = await db.MatchInterests.SingleOrDefaultAsync(x => x.MatchId == post.MatchId && x.UserId == userId && x.Type == interestType);
    if (existing is null) db.MatchInterests.Add(new MatchInterest { MatchId = post.MatchId, UserId = userId, Type = interestType }); else db.MatchInterests.Remove(existing);
    await db.SaveChangesAsync();
    return Results.Ok(new { Active = existing is null });
}).RequireAuthorization("Player");
app.MapGet("/api/social/players", async (string? search, ClaimsPrincipal principal, AppDbContext db) =>
{
    var userId = AuthClaims.UserId(principal);
    var players = db.Users.AsNoTracking().Where(user => user.Role == UserRole.Player && user.IsActive && user.Id != userId);
    if (!string.IsNullOrWhiteSpace(search)) players = players.Where(user => user.FirstName.Contains(search) || user.LastName.Contains(search));
    return Results.Ok(await players.OrderBy(user => user.FirstName).Take(30).Select(user => new
    {
        user.Id, user.FirstName, user.LastName,
        AvatarUrl = user.PlayerProfile == null ? null : user.PlayerProfile.AvatarUrl,
        SharedMatches = db.MatchPlayers.Count(player => player.UserId == userId && player.Match.Status == MatchStatus.Completed && player.Match.Players.Any(other => other.UserId == user.Id))
    }).ToListAsync());
}).RequireAuthorization("Player");
app.MapPost("/api/social/matches/{matchId:int}/invitations", async (int matchId, InvitePlayerDto input, ClaimsPrincipal principal, AppDbContext db) =>
{
    var inviterId = AuthClaims.UserId(principal);
    var match = await db.Matches.SingleOrDefaultAsync(item => item.Id == matchId && item.Status == MatchStatus.Open && item.CurrentPlayers < item.MaxPlayers);
    if (match is null) return Results.BadRequest(new { message = "Maç açık değil veya kadro dolu." });
    if (input.PlayerId == inviterId || !await db.MatchPlayers.AnyAsync(item => item.MatchId == matchId && item.UserId == inviterId))
        return Results.Forbid();
    if (!await db.Users.AnyAsync(user => user.Id == input.PlayerId && user.Role == UserRole.Player && user.IsActive)) return Results.NotFound();
    if (await db.MatchPlayers.AnyAsync(item => item.MatchId == matchId && item.UserId == input.PlayerId))
        return Results.Conflict(new { message = "Bu oyuncu zaten maç kadrosunda." });
    if (await db.PlayerInvitations.AnyAsync(invitation => invitation.MatchId == matchId && invitation.InviteeId == input.PlayerId))
        return Results.Conflict(new { message = "Bu oyuncuya bu maç için zaten davet gönderilmiş." });
    var invitation = new PlayerInvitation { MatchId = matchId, InviterId = inviterId, InviteeId = input.PlayerId };
    db.PlayerInvitations.Add(invitation);
    await db.SaveChangesAsync();
    return Results.Created($"/api/social/invitations/{invitation.Id}", new { invitation.Id, Status = invitation.Status.ToString() });
}).RequireAuthorization("Player");
app.MapGet("/api/social/invitations", async (ClaimsPrincipal principal, AppDbContext db) =>
{
    var userId = AuthClaims.UserId(principal);
    return Results.Ok(await db.PlayerInvitations.Where(item => item.InviteeId == userId)
        .Select(item => new { item.Id, item.MatchId, item.InviterId, item.InviteeId, Status = item.Status.ToString(), item.CreatedAt, item.Match.City, item.Match.District, item.Match.MatchDateTime, Inviter = item.Inviter.FirstName + " " + item.Inviter.LastName })
        .OrderByDescending(item => item.CreatedAt).ToListAsync());
}).RequireAuthorization("Player");
app.MapPost("/api/social/invitations/{id:int}/decision", async (int id, InvitationDecisionDto input, ClaimsPrincipal principal, AppDbContext db) =>
{
    var userId = AuthClaims.UserId(principal);
    var matchId = await db.PlayerInvitations.AsNoTracking().Where(item => item.Id == id && item.InviteeId == userId && item.Status == RequestStatus.Pending).Select(item => (int?)item.MatchId).SingleOrDefaultAsync();
    if (matchId is null) return Results.NotFound();
    await using var transaction = await db.Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable);
    var match = await LockMatchForUpdate(db, matchId.Value);
    if (match is null) return Results.NotFound();
    var invite = await db.PlayerInvitations.SingleOrDefaultAsync(item => item.Id == id && item.MatchId == match.Id && item.InviteeId == userId && item.Status == RequestStatus.Pending);
    if (invite is null) return Results.NotFound();
    if (!input.Accept) invite.Status = RequestStatus.Rejected;
    else
    {
        if (!MatchRules.CanApprove(match.CurrentPlayers, match.MaxPlayers) || match.Status != MatchStatus.Open)
            return Results.BadRequest(new { message = "Maç kadrosu dolmuş veya kapanmış." });
        if (await db.MatchPlayers.AnyAsync(item => item.MatchId == invite.MatchId && item.UserId == userId))
            return Results.Conflict(new { message = "Oyuncu zaten maç kadrosunda." });
        invite.Status = RequestStatus.Approved;
        match.CurrentPlayers++;
        match.Players.Add(new MatchPlayer { MatchId = invite.MatchId, UserId = userId, Team = match.CurrentPlayers % 2 == 0 ? Team.TeamA : Team.TeamB });
        var pendingRequest = await db.MatchRequests.SingleOrDefaultAsync(item => item.MatchId == invite.MatchId && item.UserId == userId && item.Status == RequestStatus.Pending);
        if (pendingRequest is not null) pendingRequest.Status = RequestStatus.Approved;
        if (match.CurrentPlayers >= match.MaxPlayers) match.Status = MatchStatus.Full;
    }
    await db.SaveChangesAsync();
    await transaction.CommitAsync();
    return Results.Ok(new { Status = invite.Status.ToString() });
}).RequireAuthorization("Player");
app.MapGet("/api/social/posts/{postId:int}/contact", async (int postId, ClaimsPrincipal principal, AppDbContext db) =>
{
    var userId = AuthClaims.UserId(principal);
    var post = await db.MatchPosts.Include(item => item.Match).ThenInclude(match => match.Creator).ThenInclude(user => user.PlayerProfile).SingleOrDefaultAsync(item => item.Id == postId);
    if (post is null) return Results.NotFound();
    var allowed = post.Match.CreatorId == userId || await db.MatchPlayers.AnyAsync(item => item.MatchId == post.MatchId && item.UserId == userId);
    if (!allowed || post.ContactPreference != ContactPreference.ShareEmailWithApprovedPlayers || post.Match.Creator.PlayerProfile?.AllowEmailSharing != true)
        return Results.Forbid();
    return Results.Ok(new { Email = post.Match.Creator.Email });
}).RequireAuthorization("Player");
app.MapPost("/api/matches/{id:int}/requests", async (int id, RequestDto input, ClaimsPrincipal principal, AppDbContext db) =>
{
    var uid = AuthClaims.UserId(principal); var match = await db.Matches.SingleOrDefaultAsync(x => x.Id == id && x.Status == MatchStatus.Open && x.CurrentPlayers < x.MaxPlayers); if (match is null) return Results.BadRequest(new { message = "Maç açık değil veya kapasitesi dolu." });
    if (match.CreatorId == uid || await db.MatchPlayers.AnyAsync(x => x.MatchId == id && x.UserId == uid) || await db.MatchRequests.AnyAsync(x => x.MatchId == id && x.UserId == uid)) return Results.Conflict(new { message = "Bu maça zaten katıldınız veya isteğiniz mevcut." });
    var req = new MatchRequest { MatchId = id, UserId = uid, RequestedPosition = input.RequestedPosition, Message = input.Message }; db.MatchRequests.Add(req); await db.SaveChangesAsync(); return Results.Created($"/api/matches/{id}/requests", new { req.Id, req.MatchId, Status = req.Status.ToString() });
}).RequireAuthorization("Player");
app.MapGet("/api/matches/{id:int}/requests", async (int id, ClaimsPrincipal principal, AppDbContext db) => { var owned = await db.Matches.AnyAsync(x => x.Id == id && x.CreatorId == AuthClaims.UserId(principal)); return owned ? Results.Ok(await db.MatchRequests.Where(x => x.MatchId == id).Include(x => x.User).Select(x => new { x.Id, x.RequestedPosition, x.Message, Status = x.Status.ToString(), x.CreatedAt, User = $"{x.User.FirstName} {x.User.LastName}" }).ToListAsync()) : Results.Forbid(); }).RequireAuthorization("Player");
app.MapPost("/api/matches/{matchId:int}/requests/{requestId:int}/decision", async (int matchId, int requestId, DecisionDto input, ClaimsPrincipal principal, AppDbContext db) =>
{
    var ownerId = await db.Matches.AsNoTracking().Where(item => item.Id == matchId).Select(item => (int?)item.CreatorId).SingleOrDefaultAsync();
    if (ownerId is null) return Results.NotFound();
    if (ownerId != AuthClaims.UserId(principal)) return Results.Forbid();
    await using var tx = await db.Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable);
    var match = await LockMatchForUpdate(db, matchId); if (match is null) return Results.NotFound();
    var request = await db.MatchRequests.SingleOrDefaultAsync(x => x.Id == requestId && x.MatchId == matchId && x.Status == RequestStatus.Pending); if (request is null) return Results.NotFound();
    if (!input.Approve) request.Status = RequestStatus.Rejected;
    else { if (!MatchRules.CanApprove(match.CurrentPlayers, match.MaxPlayers) || match.Status != MatchStatus.Open) return Results.BadRequest(new { message = "Maç kapasitesi dolu." }); request.Status = RequestStatus.Approved; match.CurrentPlayers++; match.Players.Add(new MatchPlayer { UserId = request.UserId, Team = match.Players.Count % 2 == 0 ? Team.TeamA : Team.TeamB }); if (match.CurrentPlayers >= match.MaxPlayers) match.Status = MatchStatus.Full; }
    await db.SaveChangesAsync(); await tx.CommitAsync(); return Results.Ok(new { request.Status, match.CurrentPlayers, MatchStatus = match.Status.ToString() });
}).RequireAuthorization("Player");

app.MapGet("/api/me/requests", async (ClaimsPrincipal principal, AppDbContext db) => Results.Ok(await db.MatchRequests.Where(x => x.UserId == AuthClaims.UserId(principal)).Include(x => x.Match).ThenInclude(x => x.Pitch).Select(x => new { x.Id, x.RequestedPosition, Status = x.Status.ToString(), x.CreatedAt, MatchId = x.MatchId, x.Match.MatchDateTime, Pitch = x.Match.Pitch == null ? null : x.Match.Pitch.Name }).ToListAsync())).RequireAuthorization("Player");
app.MapGet("/api/me/matches", async (ClaimsPrincipal principal, AppDbContext db) => Results.Ok(await db.Matches.Where(x => x.CreatorId == AuthClaims.UserId(principal)).Include(x => x.Pitch).Select(x => new { x.Id, x.MatchDateTime, x.DurationMinutes, x.MaxPlayers, x.CurrentPlayers, Status = x.Status.ToString(), Pitch = x.Pitch == null ? null : x.Pitch.Name }).OrderByDescending(x => x.MatchDateTime).ToListAsync())).RequireAuthorization("Player");
app.MapPost("/api/matches/{id:int}/status", async (int id, MatchStatusDto input, ClaimsPrincipal principal, AppDbContext db) =>
{
    if (!Enum.TryParse<MatchStatus>(input.Status, true, out var requestedStatus) || requestedStatus is not (MatchStatus.Completed or MatchStatus.Cancelled))
        return Results.BadRequest(new { message = "Maç yalnızca tamamlanabilir veya iptal edilebilir." });

    await using var transaction = await db.Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable);
    var match = await db.Matches.SingleOrDefaultAsync(x => x.Id == id);
    if (match is null) return Results.NotFound();
    if (match.CreatorId != AuthClaims.UserId(principal)) return Results.Forbid();

    var allowed = requestedStatus == MatchStatus.Cancelled
        ? MatchRules.CanCancel(match.Status)
        : MatchRules.CanComplete(match.Status, match.MatchDateTime, match.DurationMinutes, DateTimeOffset.UtcNow);
    if (!allowed)
        return Results.BadRequest(new { message = requestedStatus == MatchStatus.Completed
            ? "Maç süresi bitmeden tamamlanamaz veya maç zaten kapatılmıştır."
            : "Tamamlanmış veya iptal edilmiş maç yeniden iptal edilemez." });

    match.Status = requestedStatus;
    var pendingRequests = await db.MatchRequests
        .Where(x => x.MatchId == id && x.Status == RequestStatus.Pending)
        .ToListAsync();
    foreach (var request in pendingRequests) request.Status = RequestStatus.Rejected;
    db.AuditLogs.Add(new AuditLog
    {
        ActorId = match.CreatorId,
        Action = requestedStatus == MatchStatus.Completed ? "MatchCompleted" : "MatchCancelled",
        EntityType = "Match",
        EntityId = id.ToString()
    });
    await db.SaveChangesAsync();
    await transaction.CommitAsync();
    return Results.Ok(new { Status = match.Status.ToString() });
}).RequireAuthorization("Player").WithSummary("Kurucu maçı tamamlar veya iptal eder.");
app.MapGet("/api/me/upcoming", async (ClaimsPrincipal principal, AppDbContext db) =>
{
    var userId = AuthClaims.UserId(principal);
    var now = DateTimeOffset.UtcNow;
    return Results.Ok(await db.MatchPlayers.AsNoTracking()
        .Where(x => x.UserId == userId && x.Match.MatchDateTime > now &&
            (x.Match.Status == MatchStatus.Open || x.Match.Status == MatchStatus.Full))
        .OrderBy(x => x.Match.MatchDateTime)
        .Select(x => new { x.MatchId, x.Match.MatchDateTime, Pitch = x.Match.Pitch == null ? null : x.Match.Pitch.Name })
        .ToListAsync());
}).RequireAuthorization("Player").WithSummary("Oyuncunun kadrosunda olduğu yaklaşan maçları getirir.");

app.MapGet("/api/me/history", async (ClaimsPrincipal principal, AppDbContext db) =>
{
    var uid = AuthClaims.UserId(principal); var completed = await db.MatchPlayers.Where(x => x.UserId == uid && x.Match.Status == MatchStatus.Completed).Select(x => new { x.MatchId, x.Match.MatchDateTime, Pitch = x.Match.Pitch == null ? null : x.Match.Pitch.Name }).OrderByDescending(x => x.MatchDateTime).ToListAsync();
    var teammates = await db.MatchPlayers.Where(x => x.UserId != uid && x.Match.Status == MatchStatus.Completed && x.Match.Players.Any(p => p.UserId == uid)).GroupBy(x => new { x.UserId, x.User.FirstName, x.User.LastName }).Select(g => new { g.Key.UserId, Name = g.Key.FirstName + " " + g.Key.LastName, MatchesTogether = g.Count() }).OrderByDescending(x => x.MatchesTogether).ToListAsync(); return Results.Ok(new { Matches = completed, Teammates = teammates });
}).RequireAuthorization("Player");

app.MapGet("/api/manager/pitches", async (ClaimsPrincipal principal, AppDbContext db) => Results.Ok(await db.Pitches.Where(x => x.ManagerId == AuthClaims.UserId(principal)).Select(x => new { x.Id, x.Name, x.City, x.District, x.Address, x.PricePerHour, x.HasParking, x.HasShower, x.IsActive }).ToListAsync())).RequireAuthorization("Manager");
app.MapGet("/api/manager/pitches/{id:int}/matches", async (int id, ClaimsPrincipal principal, AppDbContext db) => { var owns = await db.Pitches.AnyAsync(x => x.Id == id && x.ManagerId == AuthClaims.UserId(principal)); if (!owns) return Results.Forbid(); return Results.Ok(await db.Matches.Where(x => x.PitchId == id && x.Status != MatchStatus.Cancelled).OrderBy(x => x.MatchDateTime).Select(x => new { x.Id, x.MatchDateTime, x.DurationMinutes, x.TotalPrice, x.CurrentPlayers, x.MaxPlayers, Status = x.Status.ToString(), Creator = x.Creator.FirstName + " " + x.Creator.LastName, Pitch = x.Pitch == null ? null : x.Pitch.Name }).ToListAsync()); }).RequireAuthorization("Manager");
app.MapGet("/api/manager/reports", async (DateOnly from, DateOnly to, ClaimsPrincipal principal, AppDbContext db) => { var uid = AuthClaims.UserId(principal); var begin = new DateTimeOffset(from.ToDateTime(TimeOnly.MinValue), TimeSpan.Zero); var end = new DateTimeOffset(to.AddDays(1).ToDateTime(TimeOnly.MinValue), TimeSpan.Zero); return Results.Ok(await db.Matches.Where(x => x.Pitch != null && x.Pitch.ManagerId == uid && x.MatchDateTime >= begin && x.MatchDateTime < end && x.Status != MatchStatus.Cancelled).GroupBy(x => 1).Select(g => new { MatchCount = g.Count(), ExpectedRevenue = g.Sum(x => x.TotalPrice) }).SingleOrDefaultAsync() ?? new { MatchCount = 0, ExpectedRevenue = 0m }); }).RequireAuthorization("Manager");

app.MapGet("/api/admin/stats", async (AppDbContext db) => Results.Ok(new { Users = await db.Users.CountAsync(), ActiveUsers = await db.Users.CountAsync(x => x.IsActive), Pitches = await db.Pitches.CountAsync(), PendingPitches = await db.Pitches.CountAsync(x => !x.IsActive), Matches = await db.Matches.CountAsync() })).RequireAuthorization("Admin");
app.MapGet("/api/admin/users", async (string? search, AppDbContext db) => { var q = db.Users.AsNoTracking(); if (!string.IsNullOrWhiteSpace(search)) q = q.Where(x => x.Email.Contains(search) || x.FirstName.Contains(search) || x.LastName.Contains(search)); return Results.Ok(await q.OrderBy(x => x.Id).Select(x => new { x.Id, x.FirstName, x.LastName, x.Email, Role = x.Role.ToString(), x.IsActive, x.CreatedAt }).ToListAsync()); }).RequireAuthorization("Admin");
app.MapPut("/api/admin/users/{id:int}/active", async (int id, ActiveDto input, ClaimsPrincipal principal, AppDbContext db) => { var user = await db.Users.SingleOrDefaultAsync(x => x.Id == id); if (user is null) return Results.NotFound(); if (id == AuthClaims.UserId(principal) && !input.IsActive) return Results.BadRequest(new { message = "Kendi hesabınızı devre dışı bırakamazsınız." }); user.IsActive = input.IsActive; await db.SaveChangesAsync(); await Audit(db, AuthClaims.UserId(principal), input.IsActive ? "UserActivated" : "UserDeactivated", "User", id.ToString()); return Results.NoContent(); }).RequireAuthorization("Admin");
app.MapPost("/api/admin/pitches/{id:int}/approve", async (int id, ClaimsPrincipal principal, AppDbContext db) => { var pitch = await db.Pitches.SingleOrDefaultAsync(x => x.Id == id); if (pitch is null) return Results.NotFound(); pitch.IsActive = true; await db.SaveChangesAsync(); await Audit(db, AuthClaims.UserId(principal), "PitchApproved", "Pitch", id.ToString()); return Results.NoContent(); }).RequireAuthorization("Admin");
app.MapGet("/api/admin/pitches/pending", async (AppDbContext db) => Results.Ok(await db.Pitches.Where(x => !x.IsActive).Include(x => x.Manager).Select(x => new { x.Id, x.Name, x.City, x.District, Manager = x.Manager.FirstName + " " + x.Manager.LastName, x.PricePerHour }).ToListAsync())).RequireAuthorization("Admin");
app.MapGet("/api/admin/audit", async (int? take, AppDbContext db) => Results.Ok(await db.AuditLogs.OrderByDescending(x => x.CreatedAt).Take(Math.Clamp(take ?? 100, 1, 500)).ToListAsync())).RequireAuthorization("Admin");
app.Run();


static bool ValidEmail(string email) => new System.ComponentModel.DataAnnotations.EmailAddressAttribute().IsValid(email);
static Task<Pitch?> LockActivePitchForUpdate(AppDbContext db, int pitchId) => db.Database.IsSqlServer()
    ? db.Pitches.FromSqlInterpolated($"SELECT * FROM [Pitches] WITH (UPDLOCK, HOLDLOCK) WHERE [Id] = {pitchId} AND [IsActive] = 1").SingleOrDefaultAsync()
    : db.Pitches.SingleOrDefaultAsync(pitch => pitch.Id == pitchId && pitch.IsActive);
static Task<Match?> LockMatchForUpdate(AppDbContext db, int matchId) => db.Database.IsSqlServer()
    ? db.Matches.FromSqlInterpolated($"SELECT * FROM [Matches] WITH (UPDLOCK, HOLDLOCK) WHERE [Id] = {matchId}").SingleOrDefaultAsync()
    : db.Matches.SingleOrDefaultAsync(match => match.Id == matchId);
static Task<bool> Overlaps(AppDbContext db, int pitchId, DateTimeOffset starts, int duration) { var ends = starts.AddMinutes(duration); return db.Matches.AnyAsync(x => x.PitchId == pitchId && x.Status != MatchStatus.Cancelled && x.MatchDateTime < ends && x.MatchDateTime.AddMinutes(x.DurationMinutes) > starts); }
static Task Audit(AppDbContext db, int actor, string action, string type, string id) { db.AuditLogs.Add(new AuditLog { ActorId = actor, Action = action, EntityType = type, EntityId = id }); return db.SaveChangesAsync(); }

public sealed record RegisterDto(string FirstName, string LastName, string Email, string Password, UserRole Role = UserRole.Player, string? City = null, string? District = null);
public sealed record LoginDto(string Email, string Password);
public sealed record ProfileDto(string? AvatarUrl, string? Bio, int GoalkeeperStar, int DefenderStar, int MidfielderStar, int ForwardStar, bool AllowEmailSharing = false, string? City = null, string? District = null, bool? ShowInCommunity = null);
public sealed record PitchDto(string Name, string City, string District, string Address, decimal PricePerHour, bool HasParking, bool HasShower);
public sealed record CreateMatchDto(int PitchId, DateTimeOffset MatchDateTime, int DurationMinutes, decimal TotalPrice, int MaxPlayers, string RequestedPosition);
public sealed record RequestDto(string RequestedPosition, string? Message);
public sealed record DecisionDto(bool Approve);
public sealed record ActiveDto(bool IsActive);
public sealed record MatchStatusDto(string Status);
public sealed record SocialPostDto(string Description, string City, string District, int? PitchId, DateTimeOffset MatchDateTime, int MissingPlayers, string Positions, decimal PerPlayerFee, ContactPreference ContactPreference, int DurationMinutes = 60);
public sealed record InvitePlayerDto(int PlayerId);
public sealed record InvitationDecisionDto(bool Accept);

public static class AuthClaims { public static int UserId(ClaimsPrincipal p) => int.Parse(p.FindFirstValue(ClaimTypes.NameIdentifier) ?? throw new UnauthorizedAccessException()); }

public partial class Program { }
