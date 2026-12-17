using Editalize.Modules.Identity.Application;

namespace Editalize.Modules.Tests;

public class ExternalAccountPolicyTests
{
    [Fact]
    public void New_google_user_becomes_a_student_account()
    {
        var decision = ExternalAccountPolicy.Decide(false, false, false);

        Assert.Equal(ExternalAccountDecision.CreateStudent, decision);
    }

    [Fact]
    public void Known_google_login_signs_in()
    {
        var decision = ExternalAccountPolicy.Decide(true, false, false);

        Assert.Equal(ExternalAccountDecision.SignInKnownLogin, decision);
    }

    [Fact]
    public void Matching_email_does_not_link_an_existing_account()
    {
        var decision = ExternalAccountPolicy.Decide(false, true, false);

        Assert.Equal(ExternalAccountDecision.RejectEmailMatch, decision);
    }

    [Fact]
    public void Authenticated_user_can_link_a_free_provider()
    {
        var decision = ExternalAccountPolicy.Decide(false, true, true);

        Assert.Equal(ExternalAccountDecision.LinkToCurrentUser, decision);
    }

    [Fact]
    public void Provider_already_used_is_rejected_while_authenticated()
    {
        var decision = ExternalAccountPolicy.Decide(true, false, true);

        Assert.Equal(ExternalAccountDecision.ProviderAlreadyUsed, decision);
    }
}
