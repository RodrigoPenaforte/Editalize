using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.RegularExpressions;
using Editalize.Modules.Identity.Application;
using Editalize.Modules.Subscription.Domain;
using Editalize.Modules.Identity.Infrastructure.Auth;
using Editalize.Modules.Identity.Infrastructure.Persistence;
using Editalize.Modules.Concursos.Application;
using Editalize.Modules.Concursos.Infrastructure.Persistence;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Editalize.Api.Tests;

public sealed class CsrfHeaderHandler : DelegatingHandler
{
    private readonly CookieContainer _cookies = new();

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        var uri = request.RequestUri ?? new Uri("http://localhost/");
        var header = _cookies.GetCookieHeader(uri);
        if (!string.IsNullOrEmpty(header))
        {
            request.Headers.Remove("Cookie");
            request.Headers.TryAddWithoutValidation("Cookie", header);
        }

        var token = _cookies.GetCookies(uri)["Editalize.Csrf"]?.Value;
        if (!string.IsNullOrEmpty(token))
        {
            request.Headers.Remove("X-XSRF-TOKEN");
            request.Headers.TryAddWithoutValidation("X-XSRF-TOKEN", token);
        }

        var response = await base.SendAsync(request, cancellationToken);
        if (response.Headers.TryGetValues("Set-Cookie", out var cookies))
        {
            foreach (var cookie in cookies)
            {
                var cleaned = Regex.Replace(cookie, ";\\s*(httponly|samesite=\\w+)", "", RegexOptions.IgnoreCase);
                _cookies.SetCookies(uri, cleaned);
            }
        }

        return response;
    }
}

[CollectionDefinition("database")]
public sealed class DatabaseCollection : ICollectionFixture<AuthApiFactory>
{
}

public sealed class AuthApiFactory : WebApplicationFactory<Program>, IAsyncLifetime
{
    public static string ConnectionString { get; } =
        Environment.GetEnvironmentVariable("ConnectionStrings__EditalizeTests")
        ?? "Server=localhost;Database=EditalizeTests;Trusted_Connection=True;TrustServerCertificate=True;MultipleActiveResultSets=False";

    public string Mailbox { get; } = Path.Combine(Path.GetTempPath(), "editalize-auth-tests", Guid.NewGuid().ToString("N"));

    public static string? SkipReason { get; } = Probe();

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        Environment.SetEnvironmentVariable("ConnectionStrings__EditalizeDb", ConnectionString);
        Environment.SetEnvironmentVariable("Email__Provider", "Capture");
        Environment.SetEnvironmentVariable("Email__CapturePath", Mailbox);
        Environment.SetEnvironmentVariable("Email__FromAddress", "editalize@localhost");
        Environment.SetEnvironmentVariable("Email__FromName", "Editalize");
        Environment.SetEnvironmentVariable("Email__AllowTestAddresses", "true");
        Environment.SetEnvironmentVariable("Auth__FrontendBaseUrl", "http://localhost:5173");
        Environment.SetEnvironmentVariable("Auth__RecoveryPermitLimit", "1000");
        Environment.SetEnvironmentVariable("AuthLimits__LoginPerMinute", "1000");
        Environment.SetEnvironmentVariable("AuthLimits__RegisterPerHour", "1000");
        Environment.SetEnvironmentVariable("AuthLimits__RecoveryPerHour", "1000");
        Environment.SetEnvironmentVariable("Owner__Email", $"owner-{Guid.NewGuid():N}@editalize.test");
        Environment.SetEnvironmentVariable("Owner__Password", "Senha-123");
        Environment.SetEnvironmentVariable("Owner__Name", "Proprietario");
        builder.UseEnvironment("Testing");
        builder.ConfigureTestServices(services =>
        {
            services.RemoveAll<IContestMaterialGuard>();
            services.AddSingleton<TestContestMaterials>();
            services.AddSingleton<IContestMaterialGuard>(provider => provider.GetRequiredService<TestContestMaterials>());
        });
    }

    public HttpClient CreateBrowserClient()
    {
        var handler = new CsrfHeaderHandler { InnerHandler = Server.CreateHandler() };
        return new HttpClient(handler) { BaseAddress = Server.BaseAddress };
    }

    public async Task InitializeAsync()
    {
        Directory.CreateDirectory(Mailbox);
        if (SkipReason is not null)
        {
            return;
        }

        using var scope = Services.CreateScope();
        await scope.ServiceProvider.GetRequiredService<IdentityDbContext>().Database.MigrateAsync();
        await scope.ServiceProvider.GetRequiredService<Editalize.Modules.Subscription.Infrastructure.Persistence.SubscriptionDbContext>().Database.MigrateAsync();
        await scope.ServiceProvider.GetRequiredService<Editalize.Modules.Audit.Infrastructure.Persistence.AuditDbContext>().Database.MigrateAsync();
        await scope.ServiceProvider.GetRequiredService<ConcursosDbContext>().Database.MigrateAsync();
    }

    public override async ValueTask DisposeAsync()
    {
        if (Directory.Exists(Mailbox))
        {
            Directory.Delete(Mailbox, true);
        }

        await base.DisposeAsync();
    }

    Task IAsyncLifetime.DisposeAsync()
    {
        return DisposeAsync().AsTask();
    }

    private static string? Probe()
    {
        try
        {
            using var connection = new Microsoft.Data.SqlClient.SqlConnection(ConnectionString);
            connection.Open();
            return null;
        }
        catch (Exception)
        {
            return "O SQL Server recusou esta conta. Os testes que gravam autenticação foram ignorados.";
        }
    }
}

