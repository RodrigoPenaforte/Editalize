namespace Editalize.Modules.Identity.Application;

public static class ExternalAccountPolicy
{
    public static ExternalAccountDecision Decide(
        bool providerLoginAlreadyExists,
        bool emailBelongsToExistingAccount,
        bool currentUserIsAuthenticated)
    {
        if (currentUserIsAuthenticated)
        {
            return providerLoginAlreadyExists
                ? ExternalAccountDecision.ProviderAlreadyUsed
                : ExternalAccountDecision.LinkToCurrentUser;
        }

        if (providerLoginAlreadyExists)
        {
            return ExternalAccountDecision.SignInKnownLogin;
        }

        if (emailBelongsToExistingAccount)
        {
            return ExternalAccountDecision.RejectEmailMatch;
        }

        return ExternalAccountDecision.CreateStudent;
    }
}

public enum ExternalAccountDecision
{
    CreateStudent,
    SignInKnownLogin,
    LinkToCurrentUser,
    RejectEmailMatch,
    ProviderAlreadyUsed
}
