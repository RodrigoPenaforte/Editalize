using System.Net;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text.Json;
using Editalize.Api.Accounts;
using Editalize.Modules.Audit.Infrastructure.Persistence;
using Editalize.Modules.Identity.Domain;
using Editalize.Modules.Identity.Infrastructure.Persistence;
using Editalize.Modules.Subscription.Application;
using Editalize.Modules.Subscription.Domain;
using Editalize.Modules.Subscription.Infrastructure.Persistence;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Routing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Editalize.Api.Tests;

[Collection("database")]
public class AdministrationTests
{
    private const string Password = "Senha-123";
    private readonly AuthApiFactory _factory;

    public AdministrationTests(AuthApiFactory factory)
    {
        _factory = factory;
    }

    [Fact]
    public async Task Anonymous_requests_do_not_reach_admin_operations()
    {
        using var client = _factory.CreateClient();

        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/api/admin/users")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/api/admin/summary")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await client.PostAsync("/api/auth/role", null)).StatusCode);
    }

    [Fact]
    public void Admin_routes_use_the_owner_policy()
    {
        var endpoints = _factory.Services.GetRequiredService<EndpointDataSource>().Endpoints;
        var admin = endpoints
            .OfType<RouteEndpoint>()
            .Where(endpoint => endpoint.RoutePattern.RawText?.Contains("api/admin", StringComparison.Ordinal) == true)
            .ToArray();

        Assert.NotEmpty(admin);
        Assert.All(admin, endpoint =>
            Assert.Contains(endpoint.Metadata.GetOrderedMetadata<Microsoft.AspNetCore.Authorization.IAuthorizeData>(), item => item.Policy == "Owner"));
    }

    [Fact]
    public async Task Owner_bootstrap_without_credentials_stops()
    {
        var services = new ServiceCollection();
        services.AddSingleton<IConfiguration>(new ConfigurationBuilder().Build());

        var code = await OwnerBootstrap.RunAsync(services.BuildServiceProvider(), CancellationToken.None);

        Assert.Equal(1, code);
    }

    [RequiresSql]
    public async Task Owner_receives_free_plan_mfa_and_can_manage_students()
    {
        var email = UniqueEmail();
        var ownerId = await CreateOwnerAsync(email);
        using var client = await AuthorizedClientAsync();

        var login = await client.PostAsJsonAsync("/api/auth/login", new { email, password = Password });
        var loginBody = await login.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(HttpStatusCode.OK, login.StatusCode);
        Assert.False(loginBody.TryGetProperty("mfaRequired", out _));
        Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync("/api/admin/users")).StatusCode);

        var setup = await client.GetFromJsonAsync<JsonElement>("/api/auth/mfa/setup");
        var sharedKey = setup.GetProperty("sharedKey").GetString();
        Assert.False(string.IsNullOrWhiteSpace(sharedKey));
        Assert.Equal(HttpStatusCode.BadRequest, (await client.PostAsJsonAsync("/api/auth/mfa/setup", new { code = "000000" })).StatusCode);

        var code = await AuthenticatorCodeAsync(ownerId);
        var activated = await client.PostAsJsonAsync("/api/auth/mfa/setup", new { code });
        var activatedText = await activated.Content.ReadAsStringAsync();
        var activation = JsonDocument.Parse(activatedText).RootElement;
        Assert.Equal(HttpStatusCode.OK, activated.StatusCode);
        var recovery = activation.GetProperty("recoveryCodes").EnumerateArray().Select(item => item.GetString()!).ToArray();
        Assert.NotEmpty(recovery);
        Assert.DoesNotContain(sharedKey!, activatedText);
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/api/admin/users")).StatusCode);

        using var second = await AuthorizedClientAsync();
        var challenge = await second.PostAsJsonAsync("/api/auth/login", new { email, password = Password });
        var challengeBody = await challenge.Content.ReadFromJsonAsync<JsonElement>();
        Assert.True(challengeBody.GetProperty("mfaRequired").GetBoolean());
        Assert.Equal(HttpStatusCode.Unauthorized, (await second.GetAsync("/api/admin/users")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await second.PostAsJsonAsync("/api/auth/mfa/login", new { code = "000000" })).StatusCode);

        var recovered = await second.PostAsJsonAsync("/api/auth/mfa/login?recovery=true", new { code = recovery[0] });
        Assert.Equal(HttpStatusCode.OK, recovered.StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await second.GetAsync("/api/admin/summary")).StatusCode);

        using var third = await AuthorizedClientAsync();
        await third.PostAsJsonAsync("/api/auth/login", new { email, password = Password });
        var reused = await third.PostAsJsonAsync("/api/auth/mfa/login?recovery=true", new { code = recovery[0] });
        Assert.Equal(HttpStatusCode.Unauthorized, reused.StatusCode);

        var studentEmail = UniqueEmail();
        await client.PostAsJsonAsync("/api/auth/register", new
        {
            name = "Busca Alfa",
            email = studentEmail,
            password = Password,
            passwordConfirmation = Password,
            plan = "pago",
            role = "Owner"
        });
        var listed = await client.GetFromJsonAsync<JsonElement>($"/api/admin/users?search={Uri.EscapeDataString(studentEmail)}&page=1&pageSize=1&sort=email&direction=asc");
        Assert.Equal(1, listed.GetProperty("items").GetArrayLength());
        Assert.Equal("free", listed.GetProperty("items")[0].GetProperty("planCode").GetString());
        Assert.Contains("Student", listed.GetProperty("items")[0].GetProperty("roles").EnumerateArray().Select(item => item.GetString()));
        var studentId = listed.GetProperty("items")[0].GetProperty("id").GetGuid();

        using var plansScope = _factory.Services.CreateScope();
        var plans = plansScope.ServiceProvider.GetRequiredService<IFreePlanAssignment>();
        await plans.AssignAsync(studentId, CancellationToken.None);
        var rows = await plansScope.ServiceProvider.GetRequiredService<SubscriptionDbContext>().UserPlans.CountAsync(item => item.UserId == studentId);
        Assert.Equal(1, rows);

        Assert.Equal(HttpStatusCode.NoContent, (await client.PostAsync($"/api/admin/users/{studentId}/suspend", null)).StatusCode);
        using var student = await AuthorizedClientAsync();
        var blocked = await student.PostAsJsonAsync("/api/auth/login", new { email = studentEmail, password = Password });
        Assert.Equal(HttpStatusCode.Unauthorized, blocked.StatusCode);
        Assert.Contains("Não foi possível entrar", await blocked.Content.ReadAsStringAsync());
        Assert.Equal(HttpStatusCode.NoContent, (await client.PostAsync($"/api/admin/users/{studentId}/reactivate", null)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await student.PostAsJsonAsync("/api/auth/login", new { email = studentEmail, password = Password })).StatusCode);

        using var ownerScope = _factory.Services.CreateScope();
        var users = ownerScope.ServiceProvider.GetRequiredService<UserManager<EditalizeUser>>();
        var activeOwners = (await users.GetUsersInRoleAsync(Roles.Owner)).Count(item => item.SuspendedAt is null);
        if (activeOwners <= 1)
        {
            Assert.Equal(HttpStatusCode.Conflict, (await client.PostAsync($"/api/admin/users/{ownerId}/suspend", null)).StatusCode);
        }

        using var auditScope = _factory.Services.CreateScope();
        var entries = await auditScope.ServiceProvider.GetRequiredService<AuditDbContext>().Entries
            .Where(item => item.ActorId == ownerId)
            .ToListAsync();
        Assert.Contains(entries, item => item.Action == "mfa.enabled" && item.Result == "success");
        Assert.Contains(entries, item => item.Action == "user.suspend" && item.Result == "success");
        var stored = string.Join('\n', entries.Select(item => $"{item.Action} {item.Resource} {item.Result}"));
        Assert.DoesNotContain(Password, stored);
        Assert.DoesNotContain(recovery[0], stored);
        Assert.DoesNotContain(sharedKey!, stored);
    }

    [RequiresSql]
    public async Task Bootstrap_refuses_a_second_owner()
    {
        await CreateOwnerAsync(UniqueEmail());
        using var scope = _factory.Services.CreateScope();

        var code = await OwnerBootstrap.RunAsync(scope.ServiceProvider, CancellationToken.None);

        Assert.Equal(1, code);
        var entries = await scope.ServiceProvider.GetRequiredService<AuditDbContext>().Entries
            .Where(item => item.Action == "owner.create")
            .ToListAsync();
        Assert.Contains(entries, item => item.Result == "refused");
        Assert.DoesNotContain(Password, string.Join('\n', entries.Select(item => item.Result)));
    }

    private async Task<Guid> CreateOwnerAsync(string email)
    {
        using var scope = _factory.Services.CreateScope();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<EditalizeUser>>();
        var roles = scope.ServiceProvider.GetRequiredService<RoleManager<IdentityRole<Guid>>>();
        var plans = scope.ServiceProvider.GetRequiredService<IFreePlanAssignment>();
        if (!await roles.RoleExistsAsync(Roles.Owner))
        {
            await roles.CreateAsync(new IdentityRole<Guid> { Name = Roles.Owner });
        }

        var user = new EditalizeUser
        {
            Id = Guid.NewGuid(),
            UserName = email,
            Email = email,
            DisplayName = "Proprietario",
            EmailConfirmed = true,
            CreatedAt = DateTimeOffset.UtcNow
        };
        var created = await users.CreateAsync(user, Password);
        Assert.True(created.Succeeded, string.Join(", ", created.Errors.Select(error => error.Code)));
        await users.AddToRoleAsync(user, Roles.Owner);
        await plans.AssignAsync(user.Id, CancellationToken.None);
        return user.Id;
    }

    private async Task<string> AuthenticatorCodeAsync(Guid userId)
    {
        using var scope = _factory.Services.CreateScope();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<EditalizeUser>>();
        var user = await users.FindByIdAsync(userId.ToString());
        var key = await users.GetAuthenticatorKeyAsync(user!);
        return Totp(key!);
    }

    private static string Totp(string base32Key)
    {
        var key = Base32(base32Key);
        var timestep = DateTimeOffset.UtcNow.ToUnixTimeSeconds() / 30;
        Span<byte> message = stackalloc byte[sizeof(long)];
        BitConverter.TryWriteBytes(message, IPAddress.HostToNetworkOrder((long)timestep));
        Span<byte> hash = stackalloc byte[HMACSHA1.HashSizeInBytes];
        HMACSHA1.TryHashData(key, message, hash, out _);
        var offset = hash[^1] & 0xf;
        var binary = ((hash[offset] & 0x7f) << 24)
            | (hash[offset + 1] << 16)
            | (hash[offset + 2] << 8)
            | hash[offset + 3];
        return (binary % 1_000_000).ToString("D6");
    }

    private static byte[] Base32(string input)
    {
        const string alphabet = "ABCDEFGHIJKLMNOPQRSTUVWXYZ234567";
        var cleaned = input.Trim().TrimEnd('=').Replace(" ", "", StringComparison.Ordinal).ToUpperInvariant();
        var output = new byte[cleaned.Length * 5 / 8];
        var buffer = 0;
        var bits = 0;
        var index = 0;
        foreach (var character in cleaned)
        {
            buffer = (buffer << 5) | alphabet.IndexOf(character);
            bits += 5;
            if (bits >= 8)
            {
                output[index++] = (byte)((buffer >> (bits - 8)) & 0xff);
                bits -= 8;
            }
        }

        return output;
    }

    private async Task<HttpClient> AuthorizedClientAsync()
    {
        var client = _factory.CreateBrowserClient();
        await client.GetAsync("/api/auth/antiforgery");
        return client;
    }

    private static string UniqueEmail()
    {
        return $"pessoa-{Guid.NewGuid():N}@editalize.test";
    }
}
