using System.Reflection;
using Editalize.Modules.Identity.Application;

namespace Editalize.Modules.Identity.Infrastructure.Email;

public static class EmailTemplates
{
    public const string ConfirmEmail = "confirm-email";
    public const string ResetPassword = "reset-password";

    public static EmailMessage Render(string to, string templateName, string name, string link)
    {
        var assembly = typeof(EmailTemplates).Assembly;
        var resourceName = assembly.GetManifestResourceNames()
            .Single(name => name.EndsWith($".{templateName}.txt", StringComparison.Ordinal));
        using var stream = assembly.GetManifestResourceStream(resourceName)
            ?? throw new InvalidOperationException("Template de e-mail ausente.");
        using var reader = new StreamReader(stream);
        var content = reader.ReadToEnd().Replace("\r\n", "\n");
        var split = content.Split('\n', 2);
        var subject = split[0].StartsWith("Assunto:", StringComparison.Ordinal)
            ? split[0]["Assunto:".Length..].Trim()
            : "Editalize";
        var body = split.Length > 1 ? split[1].Trim() : "";
        body = body.Replace("{{name}}", name, StringComparison.Ordinal)
            .Replace("{{link}}", link, StringComparison.Ordinal);
        return new EmailMessage(to, subject, body);
    }
}
