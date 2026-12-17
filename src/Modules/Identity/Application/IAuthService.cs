namespace Editalize.Modules.Identity.Application;

public interface IAuthService
{
    Task<AuthOutcome> RegisterAsync(RegisterRequest request, CancellationToken cancellationToken);

    Task<AuthOutcome> LoginAsync(LoginRequest request, ClientContext client, CancellationToken cancellationToken);

    Task LogoutAsync(string? sessionToken, CancellationToken cancellationToken);

    Task<CurrentUser?> GetCurrentUserAsync(Guid userId, bool mfaSatisfied, string? planCode, CancellationToken cancellationToken);

    Task<AuthOutcome> ConfirmEmailAsync(ConfirmEmailRequest request, CancellationToken cancellationToken);

    Task<AuthOutcome> ResendConfirmationAsync(EmailRequest request, CancellationToken cancellationToken);

    Task<AuthOutcome> ForgotPasswordAsync(EmailRequest request, CancellationToken cancellationToken);

    Task<AuthOutcome> ResetPasswordAsync(ResetPasswordRequest request, CancellationToken cancellationToken);

    Task<ExternalLoginResult> CompleteExternalLoginAsync(
        ExternalLoginData data,
        Guid? currentUserId,
        ClientContext client,
        CancellationToken cancellationToken);
}

public sealed record ExternalLoginData(
    string Provider,
    string ProviderKey,
    string? Email,
    bool EmailVerified,
    string? DisplayName);

public sealed record ExternalLoginResult(ExternalAccountDecision Decision, CurrentUser? User, bool MfaRequired = false);
