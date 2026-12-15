using KadroTamam.Api;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace KadroTamam.Tests;

public sealed class SqlServerApiTestFactory : WebApplicationFactory<Program>
{
    private readonly string databaseName = $"KadroTamam_Integration_{Guid.NewGuid():N}";
    private readonly string connectionString;

    static SqlServerApiTestFactory()
    {
        Environment.SetEnvironmentVariable("ASPNETCORE_ENVIRONMENT", "Testing");
        Environment.SetEnvironmentVariable("Jwt__Key", "This-is-a-test-only-secret-key-that-is-at-least-32-bytes-long");
        Environment.SetEnvironmentVariable("Jwt__Issuer", "KadroTamam.Tests");
        Environment.SetEnvironmentVariable("Jwt__Audience", "KadroTamam.Tests.Web");
    }

    public SqlServerApiTestFactory(string connectionString)
    {
        var builder = new SqlConnectionStringBuilder(connectionString) { InitialCatalog = databaseName, ConnectTimeout = 30 };
        this.connectionString = builder.ConnectionString;
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");
        builder.ConfigureAppConfiguration((_, configuration) => configuration.AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["ConnectionStrings:Default"] = connectionString,
            ["Jwt:Key"] = "This-is-a-test-only-secret-key-that-is-at-least-32-bytes-long",
            ["Jwt:Issuer"] = "KadroTamam.Tests",
            ["Jwt:Audience"] = "KadroTamam.Tests.Web",
            ["AllowedOrigins:0"] = "http://localhost:5173"
        }));
    }

    public async Task ApplyMigrationsAsync()
    {
        _ = CreateClient();
        await using var scope = Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        await db.Database.MigrateAsync();
    }

    public override async ValueTask DisposeAsync()
    {
        await base.DisposeAsync();
        SqlConnection.ClearAllPools();
        var builder = new SqlConnectionStringBuilder(connectionString) { InitialCatalog = "master" };
        await using var connection = new SqlConnection(builder.ConnectionString);
        await connection.OpenAsync();
        await using var command = connection.CreateCommand();
        command.CommandText = $"IF DB_ID(@databaseName) IS NOT NULL BEGIN ALTER DATABASE [{databaseName}] SET SINGLE_USER WITH ROLLBACK IMMEDIATE; DROP DATABASE [{databaseName}]; END";
        command.Parameters.AddWithValue("@databaseName", databaseName);
        await command.ExecuteNonQueryAsync();
    }
}
