using KadroGol.Api;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.DependencyInjection;
using System.Net.Http.Json;
using Xunit;

namespace KadroGol.Tests;

internal sealed class TestMailbox : IVerificationMail
{
    public string Code { get; private set; } = "";
    public Task SendAsync(string email, string code, CancellationToken cancellationToken)
    {
        Code = code;
        return Task.CompletedTask;
    }

    public static async Task<string> RequestAsync(HttpClient client, IServiceProvider services, string email)
    {
        using var sent = await client.PostAsJsonAsync("/api/auth/verification-code", new { email });
        sent.EnsureSuccessStatusCode();
        return ((TestMailbox)services.GetRequiredService<IVerificationMail>()).Code;
    }
}

public sealed class RegistrationCodeTests
{
    private sealed class Clock : TimeProvider
    {
        public DateTimeOffset Now { get; set; } = DateTimeOffset.UtcNow;
        public override DateTimeOffset GetUtcNow() => Now;
    }

    [Fact]
    public async Task CodesAreBoundToRecipientExpireAndCannotBeReplayed()
    {
        var clock = new Clock();
        using var cache = new MemoryCache(new MemoryCacheOptions());
        var mail = new TestMailbox();
        var codes = new RegistrationCodes(cache, clock, mail);
        const string email = "player@example.test";
        Assert.True(await codes.SendAsync(email, default));
        Assert.False(await codes.SendAsync(email, default));
        Assert.False(codes.Consume("other@example.test", mail.Code));
        Assert.True(codes.Consume(email, mail.Code));
        Assert.False(codes.Consume(email, mail.Code));
        clock.Now = clock.Now.AddMinutes(1);
        Assert.True(await codes.SendAsync(email, default));
        clock.Now = clock.Now.AddMinutes(10);
        Assert.False(codes.Consume(email, mail.Code));
        Assert.True(await codes.SendAsync(email, default));
        var wrong = mail.Code == "123456" ? "654321" : "123456";
        for (var i = 0; i < 5; i++) Assert.False(codes.Consume(email, wrong));
        Assert.False(codes.Consume(email, mail.Code));
    }

    [Theory]
    [InlineData("Player")]
    [InlineData("Manager")]
    public async Task DisabledVerificationAllowsDirectRegistrationWithoutMail(string role)
    {
        await using var factory = new ApiTestFactory();
        await using var host = factory.WithWebHostBuilder(builder => builder.UseSetting("Mail:RequireVerification", "false"));
        using var client = host.CreateClient();
        var options = await client.GetFromJsonAsync<RegistrationOptions>("/api/auth/registration-options");
        Assert.False(options!.RequireVerification);
        const string email = "signup@example.test";
        using var send = await client.PostAsJsonAsync("/api/auth/verification-code", new { email });
        Assert.Equal(System.Net.HttpStatusCode.NotFound, send.StatusCode);
        using var result = await client.PostAsJsonAsync("/api/auth/register", new {
            firstName = "Test", lastName = "User", email, password = "only-for-test", role
        });
        Assert.Equal(System.Net.HttpStatusCode.Created, result.StatusCode);
        Assert.Empty(Assert.IsType<TestMailbox>(host.Services.GetRequiredService<IVerificationMail>()).Code);
    }

    [Fact]
    public async Task RegistrationRequiresAnIssuedCode()
    {
        await using var factory = new ApiTestFactory();
        using var client = factory.CreateClient();
        using var result = await client.PostAsJsonAsync("/api/auth/register", new {
            firstName = "Test", lastName = "User", email = "player@example.test",
            password = "only-for-test", verificationCode = "123456"
        });
        Assert.Equal(System.Net.HttpStatusCode.BadRequest, result.StatusCode);
    }
}
