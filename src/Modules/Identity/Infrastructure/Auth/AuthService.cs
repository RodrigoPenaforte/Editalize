using System.Security.Claims;
using Editalize.Modules.Identity.Application;
using Editalize.Modules.Identity.Domain;
using Editalize.Modules.Identity.Infrastructure.Email;
using Editalize.Modules.Identity.Infrastructure.Persistence;
using Editalize.Modules.Identity.Infrastructure.Sessions;
using FluentValidation;
using FluentValidation.Results;
using Microsoft.AspNetCore.Authentication;
using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Editalize.Modules.Identity.Infrastructure.Auth;

public sealed class AuthService : IAuthService, IMfaService
{
    public const string AcceptedMessage = "Se os dados estiverem corretos, enviamos um link para confirmar o e-mail.";
    public const string AlreadyRegisteredMessage = "Este e-mail já está cadastrado. Entre ou recupere a senha.";
    public const string DeliveryFailedMessage = "Não foi possível enviar o e-mail. Tente novamente.";
    public const string InvalidLoginMessage = "Não foi possível entrar. Verifique os dados ou tente mais tarde.";
    public const string InvalidTokenMessage = "Não foi possível concluir a operação. Solicite um novo e-mail.";

    private readonly UserManager<EditalizeUser> _users;
    private readonly SignInManager<EditalizeUser> _signIn;
    private readonly RoleManager<IdentityRole<Guid>> _roles;
    private readonly IdentityDbContext _db;
    private readonly IUserSessionStore _sessions;
    private readonly INewAccountStep _accounts;
    private readonly ISecurityAudit _audit;
    private readonly IHttpContextAccessor _http;
    private readonly IEmailSender _email;
    private readonly EmailAddressRules _emailRules;
    private readonly EmailAttemptLimiter _recoveryLimiter;
    private readonly IValidator<RegisterRequest> _registerValidator;
    private readonly IValidator<LoginRequest> _loginValidator;
    private readonly IValidator<EmailRequest> _emailValidator;
    private readonly IValidator<ConfirmEmailRequest> _confirmValidator;
    private readonly IValidator<ResetPasswordRequest> _resetValidator;
    private readonly ILogger<AuthService> _logger;
    private readonly string _frontendBaseUrl;
    private readonly string _dummyPasswordHash;

    public AuthService(
        UserManager<EditalizeUser> users,
        SignInManager<EditalizeUser> signIn,
        RoleManager<IdentityRole<Guid>> roles,
        IdentityDbContext db,
        IUserSessionStore sessions,
        INewAccountStep accounts,
        ISecurityAudit audit,
        IHttpContextAccessor http,
        IEmailSender email,
        EmailAddressRules emailRules,
        EmailAttemptLimiter recoveryLimiter,
        IValidator<RegisterRequest> registerValidator,
        IValidator<LoginRequest> loginValidator,
        IValidator<EmailRequest> emailValidator,
        IValidator<ConfirmEmailRequest> confirmValidator,
        IValidator<ResetPasswordRequest> resetValidator,
        IOptions<AuthOptions> options,
        ILogger<AuthService> logger)
    {
        _users = users;
        _signIn = signIn;
        _roles = roles;
        _db = db;
        _sessions = sessions;
        _accounts = accounts;
        _audit = audit;
        _http = http;
        _email = email;
        _emailRules = emailRules;
        _recoveryLimiter = recoveryLimiter;
        _registerValidator = registerValidator;
        _loginValidator = loginValidator;
        _emailValidator = emailValidator;
        _confirmValidator = confirmValidator;
        _resetValidator = resetValidator;
        _logger = logger;
        _frontendBaseUrl = options.Value.FrontendBaseUrl.TrimEnd('/');
        _dummyPasswordHash = users.PasswordHasher.HashPassword(new EditalizeUser(), "Senha-ficticia-1!");
    }

