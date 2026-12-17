using Editalize.Modules.Identity.Application;
using Editalize.Modules.Identity.Infrastructure.Email;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace Editalize.Modules.Tests;

public class EmailDeliveryTests
{
    [Fact]
    public void Confirmation_template_includes_the_link_and_the_name()
    {
        var message = EmailTemplates.Render(
            "pessoa@editalize.test",
            EmailTemplates.ConfirmEmail,
            "Ana",
            "http://localhost:5173/confirmar-email?userId=1&code=codigo-de-teste");

        Assert.Equal("Confirme seu e-mail no Editalize", message.Subject);
        Assert.Contains("Ana", message.Text);
        Assert.Contains("codigo-de-teste", message.Text);
        Assert.DoesNotContain("{{link}}", message.Text);
    }

    [Fact]
    public void Reset_template_includes_the_link_and_the_name()
    {
        var message = EmailTemplates.Render(
            "pessoa@editalize.test",
            EmailTemplates.ResetPassword,
            "Ana",
            "http://localhost:5173/redefinir-senha?userId=1&code=codigo-de-teste");

        Assert.Equal("Redefinição de senha do Editalize", message.Subject);
        Assert.Contains("Ana", message.Text);
        Assert.Contains("codigo-de-teste", message.Text);
    }

    [Fact]
    public async Task Mailpit_failure_does_not_expose_the_message()
    {
        var sender = new MailpitEmailSender(Options.Create(new EmailOptions
        {
            FromAddress = "editalize@localhost",
            FromName = "Editalize",
            Mailpit = new MailpitOptions { Host = "127.0.0.1", Port = 1 }
        }), NullLogger<MailpitEmailSender>.Instance);

        var exception = await Assert.ThrowsAsync<EmailDeliveryException>(() => sender.SendAsync(
            new EmailMessage("pessoa@editalize.test", "Confirme seu e-mail no Editalize", "link secreto codigo-de-teste"),
            CancellationToken.None));

        Assert.DoesNotContain("codigo-de-teste", exception.Message);
        Assert.DoesNotContain("pessoa@editalize.test", exception.Message);
    }

    [Fact]
    public async Task Brevo_without_api_key_fails_before_calling_the_network()
    {
        var handler = new RecordingHandler();
        var sender = new BrevoEmailSender(
            new HttpClient(handler) { BaseAddress = new Uri("https://api.brevo.com/") },
            Options.Create(new EmailOptions { FromAddress = "editalize@localhost", Brevo = new BrevoOptions { ApiKey = "" } }),
            NullLogger<BrevoEmailSender>.Instance);

        var exception = await Assert.ThrowsAsync<EmailDeliveryException>(() => sender.SendAsync(
            new EmailMessage("pessoa@editalize.test", "Redefinição de senha do Editalize", "link secreto codigo-de-teste"),
            CancellationToken.None));

        Assert.Null(handler.Request);
        Assert.DoesNotContain("codigo-de-teste", exception.Message);
    }

    [Fact]
    public async Task Brevo_error_hides_the_key_and_the_link()
    {
        var handler = new RecordingHandler { StatusCode = System.Net.HttpStatusCode.Unauthorized };
        var sender = new BrevoEmailSender(
            new HttpClient(handler) { BaseAddress = new Uri("https://api.brevo.com/") },
            Options.Create(new EmailOptions
            {
                FromAddress = "editalize@localhost",
                FromName = "Editalize",
                Brevo = new BrevoOptions { ApiKey = "chave-de-teste" }
            }),
            NullLogger<BrevoEmailSender>.Instance);

        var exception = await Assert.ThrowsAsync<EmailDeliveryException>(() => sender.SendAsync(
            new EmailMessage("pessoa@editalize.test", "Redefinição de senha do Editalize", "link secreto codigo-de-teste"),
            CancellationToken.None));

        Assert.Equal("chave-de-teste", handler.ApiKey);
        Assert.DoesNotContain("chave-de-teste", exception.Message);
        Assert.DoesNotContain("codigo-de-teste", exception.Message);
    }

    private sealed class RecordingHandler : HttpMessageHandler
    {
        public HttpRequestMessage? Request { get; private set; }

        public string? ApiKey { get; private set; }

        public System.Net.HttpStatusCode StatusCode { get; init; } = System.Net.HttpStatusCode.Created;

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Request = request;
            if (request.Headers.TryGetValues("api-key", out var values))
            {
                ApiKey = values.Single();
            }

            return Task.FromResult(new HttpResponseMessage(StatusCode));
        }
    }
}