public sealed class RequiresSqlAttribute : FactAttribute
{
    public RequiresSqlAttribute()
    {
        if (AuthApiFactory.SkipReason is not null)
        {
            Skip = AuthApiFactory.SkipReason;
        }
    }
}

[Collection("database")]
public class AuthEndpointTests
{
    private const string Password = "Senha-123";
    private readonly AuthApiFactory _factory;

    public AuthEndpointTests(AuthApiFactory factory)
    {
        _factory = factory;
    }

    [Fact]
    public async Task Antiforgery_cookie_is_readable_and_login_without_it_is_rejected()
    {
        using var client = CreateClient();
        var issued = await client.GetAsync("/api/auth/antiforgery");
        var csrf = ReadCsrf(issued);

        Assert.Equal(HttpStatusCode.NoContent, issued.StatusCode);
        Assert.False(string.IsNullOrWhiteSpace(csrf));
        Assert.Contains("httponly", CookieHeader(issued, "Editalize.Antiforgery"), StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("httponly", CookieHeader(issued, "Editalize.Csrf"), StringComparison.OrdinalIgnoreCase);

        var rejected = await client.PostAsJsonAsync("/api/auth/login", new { email = "pessoa@editalize.test", password = Password });

        Assert.Equal(HttpStatusCode.BadRequest, rejected.StatusCode);
    }

    [Fact]
    public async Task Google_without_credentials_redirects_to_a_fixed_error()
    {
        using var client = CreateClient();

        var response = await client.GetAsync("/api/auth/google?returnUrl=https://evil.example");

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Equal("http://localhost:5173/entrar?erro=google-indisponivel", response.Headers.Location?.ToString());
    }

    [Fact]
    public async Task Me_without_session_is_unauthorized()
    {
        using var client = CreateClient();

        var response = await client.GetAsync("/api/auth/me");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [RequiresSql]
    public async Task Register_login_logout_and_session_roundtrip()
    {
        var email = UniqueEmail();
        using var client = await AuthorizedClientAsync();

        var registered = await client.PostAsJsonAsync("/api/auth/register", new
        {
            name = "Ana Estudante",
            email,
            password = Password,
            passwordConfirmation = Password,
            role = "Owner"
        });
        var registeredBody = await registered.Content.ReadAsStringAsync();

        Assert.Equal(HttpStatusCode.OK, registered.StatusCode);
        Assert.Contains(AuthService.AcceptedMessage, registeredBody);
        Assert.DoesNotContain("CfDJ", registeredBody);
        Assert.DoesNotContain(Password, registeredBody);

        var logged = await client.PostAsJsonAsync("/api/auth/login", new { email, password = Password });
        var user = await logged.Content.ReadFromJsonAsync<JsonElement>();

        Assert.Equal(HttpStatusCode.OK, logged.StatusCode);
        Assert.Equal(email, user.GetProperty("email").GetString());
        Assert.Equal("Ana Estudante", user.GetProperty("name").GetString());
        Assert.Contains("Student", user.GetProperty("roles").EnumerateArray().Select(role => role.GetString()));
        Assert.DoesNotContain("Owner", user.GetProperty("roles").EnumerateArray().Select(role => role.GetString()));
        Assert.Contains("httponly", CookieHeader(logged, "Editalize.Session"), StringComparison.OrdinalIgnoreCase);

        var me = await client.GetAsync("/api/auth/me");
        var meBody = await me.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(HttpStatusCode.OK, me.StatusCode);
        Assert.Equal("free", meBody.GetProperty("planCode").GetString());
        Assert.Equal("Active", meBody.GetProperty("accountStatus").GetString());
        Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync("/api/admin/users")).StatusCode);

        var logout = await client.PostAsync("/api/auth/logout", null);
        Assert.Equal(HttpStatusCode.NoContent, logout.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/api/auth/me")).StatusCode);

        using var scope = _factory.Services.CreateScope();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<EditalizeUser>>();
        var stored = await users.FindByEmailAsync(email);
        Assert.NotNull(stored!.PasswordHash);
        Assert.DoesNotContain(Password, stored.PasswordHash);
    }

    [RequiresSql]
    public async Task Duplicate_email_is_refused_without_replacing_the_password()
    {
        var email = UniqueEmail();
        using var client = await AuthorizedClientAsync();
        await client.PostAsJsonAsync("/api/auth/register", Account(email, Password));

        var duplicate = await client.PostAsJsonAsync("/api/auth/register", Account(email, "Outra-123"));
        var first = await client.PostAsJsonAsync("/api/auth/login", new { email, password = Password });
        var second = await client.PostAsJsonAsync("/api/auth/login", new { email, password = "Outra-123" });

        Assert.Equal(HttpStatusCode.BadRequest, duplicate.StatusCode);
        Assert.Contains(AuthService.AlreadyRegisteredMessage, await duplicate.Content.ReadAsStringAsync());
        Assert.Equal(HttpStatusCode.OK, first.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, second.StatusCode);
        Assert.Contains(AuthService.InvalidLoginMessage, await second.Content.ReadAsStringAsync());
    }

    [RequiresSql]
    public async Task Password_accepts_digits_and_symbols_and_confirmation_must_match()
    {
        using var client = await AuthorizedClientAsync();
        var mismatch = await client.PostAsJsonAsync("/api/auth/register", new
        {
            name = "Estudante",
            email = UniqueEmail(),
            password = "123@Alterar",
            passwordConfirmation = "123@Outra"
        });
        Assert.Equal(HttpStatusCode.BadRequest, mismatch.StatusCode);
        Assert.Contains("não confere", await mismatch.Content.ReadAsStringAsync(), StringComparison.OrdinalIgnoreCase);

        var email = UniqueEmail();
        var created = await client.PostAsJsonAsync("/api/auth/register", new
        {
            name = "Estudante",
            email,
            password = "123@Alterar",
            passwordConfirmation = "123@Alterar"
        });
        Assert.Equal(HttpStatusCode.OK, created.StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await client.PostAsJsonAsync("/api/auth/login", new { email, password = "123@Alterar" })).StatusCode);
    }

