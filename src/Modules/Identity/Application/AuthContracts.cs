namespace Editalize.Modules.Identity.Application;

public sealed record RegisterRequest(string Name, string Email, string Password, string PasswordConfirmation);

public sealed record LoginRequest(string Email, string Password);

public sealed record ConfirmEmailRequest(Guid UserId, string Code);

public sealed record EmailRequest(string Email);

public sealed record ResetPasswordRequest(Guid UserId, string Code, string Password, string PasswordConfirmation);

public sealed record CurrentUser(
    Guid Id,
    string Name,
    string Email,
    bool EmailConfirmed,
    IReadOnlyList<string> Roles,
    bool MfaEnabled,
    bool MfaSatisfied,
    string AccountStatus,
    string? PlanCode);

public sealed record ClientContext(string? IpAddress, string? UserAgent);

public sealed record MfaSetup(string SharedKey, string OtpAuthUri);

public sealed record MfaActivation(CurrentUser User, IReadOnlyList<string> RecoveryCodes);

public enum AuthStatus
{
    Success,
    Accepted,
    Invalid,
    ValidationFailed,
    DeliveryFailed,
    TwoFactorRequired
}

public sealed record AuthOutcome(
    AuthStatus Status,
    CurrentUser? User = null,
    IReadOnlyDictionary<string, string[]>? Errors = null);
