namespace Editalize.Modules.Identity.Application;

public sealed class AuthOptions
{
    public const string SectionName = "Auth";

    public string FrontendBaseUrl { get; set; } = "http://localhost:5173";

    public int RecoveryPermitLimit { get; set; } = 5;
}
