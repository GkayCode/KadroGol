using KadroGol.Api;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using System.Security.Cryptography;

var builder = WebApplication.CreateBuilder(new WebApplicationOptions { EnvironmentName = "Testing" });
builder.WebHost.UseUrls("http://127.0.0.1:5189");
builder.Configuration["Jwt:Key"] = Convert.ToHexString(RandomNumberGenerator.GetBytes(48));
builder.Configuration["AllowedOrigins:0"] = "http://localhost:5190";
builder.Configuration["Jwt:Issuer"] = "KadroGol.E2E";
builder.Configuration["Jwt:Audience"] = "KadroGol.BrowserTests";
builder.Services.AddDbContext<AppDbContext>(options => options
    .UseInMemoryDatabase("BrowserTests")
    .ConfigureWarnings(w => w.Ignore(InMemoryEventId.TransactionIgnoredWarning)));

var mailbox = new BrowserMailbox();
builder.Services.AddSingleton<IVerificationMail>(mailbox);
var app = await ApiHost.BuildAsync(builder);
app.MapGet("/test/mail", (string email) => mailbox.Messages.TryGetValue(email, out var code)
    ? Results.Text(code) : Results.NotFound());
await using (var scope = app.Services.CreateAsyncScope())
{
    var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
    var hasher = scope.ServiceProvider.GetRequiredService<IPasswordHasher<User>>();
    foreach (var role in new[] { UserRole.Player, UserRole.Manager, UserRole.Admin })
    {
        var prefix = $"E2E_{role.ToString().ToUpperInvariant()}";
        var account = new User
        {
            FirstName = "Deneme", LastName = role.ToString(), Role = role, PasswordHash = "",
            Email = Required(prefix + "_EMAIL"),
            PlayerProfile = role == UserRole.Player ? new PlayerProfile() : null
        };
        account.PasswordHash = hasher.HashPassword(account, Required(prefix + "_PASSWORD"));
        db.Users.Add(account);
    }
    await db.SaveChangesAsync();
}
await app.RunAsync();

static string Required(string key) =>
    Environment.GetEnvironmentVariable(key) ?? throw new InvalidOperationException($"Eksik test değişkeni {key}");

internal sealed class BrowserMailbox : IVerificationMail
{
    public System.Collections.Concurrent.ConcurrentDictionary<string, string> Messages { get; } = new();
    public Task SendAsync(string email, string code, CancellationToken cancellationToken)
    {
        Messages[email] = code;
        return Task.CompletedTask;
    }
}