    public async Task<AuthOutcome> RegisterAsync(RegisterRequest request, CancellationToken cancellationToken)
    {
        request = request with { Email = request.Email?.Trim() ?? "" };
        var validation = await ValidateAsync(_registerValidator, request, cancellationToken);
        if (validation is not null)
        {
            return validation;
        }

        var email = request.Email.Trim();
        var rejected = RejectEmail(email);
        if (rejected is not null)
        {
            return rejected;
        }

        var existing = await _users.FindByEmailAsync(email);
        if (existing is not null)
        {
            return await DuplicateRegistrationAsync(email, cancellationToken);
        }

        await EnsureStudentRoleAsync();
        var user = new EditalizeUser
        {
            Id = Guid.NewGuid(),
            UserName = email,
            Email = email,
            DisplayName = request.Name.Trim(),
            CreatedAt = DateTimeOffset.UtcNow,
            EmailConfirmed = false
        };

        await using var transaction = await _db.Database.BeginTransactionAsync(cancellationToken);
        IdentityResult created;
        try
        {
            created = await _users.CreateAsync(user, request.Password);
        }
        catch (DbUpdateException)
        {
            await transaction.RollbackAsync(cancellationToken);
            _logger.LogInformation("Cadastro concorrente recusado para o mesmo e-mail.");
            return await DuplicateRegistrationAsync(email, cancellationToken);
        }

        if (!created.Succeeded)
        {
            await transaction.RollbackAsync(cancellationToken);
            if (created.Errors.Any(error => error.Code is "DuplicateEmail" or "DuplicateUserName"))
            {
                return await DuplicateRegistrationAsync(email, cancellationToken);
            }

            return new AuthOutcome(AuthStatus.ValidationFailed, Errors: IdentityErrors(created));
        }

        await _users.AddToRoleAsync(user, Roles.Student);
        await _accounts.OnCreatedAsync(user.Id, cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        var confirmation = await SendConfirmationAsync(user, cancellationToken);
        if (confirmation is not null)
        {
            return confirmation;
        }

        _logger.LogInformation("Estudante cadastrado. Usuário {UserId}.", user.Id);
        return new AuthOutcome(AuthStatus.Accepted);
    }

    public async Task<AuthOutcome> LoginAsync(LoginRequest request, ClientContext client, CancellationToken cancellationToken)
    {
        request = request with { Email = request.Email?.Trim() ?? "" };
        var validation = await ValidateAsync(_loginValidator, request, cancellationToken);
        if (validation is not null)
        {
            return validation;
        }

        var user = await _users.FindByEmailAsync(request.Email.Trim());
        if (user is null)
        {
            _users.PasswordHasher.VerifyHashedPassword(new EditalizeUser(), _dummyPasswordHash, request.Password);
            _logger.LogInformation("Login recusado.");
            return new AuthOutcome(AuthStatus.Invalid);
        }

        var result = await _signIn.CheckPasswordSignInAsync(user, request.Password, lockoutOnFailure: true);
        if (!result.Succeeded || user.SuspendedAt is not null)
        {
            _logger.LogInformation("Login recusado. Usuário {UserId}. Bloqueado: {Locked}.", user.Id, result.IsLockedOut);
            return new AuthOutcome(AuthStatus.Invalid);
        }

        return await FinishSignInAsync(user, client, cancellationToken);
    }

    public async Task LogoutAsync(string? sessionToken, CancellationToken cancellationToken)
    {
        if (!string.IsNullOrWhiteSpace(sessionToken))
        {
            await _sessions.RevokeAsync(sessionToken, cancellationToken);
        }

        await _signIn.SignOutAsync();
        _logger.LogInformation("Sessão encerrada.");
    }

    public async Task<CurrentUser?> GetCurrentUserAsync(Guid userId, bool mfaSatisfied, string? planCode, CancellationToken cancellationToken)
    {
        var user = await _users.FindByIdAsync(userId.ToString());
        return user is null || user.SuspendedAt is not null ? null : await MapAsync(user, mfaSatisfied, planCode);
    }

    public async Task<AuthOutcome> ConfirmEmailAsync(ConfirmEmailRequest request, CancellationToken cancellationToken)
    {
        var validation = await ValidateAsync(_confirmValidator, request, cancellationToken);
        if (validation is not null)
        {
            return validation;
        }

        var user = await _users.FindByIdAsync(request.UserId.ToString());
        if (user is null)
        {
            return new AuthOutcome(AuthStatus.Invalid);
        }

        var confirmed = await _users.ConfirmEmailAsync(user, request.Code);
        if (!confirmed.Succeeded)
        {
            _logger.LogInformation("Confirmação de e-mail recusada. Usuário {UserId}.", user.Id);
            return new AuthOutcome(AuthStatus.Invalid);
        }

        _logger.LogInformation("E-mail confirmado. Usuário {UserId}.", user.Id);
        return new AuthOutcome(AuthStatus.Success, await MapAsync(user, false, null));
    }

    public async Task<AuthOutcome> ResendConfirmationAsync(EmailRequest request, CancellationToken cancellationToken)
    {
        request = request with { Email = request.Email?.Trim() ?? "" };
        var validation = await ValidateAsync(_emailValidator, request, cancellationToken);
        if (validation is not null)
        {
            return validation;
        }

        if (!_recoveryLimiter.TryConsume("confirm", request.Email))
        {
            return new AuthOutcome(AuthStatus.Accepted);
        }

        var user = await _users.FindByEmailAsync(request.Email.Trim());
        if (user is null || user.EmailConfirmed)
        {
            return new AuthOutcome(AuthStatus.Accepted);
        }

        var confirmation = await SendConfirmationAsync(user, cancellationToken);
        return confirmation ?? new AuthOutcome(AuthStatus.Accepted);
    }

    public async Task<AuthOutcome> ForgotPasswordAsync(EmailRequest request, CancellationToken cancellationToken)
    {
        request = request with { Email = request.Email?.Trim() ?? "" };
        var validation = await ValidateAsync(_emailValidator, request, cancellationToken);
        if (validation is not null)
        {
            return validation;
        }

        if (!_recoveryLimiter.TryConsume("reset", request.Email))
        {
            return new AuthOutcome(AuthStatus.Accepted);
        }

        var user = await _users.FindByEmailAsync(request.Email.Trim());
        if (user is null)
        {
            return new AuthOutcome(AuthStatus.Accepted);
        }

        if (!await _users.HasPasswordAsync(user))
        {
            var googleNotice = await SendOrFailAsync(new EmailMessage(
                user.Email!,
                "Acesso ao Editalize",
                "Esta conta entra com o Google. Use Continuar com Google na tela de entrada."), cancellationToken);
            return googleNotice ?? new AuthOutcome(AuthStatus.Accepted);
        }

        var code = await _users.GeneratePasswordResetTokenAsync(user);
        var link = $"{_frontendBaseUrl}/redefinir-senha?userId={user.Id}&code={Uri.EscapeDataString(code)}";
        var resetNotice = await SendOrFailAsync(
            EmailTemplates.Render(user.Email!, EmailTemplates.ResetPassword, user.DisplayName, link),
            cancellationToken);
        return resetNotice ?? new AuthOutcome(AuthStatus.Accepted);
    }

    public async Task<AuthOutcome> ResetPasswordAsync(ResetPasswordRequest request, CancellationToken cancellationToken)
    {
        var validation = await ValidateAsync(_resetValidator, request, cancellationToken);
        if (validation is not null)
        {
            return validation;
        }

        var user = await _users.FindByIdAsync(request.UserId.ToString());
        if (user is null)
        {
            return new AuthOutcome(AuthStatus.Invalid);
        }

        var reset = await _users.ResetPasswordAsync(user, request.Code, request.Password);
        if (!reset.Succeeded)
        {
            _logger.LogInformation("Redefinição de senha recusada. Usuário {UserId}.", user.Id);
            return new AuthOutcome(AuthStatus.Invalid);
        }

        await _sessions.RevokeAllAsync(user.Id, cancellationToken);
        _logger.LogInformation("Senha redefinida e sessões revogadas. Usuário {UserId}.", user.Id);
        return new AuthOutcome(AuthStatus.Success);
    }

    public async Task<ExternalLoginResult> CompleteExternalLoginAsync(
        ExternalLoginData data,
        Guid? currentUserId,
        ClientContext client,
        CancellationToken cancellationToken)
    {
        var byLogin = await _users.FindByLoginAsync(data.Provider, data.ProviderKey);
        EditalizeUser? byEmail = null;
        if (!string.IsNullOrWhiteSpace(data.Email))
        {
            byEmail = await _users.FindByEmailAsync(data.Email.Trim());
        }

        var emailBelongsToAnotherAccount = byEmail is not null && (byLogin is null || byEmail.Id != byLogin.Id);
        var decision = ExternalAccountPolicy.Decide(
            byLogin is not null,
            emailBelongsToAnotherAccount,
            currentUserId is not null);

        switch (decision)
        {
            case ExternalAccountDecision.SignInKnownLogin:
                var known = await FinishSignInAsync(byLogin!, client, cancellationToken);
                if (known.Status == AuthStatus.TwoFactorRequired)
                {
                    return new ExternalLoginResult(decision, null, true);
                }

                return known.User is null
                    ? new ExternalLoginResult(ExternalAccountDecision.RejectEmailMatch, null)
                    : new ExternalLoginResult(decision, known.User);
            case ExternalAccountDecision.LinkToCurrentUser:
                if (byLogin is not null && byLogin.Id != currentUserId)
                {
                    return new ExternalLoginResult(ExternalAccountDecision.ProviderAlreadyUsed, null);
                }

                var current = await _users.FindByIdAsync(currentUserId!.Value.ToString());
                if (current is null)
                {
                    return new ExternalLoginResult(ExternalAccountDecision.RejectEmailMatch, null);
                }

                if (byLogin is null)
                {
                    var linked = await _users.AddLoginAsync(current, new UserLoginInfo(data.Provider, data.ProviderKey, data.Provider));
                    if (!linked.Succeeded)
                    {
                        return new ExternalLoginResult(ExternalAccountDecision.ProviderAlreadyUsed, null);
                    }
                }

                _logger.LogInformation("Login externo vinculado. Usuário {UserId}.", current.Id);
                return new ExternalLoginResult(ExternalAccountDecision.LinkToCurrentUser, await MapAsync(current, false, null));
            case ExternalAccountDecision.CreateStudent:
                if (string.IsNullOrWhiteSpace(data.Email))
                {
                    return new ExternalLoginResult(ExternalAccountDecision.RejectEmailMatch, null);
                }

                if (RejectEmail(data.Email.Trim()) is not null)
                {
                    _logger.LogInformation("Login externo recusado pela política de e-mail.");
                    return new ExternalLoginResult(ExternalAccountDecision.RejectEmailMatch, null);
                }

                await EnsureStudentRoleAsync();
                var created = new EditalizeUser
                {
                    Id = Guid.NewGuid(),
                    UserName = data.Email.Trim(),
                    Email = data.Email.Trim(),
                    EmailConfirmed = data.EmailVerified,
                    DisplayName = string.IsNullOrWhiteSpace(data.DisplayName) ? data.Email.Trim() : data.DisplayName.Trim(),
                    CreatedAt = DateTimeOffset.UtcNow
                };
                await using (var transaction = await _db.Database.BeginTransactionAsync(cancellationToken))
                {
                    var result = await _users.CreateAsync(created);
                    if (!result.Succeeded)
                    {
                        await transaction.RollbackAsync(cancellationToken);
                        return new ExternalLoginResult(ExternalAccountDecision.RejectEmailMatch, null);
                    }

                    var linked = await _users.AddLoginAsync(created, new UserLoginInfo(data.Provider, data.ProviderKey, data.Provider));
                    if (!linked.Succeeded)
                    {
                        await transaction.RollbackAsync(cancellationToken);
                        return new ExternalLoginResult(ExternalAccountDecision.RejectEmailMatch, null);
                    }

                    await _users.AddToRoleAsync(created, Roles.Student);
                    await _accounts.OnCreatedAsync(created.Id, cancellationToken);
                    await transaction.CommitAsync(cancellationToken);
                }

                var signed = await FinishSignInAsync(created, client, cancellationToken);
                _logger.LogInformation("Estudante criado pelo login externo. Usuário {UserId}.", created.Id);
                return new ExternalLoginResult(decision, signed.User);
            default:
                _logger.LogInformation("Login externo não associado automaticamente.");
                return new ExternalLoginResult(decision, null);
        }
    }

    public async Task<MfaSetup?> StartSetupAsync(Guid userId, CancellationToken cancellationToken)
    {
        var user = await ActiveOwnerAsync(userId);
        if (user is null || user.TwoFactorEnabled)
        {
            return null;
        }

        var key = await _users.GetAuthenticatorKeyAsync(user);
        if (string.IsNullOrWhiteSpace(key))
        {
            await _users.ResetAuthenticatorKeyAsync(user);
            key = await _users.GetAuthenticatorKeyAsync(user);
        }

        var uri = $"otpauth://totp/Editalize:{Uri.EscapeDataString(user.Email ?? "")}?secret={key}&issuer=Editalize&digits=6";
        return new MfaSetup(FormatKey(key!), uri);
    }

    public async Task<MfaActivation?> ConfirmSetupAsync(Guid userId, string code, string? sessionToken, ClientContext client, CancellationToken cancellationToken)
    {
        var user = await ActiveOwnerAsync(userId);
        if (user is null || !await VerifyCodeAsync(user, code, cancellationToken))
        {
            return null;
        }

        await _users.SetTwoFactorEnabledAsync(user, true);
        var codes = await _users.GenerateNewTwoFactorRecoveryCodesAsync(user, 8) ?? [];
        if (!string.IsNullOrWhiteSpace(sessionToken))
        {
            await _sessions.RevokeAsync(sessionToken, cancellationToken);
        }

        await SignInSessionAsync(user, client, true, UserSessionStore.OwnerLifetime, cancellationToken);
        await _audit.RecordAsync(user.Id, "mfa.enabled", "user", "success", cancellationToken);
        return new MfaActivation(await MapAsync(user, true, null), codes.ToArray());
    }

    public async Task<AuthOutcome> CompleteLoginAsync(string code, bool recoveryCode, ClientContext client, CancellationToken cancellationToken)
    {
        var http = _http.HttpContext;
        if (http is null)
        {
            return new AuthOutcome(AuthStatus.Invalid);
        }

        var user = await _signIn.GetTwoFactorAuthenticationUserAsync();
        if (user is null || user.SuspendedAt is not null)
        {
            return new AuthOutcome(AuthStatus.Invalid);
        }

        var valid = recoveryCode
            ? (await _users.RedeemTwoFactorRecoveryCodeAsync(user, code.Replace(" ", "", StringComparison.Ordinal))).Succeeded
            : await VerifyCodeAsync(user, code, cancellationToken);
        if (!valid)
        {
            await _users.AccessFailedAsync(user);
            await _audit.RecordAsync(user.Id, recoveryCode ? "mfa.recovery" : "mfa.verify", "user", "failed", cancellationToken);
            return new AuthOutcome(AuthStatus.Invalid);
        }

        await _users.ResetAccessFailedCountAsync(user);
        await http.SignOutAsync(IdentityConstants.TwoFactorUserIdScheme);
        await SignInSessionAsync(user, client, true, UserSessionStore.OwnerLifetime, cancellationToken);
        await _audit.RecordAsync(user.Id, recoveryCode ? "mfa.recovery" : "mfa.verify", "user", "success", cancellationToken);
        return new AuthOutcome(AuthStatus.Success, await MapAsync(user, true, null));
    }

    public async Task<IReadOnlyList<string>?> RegenerateRecoveryCodesAsync(Guid userId, string code, CancellationToken cancellationToken)
    {
        var user = await ActiveOwnerAsync(userId);
        if (user is null || !user.TwoFactorEnabled || !await VerifyCodeAsync(user, code, cancellationToken))
        {
            return null;
        }

        var codes = await _users.GenerateNewTwoFactorRecoveryCodesAsync(user, 8) ?? [];
        await _audit.RecordAsync(user.Id, "mfa.recovery_regenerated", "user", "success", cancellationToken);
        return codes.ToArray();
    }

    public async Task<bool> DisableAsync(Guid userId, string password, string code, string? sessionToken, ClientContext client, CancellationToken cancellationToken)
    {
        var user = await ActiveOwnerAsync(userId);
        if (user is null || !user.TwoFactorEnabled)
        {
            return false;
        }

        if (!await _users.CheckPasswordAsync(user, password) || !await VerifyCodeAsync(user, code, cancellationToken))
        {
            await _audit.RecordAsync(userId, "mfa.disabled", "user", "failed", cancellationToken);
            return false;
        }

        await _users.SetTwoFactorEnabledAsync(user, false);
        if (!string.IsNullOrWhiteSpace(sessionToken))
        {
            await _sessions.RevokeAsync(sessionToken, cancellationToken);
        }

        await SignInSessionAsync(user, client, false, UserSessionStore.OwnerLifetime, cancellationToken);
        await _audit.RecordAsync(user.Id, "mfa.disabled", "user", "success", cancellationToken);
        return true;
    }

    private async Task<AuthOutcome> FinishSignInAsync(EditalizeUser user, ClientContext client, CancellationToken cancellationToken)
    {
        if (user.SuspendedAt is not null || (_emailRules.RequireConfirmedEmail && !user.EmailConfirmed))
        {
            _logger.LogInformation("Login recusado. Usuário {UserId}.", user.Id);
            return new AuthOutcome(AuthStatus.Invalid);
        }

        var roles = await _users.GetRolesAsync(user);
        var owner = roles.Contains(Roles.Owner);
        if (owner && user.TwoFactorEnabled)
        {
            await BeginTwoFactorAsync(user);
            return new AuthOutcome(AuthStatus.TwoFactorRequired);
        }

        await SignInSessionAsync(user, client, false, owner ? UserSessionStore.OwnerLifetime : UserSessionStore.StudentLifetime, cancellationToken);
        _logger.LogInformation("Login aceito. Usuário {UserId}.", user.Id);
        return new AuthOutcome(AuthStatus.Success, await MapAsync(user, !owner, null));
    }

    private async Task BeginTwoFactorAsync(EditalizeUser user)
    {
        var identity = new ClaimsIdentity(IdentityConstants.TwoFactorUserIdScheme);
        identity.AddClaim(new Claim(ClaimTypes.Name, user.Id.ToString()));
        await _http.HttpContext!.SignInAsync(
            IdentityConstants.TwoFactorUserIdScheme,
            new ClaimsPrincipal(identity),
            new AuthenticationProperties { ExpiresUtc = DateTimeOffset.UtcNow.AddMinutes(5), IsPersistent = false });
    }

    private async Task SignInSessionAsync(EditalizeUser user, ClientContext client, bool mfa, TimeSpan lifetime, CancellationToken cancellationToken)
    {
        var token = await _sessions.OpenAsync(user.Id, client, cancellationToken, lifetime);
        var claims = new List<Claim> { new(UserSessionStore.TokenClaim, token) };
        if (mfa)
        {
            claims.Add(new Claim(AuthClaims.Amr, AuthClaims.Mfa));
        }
        else if (await _users.IsInRoleAsync(user, Roles.Owner))
        {
            claims.Add(new Claim(AuthClaims.MfaSetup, AuthClaims.Required));
        }

        await _signIn.SignInWithClaimsAsync(user, isPersistent: true, claims);
    }

    private async Task<bool> VerifyCodeAsync(EditalizeUser user, string code, CancellationToken cancellationToken)
    {
        var compact = code.Replace(" ", "", StringComparison.Ordinal);
        var valid = await _users.VerifyTwoFactorTokenAsync(user, TokenOptions.DefaultAuthenticatorProvider, compact);
        if (!valid)
        {
            await _audit.RecordAsync(user.Id, "mfa.verify", "user", "failed", cancellationToken);
        }

        return valid;
    }

    private async Task<EditalizeUser?> ActiveOwnerAsync(Guid userId)
    {
        var user = await _users.FindByIdAsync(userId.ToString());
        if (user is null || user.SuspendedAt is not null || !await _users.IsInRoleAsync(user, Roles.Owner))
        {
            return null;
        }

        return user;
    }

    private static string FormatKey(string key)
    {
        var compact = key.Replace(" ", "", StringComparison.Ordinal);
        return string.Join(' ', Enumerable.Range(0, compact.Length / 4).Select(index => compact.Substring(index * 4, 4)));
    }

    private async Task<AuthOutcome?> SendConfirmationAsync(EditalizeUser user, CancellationToken cancellationToken)
    {
        var code = await _users.GenerateEmailConfirmationTokenAsync(user);
        var link = $"{_frontendBaseUrl}/confirmar-email?userId={user.Id}&code={Uri.EscapeDataString(code)}";
        return await SendOrFailAsync(
            EmailTemplates.Render(user.Email!, EmailTemplates.ConfirmEmail, user.DisplayName, link),
            cancellationToken);
    }

    private async Task<AuthOutcome?> SendOrFailAsync(EmailMessage message, CancellationToken cancellationToken)
    {
        try
        {
            await _email.SendAsync(message, cancellationToken);
            return null;
        }
        catch (EmailDeliveryException)
        {
            _logger.LogWarning("Falha no envio de e-mail. Assunto {Subject}.", message.Subject);
            return new AuthOutcome(AuthStatus.DeliveryFailed);
        }
    }

    private AuthOutcome? RejectEmail(string email)
    {
        var rejection = _emailRules.Rejection(email);
        if (rejection is null)
        {
            return null;
        }

        _logger.LogInformation("Cadastro recusado pela política de e-mail.");
        return new AuthOutcome(AuthStatus.ValidationFailed, Errors: new Dictionary<string, string[]>
        {
            ["Email"] = [rejection]
        });
    }

    private async Task<AuthOutcome> DuplicateRegistrationAsync(string email, CancellationToken cancellationToken)
    {
        var existing = await _users.FindByEmailAsync(email);
        if (existing is not null)
        {
            await NotifyExistingOwnerAsync(existing, cancellationToken);
        }

        return new AuthOutcome(AuthStatus.ValidationFailed, Errors: new Dictionary<string, string[]>
        {
            ["Email"] = [AlreadyRegisteredMessage]
        });
    }

    private async Task NotifyExistingOwnerAsync(EditalizeUser existing, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(existing.Email))
        {
            return;
        }

        var text = existing.EmailConfirmed
            ? "Recebemos um pedido de cadastro para este e-mail. Se a conta é sua, entre ou recupere a senha. Se não foi você, ignore esta mensagem."
            : "Recebemos um pedido de cadastro para este e-mail. Se a conta é sua e a confirmação ainda está pendente, reenvie o e-mail de confirmação. Se não foi você, ignore esta mensagem.";
        try
        {
            await _email.SendAsync(new EmailMessage(existing.Email, "Tentativa de cadastro no Editalize", text), cancellationToken);
            _logger.LogInformation("Cadastro recusado porque o e-mail já existe. Usuário {UserId}.", existing.Id);
        }
        catch (EmailDeliveryException)
        {
            _logger.LogWarning("Cadastro recusado porque o e-mail já existe. O aviso não foi enviado. Usuário {UserId}.", existing.Id);
        }
    }

