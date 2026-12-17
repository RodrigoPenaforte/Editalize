using System.Net.Http.Json;
using Editalize.Modules.Identity.Application;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Editalize.Modules.Identity.Infrastructure.Email;

public sealed class BrevoEmailSender : IEmailSender
{
    private readonly HttpClient _http;
    private readonly EmailOptions _options;
    private readonly ILogger<BrevoEmailSender> _logger;

    public BrevoEmailSender(HttpClient http, IOptions<EmailOptions> options, ILogger<BrevoEmailSender> logger)
    {
        _http = http;
        _options = options.Value;
        _logger = logger;
    }

    public async Task SendAsync(EmailMessage message, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(_options.Brevo.ApiKey) || string.IsNullOrWhiteSpace(_options.FromAddress))
        {
            _logger.LogWarning("Falha no envio pela Brevo. Configuração incompleta. Assunto {Subject}.", message.Subject);
            throw new EmailDeliveryException();
        }

        using var request = new HttpRequestMessage(HttpMethod.Post, "v3/smtp/email");
        request.Headers.TryAddWithoutValidation("api-key", _options.Brevo.ApiKey);
        request.Content = JsonContent.Create(new
        {
            sender = new { name = _options.FromName, email = _options.FromAddress },
            to = new[] { new { email = message.To } },
            subject = message.Subject,
            textContent = message.Text
        });

        HttpResponseMessage response;
        try
        {
            response = await _http.SendAsync(request, cancellationToken);
        }
        catch (Exception exception)
        {
            _logger.LogWarning(
                "Falha no envio pela Brevo. Tipo {ExceptionType}. Assunto {Subject}.",
                exception.GetType().Name,
                message.Subject);
            throw new EmailDeliveryException();
        }

        if (!response.IsSuccessStatusCode)
        {
            _logger.LogWarning(
                "Falha no envio pela Brevo. Status {StatusCode}. Assunto {Subject}.",
                (int)response.StatusCode,
                message.Subject);
            throw new EmailDeliveryException();
        }

        _logger.LogInformation("E-mail aceito pela Brevo. Assunto {Subject}.", message.Subject);
    }
}
