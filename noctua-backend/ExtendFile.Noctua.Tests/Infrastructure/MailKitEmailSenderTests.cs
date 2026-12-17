using ExtendFile.Noctua.Domain.Interfaces.Services;
using ExtendFile.Noctua.Domain.Modules.Email.Enums;
using ExtendFile.Noctua.Infrastructure.Logger;
using ExtendFile.Noctua.Infrastructure.Services.Email;
using ExtendFile.Noctua.Tests.Support;
using MimeKit;
using Serilog;

namespace ExtendFile.Noctua.Tests.Infrastructure;

/// <summary>O remetente real (MailKit) conversando SMTP de verdade com um servidor falso local.</summary>
public class MailKitEmailSenderTests
{
    private static MailKitEmailSender Sender() => new(new LoggerManager(new LoggerConfiguration().CreateLogger()));

    private static SmtpConnection Connection(int port, string? username = "robo", string? password = "s3nh4-Secreta")
        => new("127.0.0.1", port, EmailSecurity.None, username, password, "robo@exemplo.com", "Robô Noctua");

    private static MimeMessage Parse(FakeSmtpServer server)
        => MimeMessage.Load(new MemoryStream(System.Text.Encoding.UTF8.GetBytes(server.Data!)));

    [Fact]
    public async Task Sends_a_plain_text_message_with_login_sender_recipients_and_utf8_subject()
    {
        using var server = new FakeSmtpServer();

        var result = await Sender().SendAsync(
            Connection(server.Port),
            new OutgoingEmail(["ana@exemplo.com", "bia@exemplo.com"], "Resumo diário — Concluída", "Olá, tudo certo.", EmailFormat.PlainText));

        Assert.False(result.IsError, string.Join("; ", result.ErrorsOrEmptyList.Select(e => e.Description)));
        Assert.Equal("robo", server.Username);
        Assert.Equal("s3nh4-Secreta", server.Password);
        Assert.Contains("robo@exemplo.com", server.MailFrom);
        Assert.Equal(2, server.Recipients.Count);
        Assert.Contains("ana@exemplo.com", server.Recipients[0]);
        Assert.Contains("bia@exemplo.com", server.Recipients[1]);

        var message = Parse(server);
        Assert.Equal("Resumo diário — Concluída", message.Subject);
        Assert.Equal("Robô Noctua", message.From.Mailboxes.Single().Name);
        Assert.Equal("Olá, tudo certo.", message.TextBody!.Trim());
        Assert.Null(message.HtmlBody);
    }

    [Fact]
    public async Task Sends_html_with_the_html_content_type()
    {
        using var server = new FakeSmtpServer();

        var result = await Sender().SendAsync(
            Connection(server.Port), new OutgoingEmail(["ana@exemplo.com"], "Oi", "<h1>Olá</h1>", EmailFormat.Html));

        Assert.False(result.IsError);

        var message = Parse(server);
        Assert.Equal("<h1>Olá</h1>", message.HtmlBody!.Trim());
        Assert.Null(message.TextBody);
    }

    [Fact]
    public async Task An_account_without_login_sends_without_authenticating()
    {
        using var server = new FakeSmtpServer();

        var result = await Sender().SendAsync(
            Connection(server.Port, username: null, password: null), new OutgoingEmail(["ana@exemplo.com"], "Oi", "texto", EmailFormat.PlainText));

        Assert.False(result.IsError);
        Assert.Null(server.Username);
    }

    [Fact]
    public async Task A_refused_login_is_reported_in_portuguese_without_leaking_the_password()
    {
        using var server = new FakeSmtpServer { RejectLogin = true };

        var result = await Sender().SendAsync(
            Connection(server.Port), new OutgoingEmail(["ana@exemplo.com"], "Oi", "texto", EmailFormat.PlainText));

        Assert.True(result.IsError);
        var error = result.FirstError;
        Assert.Equal("Email.SendFailed", error.Code);
        Assert.Contains("recusou o usuário ou a senha", error.Description);
        Assert.DoesNotContain("s3nh4-Secreta", error.Description);
    }

    [Fact]
    public async Task A_server_that_is_not_listening_is_reported_as_unreachable()
    {
        int freePort;
        using (var probe = new System.Net.Sockets.TcpListener(System.Net.IPAddress.Loopback, 0))
        {
            probe.Start();
            freePort = ((System.Net.IPEndPoint)probe.LocalEndpoint).Port;
        }

        var result = await Sender().SendAsync(
            Connection(freePort), new OutgoingEmail(["ana@exemplo.com"], "Oi", "texto", EmailFormat.PlainText));

        Assert.True(result.IsError);
        Assert.Contains($"não foi possível conectar a 127.0.0.1:{freePort}", result.FirstError.Description);
    }

    [Fact]
    public async Task An_invalid_recipient_is_refused_before_connecting()
    {
        var result = await Sender().SendAsync(
            Connection(1), new OutgoingEmail(["isto não é e-mail"], "Oi", "texto", EmailFormat.PlainText));

        Assert.True(result.IsError);
        Assert.Contains("inválido", result.FirstError.Description);
    }

    [Fact]
    public async Task Login_over_a_plain_connection_to_a_server_without_auth_explains_to_use_a_secure_one()
    {
        using var server = new FakeSmtpServer { AdvertiseAuth = false };

        var result = await Sender().SendAsync(
            Connection(server.Port), new OutgoingEmail(["ana@exemplo.com"], "Oi", "texto", EmailFormat.PlainText));

        Assert.True(result.IsError);
        Assert.Contains("STARTTLS", result.FirstError.Description);
    }
}
