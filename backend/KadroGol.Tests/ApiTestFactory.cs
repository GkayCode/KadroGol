using KadroGol.Api;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace KadroGol.Tests;

public sealed class ApiTestFactory : WebApplicationFactory<Program>
{
    private readonly string databaseName = $"KadroGolTests-{Guid.NewGuid():N}";

    static ApiTestFactory()
    {
        Environment.SetEnvironmentVariable("ASPNETCORE_ENVIRONMENT", "Testing");
        Environment.SetEnvironmentVariable("Jwt__Key", "This-is-a-test-only-secret-key-that-is-at-least-32-bytes-long");
        Environment.SetEnvironmentVariable("Jwt__Issuer", "KadroGol.Tests");
        Environment.SetEnvironmentVariable("Jwt__Audience", "KadroGol.Tests.Web");
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");
        builder.ConfigureServices(services => services.AddSingleton<IVerificationMail, TestMailbox>());
        builder.ConfigureAppConfiguration((_, configuration) => configuration.AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Jwt:Key"] = "This-is-a-test-only-secret-key-that-is-at-least-32-bytes-long",
            ["Jwt:Issuer"] = "KadroGol.Tests",
            ["Jwt:Audience"] = "KadroGol.Tests.Web",
            ["AllowedOrigins:0"] = "http://localhost:5173"
        }));
        builder.ConfigureTestServices(services =>
        {
            services.RemoveAll<AppDbContext>();
            services.RemoveAll<DbContextOptions<AppDbContext>>();
            var options = new DbContextOptionsBuilder<AppDbContext>()
                .UseInMemoryDatabase(databaseName)
                .ConfigureWarnings(warnings => warnings.Ignore(InMemoryEventId.TransactionIgnoredWarning))
                .Options;
            services.AddSingleton(options);
            services.AddScoped(serviceProvider => new AppDbContext(serviceProvider.GetRequiredService<DbContextOptions<AppDbContext>>()));
        });
    }

    public async Task EnsureDatabaseCreatedAsync()
    {
        _ = CreateClient();
        await using var scope = Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        await db.Database.EnsureCreatedAsync();
    }
}
