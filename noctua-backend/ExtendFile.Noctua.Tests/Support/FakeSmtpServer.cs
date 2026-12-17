using System.Net;
using System.Net.Sockets;
using System.Text;

namespace ExtendFile.Noctua.Tests.Support;

/// <summary>
/// Servidor SMTP mínimo, em memória, para testar o remetente de verdade (sem rede externa): aceita um envio por conexão,
/// guarda o login recebido e o conteúdo bruto da mensagem. Sem TLS.
/// </summary>
public sealed class FakeSmtpServer : IDisposable
{
    private readonly TcpListener _listener = new(IPAddress.Loopback, 0);
    private readonly CancellationTokenSource _cts = new();
    private readonly Task _loop;

    /// <summary>Quando verdadeiro, recusa o login com 535.</summary>
    public bool RejectLogin { get; init; }

    /// <summary>Falso: não anuncia AUTH (como o Gmail faz antes do STARTTLS).</summary>
    public bool AdvertiseAuth { get; init; } = true;

    public int Port => ((IPEndPoint)_listener.LocalEndpoint).Port;

    public string? Username { get; private set; }
    public string? Password { get; private set; }
    public string? MailFrom { get; private set; }
    public List<string> Recipients { get; } = [];
    public string? Data { get; private set; }

    public FakeSmtpServer()
    {
        _listener.Start();
        _loop = Task.Run(AcceptAsync);
    }

    private async Task AcceptAsync()
    {
        try
        {
            while (!_cts.IsCancellationRequested)
            {
                using var client = await _listener.AcceptTcpClientAsync(_cts.Token);
                await ServeAsync(client);
            }
        }
        catch (Exception exception) when (exception is OperationCanceledException or ObjectDisposedException or SocketException or IOException)
        {
            // Encerrado pelo teste.
        }
    }

    private async Task ServeAsync(TcpClient client)
    {
        using var stream = client.GetStream();
        using var reader = new StreamReader(stream, new UTF8Encoding(false));
        await using var writer = new StreamWriter(stream, new UTF8Encoding(false)) { NewLine = "\r\n", AutoFlush = true };

        await writer.WriteLineAsync("220 fake.local ESMTP pronto");
        while (await reader.ReadLineAsync(_cts.Token) is { } line)
        {
            var command = line.Split(' ', 2)[0].ToUpperInvariant();
            switch (command)
            {
                case "EHLO":
                    await writer.WriteLineAsync("250-fake.local");
                    if (AdvertiseAuth)
                        await writer.WriteLineAsync("250-AUTH PLAIN");
                    await writer.WriteLineAsync("250 8BITMIME");
                    break;
                case "AUTH":
                    if (RejectLogin)
                    {
                        await writer.WriteLineAsync("535 5.7.8 credenciais recusadas");
                        break;
                    }

                    // AUTH PLAIN <base64(\0usuario\0senha)>; sem credencial inline, o cliente a manda na linha seguinte.
                    var parts = line.Split(' ');
                    var token = parts.Length > 2 ? parts[2] : null;
                    if (token is null)
                    {
                        await writer.WriteLineAsync("334 ");
                        token = await reader.ReadLineAsync(_cts.Token);
                    }

                    var credentials = Encoding.UTF8.GetString(Convert.FromBase64String(token!)).Split('\0');
                    Username = credentials[1];
                    Password = credentials[2];
                    await writer.WriteLineAsync("235 2.7.0 autenticado");
                    break;
                case "MAIL":
                    MailFrom = line;
                    await writer.WriteLineAsync("250 ok");
                    break;
                case "RCPT":
                    Recipients.Add(line);
                    await writer.WriteLineAsync("250 ok");
                    break;
                case "DATA":
                    await writer.WriteLineAsync("354 envie");
                    var data = new StringBuilder();
                    while (await reader.ReadLineAsync(_cts.Token) is { } dataLine && dataLine != ".")
                        data.AppendLine(dataLine);
                    Data = data.ToString();
                    await writer.WriteLineAsync("250 2.0.0 aceito");
                    break;
                case "QUIT":
                    await writer.WriteLineAsync("221 tchau");
                    return;
                default:
                    await writer.WriteLineAsync("250 ok");
                    break;
            }
        }
    }

    public void Dispose()
    {
        _cts.Cancel();
        _listener.Stop();
        try
        {
            _loop.Wait(TimeSpan.FromSeconds(2));
        }
        catch (AggregateException)
        {
            // Encerrado pelo teste.
        }

        _cts.Dispose();
    }
}
