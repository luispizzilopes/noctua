using ErrorOr;
using ExtendFile.Noctua.BuildingBlocks.Common.Class.AggregateRoot;
using ExtendFile.Noctua.Domain.Modules.AutomationAssistant.Constants;
using ExtendFile.Noctua.Domain.Modules.AutomationAssistant.Entities;
using ExtendFile.Noctua.Domain.Modules.AutomationAssistant.Enums;

namespace ExtendFile.Noctua.Domain.Modules.AutomationAssistant.Aggregates;

/// <summary>
/// Conversa gravada com o assistente (RN-I14 a RN-I19). Guarda as mensagens, o alvo (criar ou editar uma automação) e o estado
/// de cada proposta. Aplicar uma proposta é reivindicado aqui, com a versão do agregado como trava otimista: duas confirmações
/// concorrentes nunca vencem as duas (RN-I17).
/// </summary>
public class AssistantConversation : AggregateRoot<Guid>
{
    public const int TitleMaxLength = 120;
    public const int MaxMessages = 24;
    public const int MaxConversationChars = 20_000;
    public const string DefaultTitle = "Nova conversa";

    /// <summary>Uma aplicação que não terminou em 2 minutos é tratada como abandonada (processo caiu) e pode ser reivindicada de novo.</summary>
    public static readonly TimeSpan ApplyingTimeout = TimeSpan.FromMinutes(2);

    private readonly List<AssistantMessage> _messages = [];

    public string Title { get; private set; } = DefaultTitle;

    /// <summary>A automação que a conversa edita; vazio enquanto a conversa é de criação (RN-I15).</summary>
    public Guid? TargetAutomationId { get; private set; }

    /// <summary>Caminhos já validados (chave → caminho) em JSON; são validados de novo a cada resposta (RN-I04).</summary>
    public string PathsJson { get; private set; } = "[]";

    public DateTime CreatedAtUtc { get; private set; }
    public DateTime UpdatedAtUtc { get; private set; }

    public IReadOnlyList<AssistantMessage> Messages => _messages;

    private AssistantConversation() { }

    public static AssistantConversation Create(Guid? targetAutomationId, DateTime nowUtc)
        => new()
        {
            Id = Guid.NewGuid(),
            TargetAutomationId = targetAutomationId,
            CreatedAtUtc = nowUtc,
            UpdatedAtUtc = nowUtc
        };

    public ErrorOr<Success> Rename(string title, DateTime nowUtc)
    {
        var trimmed = title?.Trim() ?? string.Empty;
        if (trimmed.Length is 0 or > TitleMaxLength)
            return AssistantConversationErrors.TitleInvalid;

        Title = trimmed;
        UpdatedAtUtc = nowUtc;
        return Result.Success;
    }

    /// <summary>O alvo definido na criação da conversa (atalho do editor) só muda antes da primeira mensagem (RN-I15).</summary>
    public ErrorOr<Success> ChangeTarget(Guid? automationId, DateTime nowUtc)
    {
        if (_messages.Count > 0 && automationId != TargetAutomationId)
            return AssistantConversationErrors.TargetLocked;

        TargetAutomationId = automationId;
        UpdatedAtUtc = nowUtc;
        return Result.Success;
    }

    /// <summary>
    /// O Claude identificou, pela conversa, a automação que a pessoa quer editar (RN-I15). Só vale com o alvo ainda vazio. As propostas
    /// pendentes de antes nasceram como criação, sem o alvo, e deixam de poder ser aplicadas.
    /// </summary>
    public ErrorOr<Success> AssignInferredTarget(Guid automationId, DateTime nowUtc)
    {
        if (TargetAutomationId == automationId)
            return Result.Success;
        if (TargetAutomationId is not null)
            return AssistantConversationErrors.TargetLocked;

        TargetAutomationId = automationId;
        foreach (var pending in _messages.Where(m => m.ProposalState == ProposalState.Pending))
            pending.Supersede();
        UpdatedAtUtc = nowUtc;
        return Result.Success;
    }

    public void SetPaths(string pathsJson, DateTime nowUtc)
    {
        PathsJson = pathsJson;
        UpdatedAtUtc = nowUtc;
    }

