using ErrorOr;
using ExtendFile.Noctua.Domain.Interfaces.Services;
using ExtendFile.Noctua.Domain.Modules.Email.Constants;

namespace ExtendFile.Noctua.Tests.Support;

/// <summary>Troca o SMTP nos testes de integração: guarda o que seria enviado (e com qual conexão) e pode simular falha.</summary>
public sealed class RecordingEmailSender : IEmailSender
{
    private readonly object _gate = new();
    private readonly List<(SmtpConnection Connection, OutgoingEmail Email)> _sent = [];

    /// <summary>Quando preenchido, o envio falha com este motivo.</summary>
    public string? FailWith { get; set; }

    public IReadOnlyList<(SmtpConnection Connection, OutgoingEmail Email)> Sent
    {
        get { lock (_gate) return _sent.ToList(); }
    }

    public Task<ErrorOr<Success>> SendAsync(SmtpConnection connection, OutgoingEmail email, CancellationToken cancellationToken = default)
    {
        if (FailWith is not null)
            return Task.FromResult<ErrorOr<Success>>(EmailErrors.SendFailed(FailWith));

        lock (_gate)
            _sent.Add((connection, email));
        return Task.FromResult<ErrorOr<Success>>(Result.Success);
    }
}