    private async Task EnsureStudentRoleAsync()
    {
        if (!await _roles.RoleExistsAsync(Roles.Student))
        {
            await _roles.CreateAsync(new IdentityRole<Guid>(Roles.Student) { Id = Guid.NewGuid() });
        }
    }

    private async Task<CurrentUser> MapAsync(EditalizeUser user, bool mfaSatisfied, string? planCode)
    {
        var roles = await _users.GetRolesAsync(user);
        var owner = roles.Contains(Roles.Owner);
        return new CurrentUser(
            user.Id,
            user.DisplayName,
            user.Email ?? "",
            user.EmailConfirmed,
            roles.ToArray(),
            user.TwoFactorEnabled,
            owner ? mfaSatisfied : true,
            user.SuspendedAt is null ? AccountStates.Active : AccountStates.Suspended,
            planCode);
    }

    private static async Task<AuthOutcome?> ValidateAsync<T>(IValidator<T> validator, T request, CancellationToken cancellationToken)
    {
        var result = await validator.ValidateAsync(request, cancellationToken);
        if (result.IsValid)
        {
            return null;
        }

        return new AuthOutcome(AuthStatus.ValidationFailed, Errors: ToErrors(result));
    }

    private static Dictionary<string, string[]> ToErrors(ValidationResult result)
    {
        return result.Errors
            .GroupBy(error => error.PropertyName)
            .ToDictionary(group => group.Key, group => group.Select(error => error.ErrorMessage).Distinct().ToArray());
    }

    private static string DescribeIdentityError(IdentityError error)
    {
        return error.Code switch
        {
            "PasswordTooShort" => "A senha precisa ter pelo menos 8 caracteres.",
            "PasswordRequiresDigit" => "A senha precisa ter um número.",
            "PasswordRequiresLower" => "A senha precisa ter uma letra minúscula.",
            "PasswordRequiresUpper" => "A senha precisa ter uma letra maiúscula.",
            "PasswordRequiresNonAlphanumeric" => "A senha precisa ter um caractere especial.",
            "PasswordRequiresUniqueChars" => "A senha precisa variar mais os caracteres.",
            "DuplicateEmail" or "DuplicateUserName" => AlreadyRegisteredMessage,
            _ => "Não foi possível usar esses dados."
        };
    }

    private static Dictionary<string, string[]> IdentityErrors(IdentityResult result)
    {
        return result.Errors
            .GroupBy(error => error.Code.Contains("Password", StringComparison.Ordinal) ? "Password" : "Email")
            .ToDictionary(group => group.Key, group => group.Select(DescribeIdentityError).Distinct().ToArray());
    }
}