    /// <summary>Cabe mais uma mensagem do usuário (e a resposta) dentro dos limites da RN-I01?</summary>
    public ErrorOr<Success> CheckCanSend(string userContent)
        => _messages.Count + 1 > MaxMessages || _messages.Sum(m => m.Content.Length) + userContent.Length > MaxConversationChars
            ? AssistantConversationErrors.TooLong
            : Result.Success;

    /// <summary>
    /// Grava a mensagem do usuário e a resposta do Claude juntas (RN-I14). Uma proposta nova substitui a pendente anterior (RN-I16).
    /// A primeira mensagem dá o título.
    /// </summary>
    public ErrorOr<AssistantMessage> AddExchange(string userContent, string replyText, string replyJson, bool hasProposal, DateTime nowUtc)
    {
        var allowed = CheckCanSend(userContent);
        if (allowed.IsError)
            return allowed.Errors;

        if (_messages.Count == 0)
            Title = TitleFrom(userContent);

        if (hasProposal)
        {
            foreach (var previous in _messages.Where(m => m.ProposalState == ProposalState.Pending))
                previous.Supersede();
        }

        _messages.Add(AssistantMessage.Create(Id, _messages.Count + 1, AssistantMessageRole.User, userContent, null, false, nowUtc));
        var reply = AssistantMessage.Create(Id, _messages.Count + 1, AssistantMessageRole.Assistant, replyText, replyJson, hasProposal, nowUtc);
        _messages.Add(reply);
        UpdatedAtUtc = nowUtc;
        return reply;
    }

    public ErrorOr<Success> Discard(Guid messageId, DateTime nowUtc)
    {
        var message = Find(messageId);
        if (message is null)
            return AssistantConversationErrors.ProposalNotFound;
        if (message.ProposalState != ProposalState.Pending)
            return StateError(message);

        message.Discard();
        UpdatedAtUtc = nowUtc;
        return Result.Success;
    }

    /// <summary>Reivindica a proposta para aplicar (RN-I17). Só a proposta pendente pode ser reivindicada.</summary>
    public ErrorOr<Success> BeginApply(Guid messageId, DateTime nowUtc)
    {
        var message = Find(messageId);
        if (message is null)
            return AssistantConversationErrors.ProposalNotFound;

        var abandoned = message.ProposalState == ProposalState.Applying && nowUtc - message.ApplyingAtUtc > ApplyingTimeout;
        if (message.ProposalState != ProposalState.Pending && !abandoned)
            return StateError(message);

        message.BeginApply(nowUtc);
        UpdatedAtUtc = nowUtc;
        return Result.Success;
    }

    /// <summary>A aplicação terminou: a proposta fica aplicada e uma conversa de criação passa a editar a automação criada (RN-I15).</summary>
    public void CompleteApply(Guid messageId, Guid automationId, DateTime nowUtc)
    {
        Find(messageId)?.CompleteApply(automationId, nowUtc);
        TargetAutomationId ??= automationId;
        UpdatedAtUtc = nowUtc;
    }

    /// <summary>A aplicação falhou: nada foi criado e a proposta volta a poder ser confirmada.</summary>
    public void AbortApply(Guid messageId, DateTime nowUtc)
    {
        var message = Find(messageId);
        if (message?.ProposalState == ProposalState.Applying)
            message.AbortApply();
        UpdatedAtUtc = nowUtc;
    }

    public AssistantMessage? Find(Guid messageId) => _messages.FirstOrDefault(m => m.Id == messageId);

    private static Error StateError(AssistantMessage message) => message.ProposalState switch
    {
        ProposalState.Applied => AssistantConversationErrors.AlreadyApplied,
        ProposalState.Applying => AssistantConversationErrors.BeingApplied,
        ProposalState.None => AssistantConversationErrors.ProposalNotFound,
        _ => AssistantConversationErrors.NotPending
    };

    private static string TitleFrom(string content)
    {
        var line = content.Trim().Split('\n', 2)[0].Trim();
        if (line.Length == 0)
            return DefaultTitle;
        return line.Length <= 60 ? line : line[..59].TrimEnd() + "…";
    }
}
