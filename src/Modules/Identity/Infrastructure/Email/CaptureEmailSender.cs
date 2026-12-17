using Editalize.Modules.Identity.Application;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Editalize.Modules.Identity.Infrastructure.Email;

public sealed class CaptureEmailSender : IEmailSender
{
    private readonly string _directory;
    private readonly ILogger<CaptureEmailSender> _logger;

    public CaptureEmailSender(IOptions<EmailOptions> options, IHostEnvironment environment, ILogger<CaptureEmailSender> logger)
    {
        var path = options.Value.CapturePath;
        _directory = string.IsNullOrWhiteSpace(path)
            ? ""
            : Path.IsPathRooted(path)
                ? path
                : Path.GetFullPath(Path.Combine(environment.ContentRootPath, path));
        _logger = logger;
    }

    public async Task SendAsync(EmailMessage message, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(_directory))
        {
            _logger.LogWarning("Falha na captura de e-mail. Pasta ausente. Assunto {Subject}.", message.Subject);
            throw new EmailDeliveryException();
        }

        Directory.CreateDirectory(_directory);
        var file = Path.Combine(_directory, $"{DateTimeOffset.UtcNow:yyyyMMddHHmmssfff}-{Guid.NewGuid():N}.txt");
        var body = $"Para: {message.To}{Environment.NewLine}Assunto: {message.Subject}{Environment.NewLine}{Environment.NewLine}{message.Text}";
        await File.WriteAllTextAsync(file, body, cancellationToken);
        _logger.LogInformation("E-mail capturado para teste. Assunto {Subject}.", message.Subject);
    }
}
