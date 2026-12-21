using ErrorOr;
using ExtendFile.Noctua.Domain.Interfaces.Services;
using ExtendFile.Noctua.Domain.Modules.Claude.Enums;
using ExtendFile.Noctua.Domain.Modules.Claude.ValueObjects;

namespace ExtendFile.Noctua.Tests.Support;

/// <summary>
/// <see cref="IClaudeCodeRunner"/> roteirizado: cada chamada devolve a lista de eventos da vez (a última se repete) e
/// guarda a invocação recebida. Para cenários que o CLI falso não alcança com facilidade (limite de uso, troca de modelo,
/// retorno inválido repetido); nunca chama o Claude de verdade.
/// </summary>
public sealed class ScriptedClaudeRunner : IClaudeCodeRunner
{
    private readonly object _gate = new();
    private readonly List<Func<ClaudeInvocation, IReadOnlyList<ClaudeEvent>>> _script = [];

    public List<ClaudeInvocation> Invocations { get; } = [];

    public ClaudeAccessMode AccessMode { get; set; } = ClaudeAccessMode.Account;

    public static IReadOnlyList<ClaudeEvent> Reply(string text, string sessionId = "sessao-1", string model = "claude-sonnet-5-5") =>
    [
        new ClaudeStarted(false),
        new ClaudeUsage(model, 1500, 100, 50, 0, 0, 0.02m, 1),
        new ClaudeResult(text, false, sessionId)
    ];

    public static IReadOnlyList<ClaudeEvent> Fail(ClaudeFailure failure) => [new ClaudeStarted(false), new ClaudeError(failure)];

    /// <summary>Texto com o bloco de retorno no formato do contrato.</summary>
    public static string Block(string json, string intro = "Feito.") => $"{intro}\n```noctua-result\n{json}\n```";

    public ScriptedClaudeRunner Then(IReadOnlyList<ClaudeEvent> events) => Then(_ => events);

    public ScriptedClaudeRunner Then(Func<ClaudeInvocation, IReadOnlyList<ClaudeEvent>> reply)
    {
        lock (_gate)
            _script.Add(reply);
        return this;
    }

    public async IAsyncEnumerable<ClaudeEvent> RunAsync(
        ClaudeInvocation invocation, [System.Runtime.CompilerServices.EnumeratorCancellation] CancellationToken cancellationToken = default)
    {
        Func<ClaudeInvocation, IReadOnlyList<ClaudeEvent>> reply;
        lock (_gate)
        {
            Invocations.Add(invocation);
            reply = _script.Count == 0
                ? _ => Reply(Block("{\"status\":\"sucesso\",\"resumo\":\"ok\",\"conteudo\":\"ok\"}"))
                : _script[Math.Min(Invocations.Count, _script.Count) - 1];
        }

        var events = reply(invocation);

        // Como o runner de verdade: cancelado, o stream termina com a falha "cancelada" em vez de lançar.
        if (cancellationToken.IsCancellationRequested)
        {
            yield return new ClaudeError(new ClaudeFailure(ClaudeFailureKind.Cancelled, "Cancelada."));
            yield break;
        }

        foreach (var claudeEvent in events)
            yield return claudeEvent;

        await Task.CompletedTask;
    }

    public Task<ErrorOr<ClaudeEnvironmentStatus>> GetStatusAsync(CancellationToken cancellationToken = default)
        => Task.FromResult<ErrorOr<ClaudeEnvironmentStatus>>(new ClaudeEnvironmentStatus(true, "2.1.287", AccessMode, true, null));

    public Task<IReadOnlyList<string>> ListModelsAsync(CancellationToken cancellationToken = default)
        => Task.FromResult<IReadOnlyList<string>>([]);

    public Task<ErrorOr<IReadOnlyList<McpServerInfo>>> ListMcpServersAsync(CancellationToken cancellationToken = default)
        => Task.FromResult(ErrorOrFactory.From((IReadOnlyList<McpServerInfo>)Array.Empty<McpServerInfo>()));

    public Task<ErrorOr<ClaudeModelTestResult>> TestModelAsync(string model, CancellationToken cancellationToken = default)
        => Task.FromResult<ErrorOr<ClaudeModelTestResult>>(new ClaudeModelTestResult(true, model, "ok"));
}
