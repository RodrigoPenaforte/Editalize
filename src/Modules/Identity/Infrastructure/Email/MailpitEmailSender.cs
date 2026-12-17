using System.Net.Sockets;
using System.Text;
using Editalize.Modules.Identity.Application;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Editalize.Modules.Identity.Infrastructure.Email;

public sealed class MailpitEmailSender : IEmailSender
{
    private readonly EmailOptions _options;
    private readonly ILogger<MailpitEmailSender> _logger;

    public MailpitEmailSender(IOptions<EmailOptions> options, ILogger<MailpitEmailSender> logger)
    {
        _options = options.Value;
        _logger = logger;
    }

    public async Task SendAsync(EmailMessage message, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(_options.FromAddress))
        {
            _logger.LogWarning("Falha no envio pelo Mailpit. Remetente ausente. Assunto {Subject}.", message.Subject);
            throw new EmailDeliveryException();
        }

        try
        {
            await SendSmtpAsync(message, cancellationToken);
            _logger.LogInformation("E-mail entregue ao Mailpit. Assunto {Subject}.", message.Subject);
        }
        catch (EmailDeliveryException)
        {
            throw;
        }
        catch (Exception exception)
        {
            _logger.LogWarning(
                "Falha no envio pelo Mailpit. Tipo {ExceptionType}. Assunto {Subject}.",
                exception.GetType().Name,
                message.Subject);
            throw new EmailDeliveryException();
        }
    }

    private async Task SendSmtpAsync(EmailMessage message, CancellationToken cancellationToken)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(TimeSpan.FromSeconds(5));
        using var tcp = new TcpClient();
        await tcp.ConnectAsync(_options.Mailpit.Host, _options.Mailpit.Port, timeout.Token);
        await using var stream = tcp.GetStream();
        using var reader = new StreamReader(stream, Encoding.UTF8, leaveOpen: true);
        await using var writer = new StreamWriter(stream, new UTF8Encoding(false), leaveOpen: true)
        {
            NewLine = "\r\n",
            AutoFlush = true
        };

        await ExpectAsync(reader, "220", timeout.Token);
        await writer.WriteLineAsync("EHLO localhost");
        await ReadMultilineAsync(reader, "250", timeout.Token);
        await writer.WriteLineAsync($"MAIL FROM:<{_options.FromAddress}>");
        await ExpectAsync(reader, "250", timeout.Token);
        await writer.WriteLineAsync($"RCPT TO:<{message.To}>");
        await ExpectAsync(reader, "250", timeout.Token);
        await writer.WriteLineAsync("DATA");
        await ExpectAsync(reader, "354", timeout.Token);
        await writer.WriteLineAsync($"Subject: {EncodeHeader(message.Subject)}");
        await writer.WriteLineAsync("MIME-Version: 1.0");
        await writer.WriteLineAsync("Content-Type: text/plain; charset=utf-8");
        await writer.WriteLineAsync("Content-Transfer-Encoding: 8bit");
        await writer.WriteLineAsync();
        foreach (var line in message.Text.Replace("\r\n", "\n").Split('\n'))
        {
            await writer.WriteLineAsync(line.StartsWith('.') ? "." + line : line);
        }

        await writer.WriteLineAsync(".");
        await ExpectAsync(reader, "250", timeout.Token);
        await writer.WriteLineAsync("QUIT");
    }

    private static string EncodeHeader(string value)
    {
        if (value.All(character => character < 128))
        {
            return value;
        }

        return "=?UTF-8?B?" + Convert.ToBase64String(Encoding.UTF8.GetBytes(value)) + "?=";
    }

    private static async Task ExpectAsync(StreamReader reader, string code, CancellationToken cancellationToken)
    {
        var line = await reader.ReadLineAsync(cancellationToken);
        if (line is null || !line.StartsWith(code, StringComparison.Ordinal))
        {
            throw new InvalidOperationException("Resposta SMTP inesperada.");
        }
    }

    private static async Task ReadMultilineAsync(StreamReader reader, string code, CancellationToken cancellationToken)
    {
        while (true)
        {
            var line = await reader.ReadLineAsync(cancellationToken);
            if (line is null || !line.StartsWith(code, StringComparison.Ordinal))
            {
                throw new InvalidOperationException("Resposta SMTP inesperada.");
            }

            if (line.Length < 4 || line[3] != '-')
            {
                return;
            }
        }
    }
}