    [RequiresSql]
    public async Task Invalid_password_is_rejected_before_creating_an_account()
    {
        using var client = await AuthorizedClientAsync();

        var response = await client.PostAsJsonAsync("/api/auth/register", Account(UniqueEmail(), "123"));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Contains("senha", await response.Content.ReadAsStringAsync(), StringComparison.OrdinalIgnoreCase);
    }

    [RequiresSql]
    public async Task Wrong_password_does_not_reveal_whether_the_email_exists()
    {
        using var client = await AuthorizedClientAsync();
        var missing = await client.PostAsJsonAsync("/api/auth/login", new { email = UniqueEmail(), password = Password });
        var knownEmail = UniqueEmail();
        await client.PostAsJsonAsync("/api/auth/register", Account(knownEmail, Password));
        var wrong = await client.PostAsJsonAsync("/api/auth/login", new { email = knownEmail, password = "Errada-123" });
        var missingTitle = (await missing.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("title").GetString();
        var wrongTitle = (await wrong.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("title").GetString();

        Assert.Equal(HttpStatusCode.Unauthorized, missing.StatusCode);
        Assert.Equal(AuthService.InvalidLoginMessage, missingTitle);
        Assert.Equal(missingTitle, wrongTitle);
    }

    [RequiresSql]
    public async Task Email_confirmation_and_password_reset_use_the_mailbox_token()
    {
        var email = UniqueEmail();
        using var client = await AuthorizedClientAsync();
        await client.PostAsJsonAsync("/api/auth/register", Account(email, Password));

        var confirmation = ReadLink("confirmar-email");
        var confirmed = await client.PostAsJsonAsync("/api/auth/confirm-email", new { userId = confirmation.UserId, code = confirmation.Code });
        Assert.Equal(HttpStatusCode.OK, confirmed.StatusCode);
        Assert.True((await confirmed.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("emailConfirmed").GetBoolean());

        var forgot = await client.PostAsJsonAsync("/api/auth/forgot-password", new { email });
        Assert.Equal(HttpStatusCode.OK, forgot.StatusCode);
        Assert.DoesNotContain("code=", await forgot.Content.ReadAsStringAsync());

        var resetLink = ReadLink("redefinir-senha");
        var reset = await client.PostAsJsonAsync("/api/auth/reset-password", new
        {
            userId = resetLink.UserId,
            code = resetLink.Code,
            password = "Nova-1234",
            passwordConfirmation = "Nova-1234"
        });
        Assert.Equal(HttpStatusCode.NoContent, reset.StatusCode);

        await client.GetAsync("/api/auth/antiforgery");
        var oldPassword = await client.PostAsJsonAsync("/api/auth/login", new { email, password = Password });
        var newPassword = await client.PostAsJsonAsync("/api/auth/login", new { email, password = "Nova-1234" });
        Assert.Equal(HttpStatusCode.Unauthorized, oldPassword.StatusCode);
        Assert.Equal(HttpStatusCode.OK, newPassword.StatusCode);
    }

    [RequiresSql]
    public async Task External_login_creates_a_student_and_refuses_to_merge_by_email()
    {
        using var scope = _factory.Services.CreateScope();
        var auth = scope.ServiceProvider.GetRequiredService<IAuthService>();
        var accessor = scope.ServiceProvider.GetRequiredService<Microsoft.AspNetCore.Http.IHttpContextAccessor>();
        accessor.HttpContext = new Microsoft.AspNetCore.Http.DefaultHttpContext
        {
            RequestServices = scope.ServiceProvider
        };
        var email = UniqueEmail();
        var client = new ClientContext("127.0.0.1", "test");

        var created = await auth.CompleteExternalLoginAsync(
            new ExternalLoginData("Google", "google-key-" + email, email, true, "Google Ana"),
            null,
            client,
            CancellationToken.None);

        Assert.Equal(ExternalAccountDecision.CreateStudent, created.Decision);
        Assert.Contains("Student", created.User!.Roles);
        Assert.DoesNotContain("Owner", created.User.Roles);
        var plans = scope.ServiceProvider.GetRequiredService<Editalize.Modules.Subscription.Application.IFreePlanAssignment>();
        Assert.Equal(UserPlan.FreeCode, await plans.GetCodeAsync(created.User.Id, CancellationToken.None));

        var again = await auth.CompleteExternalLoginAsync(
            new ExternalLoginData("Google", "google-key-" + email, email, true, "Google Ana"),
            null,
            client,
            CancellationToken.None);
        Assert.Equal(ExternalAccountDecision.SignInKnownLogin, again.Decision);

        var localEmail = UniqueEmail();
        using var http = await AuthorizedClientAsync();
        await http.PostAsJsonAsync("/api/auth/register", Account(localEmail, Password));
        var rejected = await auth.CompleteExternalLoginAsync(
            new ExternalLoginData("Google", "other-key-" + localEmail, localEmail, true, "Outra"),
            null,
            client,
            CancellationToken.None);
        Assert.Equal(ExternalAccountDecision.RejectEmailMatch, rejected.Decision);
    }

    [RequiresSql]
    public async Task Invalid_email_is_rejected_and_a_real_provider_is_accepted()
    {
        using var client = await AuthorizedClientAsync();
        var invalid = await client.PostAsJsonAsync("/api/auth/register", Account("nao-e-email", Password));
        var valid = await client.PostAsJsonAsync("/api/auth/register", Account($"pessoa-{Guid.NewGuid():N}@gmail.com", Password));

        Assert.Equal(HttpStatusCode.BadRequest, invalid.StatusCode);
        Assert.Contains("válido", await invalid.Content.ReadAsStringAsync(), StringComparison.OrdinalIgnoreCase);
        Assert.Equal(HttpStatusCode.OK, valid.StatusCode);
        Assert.Contains(AuthService.AcceptedMessage, await valid.Content.ReadAsStringAsync());
    }

    [RequiresSql]
    public async Task Disposable_domain_is_rejected_and_a_test_domain_is_accepted()
    {
        using var client = await AuthorizedClientAsync();
        var disposable = await client.PostAsJsonAsync("/api/auth/register", Account($"pessoa-{Guid.NewGuid():N}@mailinator.com", Password));
        var testDomain = await client.PostAsJsonAsync("/api/auth/register", Account(UniqueEmail(), Password));

        Assert.Equal(HttpStatusCode.BadRequest, disposable.StatusCode);
        Assert.Contains(EmailAddressRules.RejectedProviderMessage, await disposable.Content.ReadAsStringAsync());
        Assert.DoesNotContain("mailinator", await disposable.Content.ReadAsStringAsync(), StringComparison.OrdinalIgnoreCase);
        Assert.Equal(HttpStatusCode.OK, testDomain.StatusCode);
    }

    [RequiresSql]
    public async Task Same_email_with_different_case_or_spaces_does_not_create_another_account()
    {
        var email = UniqueEmail();
        using var client = await AuthorizedClientAsync();
        var first = await client.PostAsJsonAsync("/api/auth/register", Account($"  {email.ToUpperInvariant()}  ", Password));
        var second = await client.PostAsJsonAsync("/api/auth/register", Account(email, "Outra-123"));

        Assert.Equal(HttpStatusCode.OK, first.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, second.StatusCode);
        Assert.Contains(AuthService.AlreadyRegisteredMessage, await second.Content.ReadAsStringAsync());
        Assert.Equal(1, await CountByEmailAsync(email));
        var login = await client.PostAsJsonAsync("/api/auth/login", new { email, password = Password });
        Assert.Equal(HttpStatusCode.OK, login.StatusCode);
    }

    [RequiresSql]
    public async Task Concurrent_registration_of_the_same_email_creates_one_account()
    {
        var email = UniqueEmail();
        using var first = await AuthorizedClientAsync();
        using var second = await AuthorizedClientAsync();
        var attempts = await Task.WhenAll(
            first.PostAsJsonAsync("/api/auth/register", Account(email, Password)),
            second.PostAsJsonAsync("/api/auth/register", Account(email, Password)));

        Assert.Equal(1, attempts.Count(item => item.StatusCode == HttpStatusCode.OK));
        Assert.Equal(1, attempts.Count(item => item.StatusCode == HttpStatusCode.BadRequest));
        Assert.Contains(AuthService.AlreadyRegisteredMessage, await attempts.Single(item => item.StatusCode == HttpStatusCode.BadRequest).Content.ReadAsStringAsync());
        Assert.Equal(1, await CountByEmailAsync(email));
    }

    [RequiresSql]
    public async Task Pending_account_reserves_the_email_and_resend_does_not_reveal_whether_it_exists()
    {
        var email = UniqueEmail();
        using var client = await AuthorizedClientAsync();
        await client.PostAsJsonAsync("/api/auth/register", Account(email, Password));
        var before = Directory.GetFiles(_factory.Mailbox).Length;

        var resend = await client.PostAsJsonAsync("/api/auth/resend-confirmation", new { email });
        var unknown = await client.PostAsJsonAsync("/api/auth/resend-confirmation", new { email = UniqueEmail() });
        var stored = await FindAsync(email);

        Assert.Equal(HttpStatusCode.OK, resend.StatusCode);
        Assert.Equal(await resend.Content.ReadAsStringAsync(), await unknown.Content.ReadAsStringAsync());
        Assert.False(stored!.EmailConfirmed);
        Assert.Equal(1, await CountByEmailAsync(email));
        Assert.True(Directory.GetFiles(_factory.Mailbox).Length > before);
    }

    [RequiresSql]
    public async Task Anonymized_account_keeps_the_row_and_releases_the_email()
    {
        var email = UniqueEmail();
        using var client = await AuthorizedClientAsync();
        await client.PostAsJsonAsync("/api/auth/register", Account(email, Password));
        var original = await FindAsync(email);
        Assert.NotNull(original);

        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<IdentityDbContext>();
            var account = await db.Users.SingleAsync(user => user.Id == original.Id);
            account.Email = null;
            account.NormalizedEmail = null;
            account.UserName = $"removido-{account.Id:N}";
            account.NormalizedUserName = account.UserName.ToUpperInvariant();
            await db.SaveChangesAsync();
        }

        var kept = await FindByIdAsync(original.Id);
        Assert.NotNull(kept);
        Assert.Null(kept.Email);
        Assert.Null(kept.NormalizedEmail);

        var reused = await client.PostAsJsonAsync("/api/auth/register", Account(email, Password));
        var replacement = await FindAsync(email);
        Assert.Equal(HttpStatusCode.OK, reused.StatusCode);
        Assert.NotNull(replacement);
        Assert.NotEqual(original.Id, replacement.Id);
    }

    [RequiresSql]
    public async Task External_signup_cannot_bypass_the_disposable_domain_rule()
    {
        using var scope = _factory.Services.CreateScope();
        var auth = scope.ServiceProvider.GetRequiredService<IAuthService>();
        var email = $"pessoa-{Guid.NewGuid():N}@mailinator.com";
        var result = await auth.CompleteExternalLoginAsync(
            new ExternalLoginData("Google", "google-key-" + email, email, true, "Temporário"),
            null,
            new ClientContext("127.0.0.1", "test"),
            CancellationToken.None);

        Assert.Equal(ExternalAccountDecision.RejectEmailMatch, result.Decision);
        Assert.Null(await FindAsync(email));
    }

    [RequiresSql]
    public async Task Normalized_email_has_a_filtered_unique_index()
    {
        await using var connection = new Microsoft.Data.SqlClient.SqlConnection(AuthApiFactory.ConnectionString);
        await connection.OpenAsync();
        await using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT i.is_unique, i.filter_definition
            FROM sys.indexes AS i
            WHERE i.name = N'EmailIndex'
              AND i.object_id = OBJECT_ID(N'identity.AspNetUsers')
            """;
        await using var reader = await command.ExecuteReaderAsync();
        Assert.True(await reader.ReadAsync());
        Assert.True(reader.GetBoolean(0));
        Assert.Contains("NormalizedEmail", reader.GetString(1), StringComparison.OrdinalIgnoreCase);
        Assert.Contains("IS NOT NULL", reader.GetString(1), StringComparison.OrdinalIgnoreCase);
    }

    private async Task<EditalizeUser?> FindAsync(string email)
    {
        using var scope = _factory.Services.CreateScope();
        return await scope.ServiceProvider.GetRequiredService<UserManager<EditalizeUser>>().FindByEmailAsync(email);
    }

    private async Task<EditalizeUser?> FindByIdAsync(Guid id)
    {
        using var scope = _factory.Services.CreateScope();
        return await scope.ServiceProvider.GetRequiredService<UserManager<EditalizeUser>>().FindByIdAsync(id.ToString());
    }

    private async Task<int> CountByEmailAsync(string email)
    {
        using var scope = _factory.Services.CreateScope();
        var normalized = email.Trim().ToUpperInvariant();
        return await scope.ServiceProvider.GetRequiredService<IdentityDbContext>().Users
            .CountAsync(user => user.NormalizedEmail == normalized);
    }

    private HttpClient CreateClient()
    {
        return _factory.CreateClient(new WebApplicationFactoryClientOptions
        {
            AllowAutoRedirect = false,
            HandleCookies = true
        });
    }

    private async Task<HttpClient> AuthorizedClientAsync()
    {
        var client = _factory.CreateBrowserClient();
        await client.GetAsync("/api/auth/antiforgery");
        return client;
    }

    private static string ReadCsrf(HttpResponseMessage response)
    {
        var header = CookieHeader(response, "Editalize.Csrf");
        var value = header.Split(';', 2)[0];
        return value["Editalize.Csrf=".Length..];
    }

    private static string CookieHeader(HttpResponseMessage response, string name)
    {
        if (!response.Headers.TryGetValues("Set-Cookie", out var values))
        {
            return "";
        }

        return values.FirstOrDefault(value => value.StartsWith(name + "=", StringComparison.Ordinal)) ?? "";
    }

    private (string UserId, string Code) ReadLink(string page)
    {
        var file = Directory.GetFiles(_factory.Mailbox).OrderByDescending(File.GetLastWriteTimeUtc).First();
        var text = File.ReadAllText(file);
        var match = Regex.Match(text, page + @"\?userId=([0-9a-fA-F-]+)&code=([^\s]+)");
        Assert.True(match.Success);
        return (match.Groups[1].Value, Uri.UnescapeDataString(match.Groups[2].Value));
    }

    private static string UniqueEmail()
    {
        return $"pessoa-{Guid.NewGuid():N}@editalize.test";
    }

    private static object Account(string email, string password)
    {
        return new { name = "Ana Estudante", email, password, passwordConfirmation = password };
    }
}
