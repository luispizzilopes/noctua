using ExtendFile.Noctua.Domain.Modules.Execution.Enums;

namespace ExtendFile.Noctua.Domain.Modules.Execution.Entities;

/// <summary>
/// A espera de um callback de uma etapa HTTP com callback (RN-H30 a RN-H44). Existe antes do envio da requisição inicial, para um
/// callback rapidíssimo encontrá-la (<see cref="Accepted"/> diz se a inicial já foi aceita). Guarda só o <b>hash</b> do token: o
/// valor é derivado do <see cref="Id"/> com a chave local e nunca vai para o banco. Consumir, expirar e cancelar partem de
/// <see cref="CallbackStatus.Pending"/>; quem muda primeiro vence (a versão do <c>Run</c> serializa quem chega junto).
/// </summary>
public class CallbackWait
{
    public const int SummaryMaxLength = 500;

    public Guid Id { get; private set; }
    public Guid StepRunId { get; private set; }
    public string StepKey { get; private set; } = string.Empty;
    public int? ItemIndex { get; private set; }

    /// <summary>A refação da etapa (RN-S24) é outra espera, com outro token.</summary>
    public int Revision { get; private set; }
    public string TokenHash { get; private set; } = string.Empty;
    public CallbackStatus Status { get; private set; }
    public DateTime CreatedAtUtc { get; private set; }
    public DateTime ExpiresAtUtc { get; private set; }
    public int Extensions { get; private set; }

    /// <summary>Quantas prorrogações a etapa permite; copiada da definição ao abrir a espera, como a política da aprovação (RN-A09).</summary>
    public int MaxExtensions { get; private set; }

    /// <summary>Ao vencer, a execução segue com <c>sem_resposta</c> em vez de expirar (RN-H32); copiada da definição.</summary>
    public bool FollowOnExpire { get; private set; }
    public DateTime? WarnedAtUtc { get; private set; }

    /// <summary>A requisição inicial foi aceita: só então o callback retoma a execução e a inicial nunca mais é reenviada (RN-H31).</summary>
    public bool Accepted { get; private set; }

    public DateTime? ConsumedAtUtc { get; private set; }

    /// <summary>O que chegou (<see cref="ValueObjects.CallbackPayload"/> em JSON); apagado com o log (RN-E11) ou se a inicial for recusada.</summary>
    public string? PayloadJson { get; private set; }
    public bool ReceivedManually { get; private set; }
    public string? ReceivedBy { get; private set; }

    private CallbackWait() { }

    internal CallbackWait(Guid id, Guid stepRunId, string stepKey, int? itemIndex, int revision, string tokenHash, DateTime expiresAtUtc, int maxExtensions, bool followOnExpire, DateTime nowUtc)
    {
        Id = id;
        StepRunId = stepRunId;
        StepKey = stepKey;
        ItemIndex = itemIndex;
        Revision = revision;
        TokenHash = tokenHash;
        Status = CallbackStatus.Pending;
        CreatedAtUtc = nowUtc;
        ExpiresAtUtc = expiresAtUtc;
        MaxExtensions = maxExtensions;
        FollowOnExpire = followOnExpire;
    }

    /// <summary>Pendente e dentro do prazo: o único estado em que o token vale (RN-H36).</summary>
    public bool IsOpen(DateTime nowUtc) => Status == CallbackStatus.Pending && ExpiresAtUtc > nowUtc;

    /// <summary>Uma nova tentativa da requisição inicial é outra passagem pela etapa, mas a mesma espera e o mesmo token (RN-H30).</summary>
    internal void Rebind(Guid stepRunId) => StepRunId = stepRunId;

    /// <summary>A inicial foi aceita: o prazo passa a contar daqui (RN-H32). Só na primeira vez.</summary>
    internal void MarkAccepted(DateTime nowUtc, TimeSpan deadline)
    {
        if (Accepted)
            return;

        Accepted = true;
        ExpiresAtUtc = nowUtc + deadline;
    }

    internal bool Consume(string payloadJson, DateTime nowUtc, bool manual, string? by)
    {
        if (!IsOpen(nowUtc))
            return false;

        Status = CallbackStatus.Consumed;
        ConsumedAtUtc = nowUtc;
        PayloadJson = payloadJson;
        ReceivedManually = manual;
        ReceivedBy = by;
        return true;
    }

    internal bool Expire()
    {
        if (Status != CallbackStatus.Pending)
            return false;

        Status = CallbackStatus.Expired;
        return true;
    }

    /// <summary>Cancelar (execução cancelada, inicial recusada) invalida o token e descarta o que tenha chegado (RN-H31, RN-H39).</summary>
    internal bool Cancel()
    {
        if (Status is CallbackStatus.Cancelled or CallbackStatus.Expired || (Status == CallbackStatus.Consumed && Accepted))
            return false;

        Status = CallbackStatus.Cancelled;
        PayloadJson = null;
        return true;
    }

    internal void Extend(DateTime newExpiresAtUtc)
    {
        ExpiresAtUtc = newExpiresAtUtc;
        Extensions++;
        WarnedAtUtc = null;
    }

    internal void MarkWarned(DateTime nowUtc) => WarnedAtUtc = nowUtc;

    /// <summary>O que a etapa precisa saber da espera ao rodar (RN-H31).</summary>
    public ValueObjects.CallbackState ToState() => new(Id, Accepted, Status, ExpiresAtUtc, PayloadJson, ReceivedManually, ReceivedBy);

    internal void ClearPayload() => PayloadJson = null;
}
