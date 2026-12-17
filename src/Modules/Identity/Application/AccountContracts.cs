namespace Editalize.Modules.Identity.Application;

public interface INewAccountStep
{
    Task OnCreatedAsync(Guid userId, CancellationToken cancellationToken);
}

public interface ISecurityAudit
{
    Task RecordAsync(Guid? actorId, string action, string resource, string result, CancellationToken cancellationToken);
}

public static class AuthClaims
{
    public const string Amr = "amr";
    public const string Mfa = "mfa";
    public const string MfaSetup = "mfa_setup";
    public const string Required = "required";
}

public static class AccountStates
{
    public const string Active = "Active";
    public const string Suspended = "Suspended";
}

public static class AccountGuard
{
    public static bool CanSuspend(bool targetIsActiveOwner, int activeOwnerCount)
    {
        return !(targetIsActiveOwner && activeOwnerCount <= 1);
    }
}
