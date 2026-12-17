using System.Text;
using ExtendFile.Noctua.Domain.Interfaces.Services;
using ExtendFile.Noctua.Domain.Interfaces.UnitOfWork;
using ExtendFile.Noctua.Domain.Modules.Automation.Enums;
using ExtendFile.Noctua.Domain.Modules.Automation.ValueObjects;
using ExtendFile.Noctua.Domain.Modules.Claude.ValueObjects;
using ExtendFile.Noctua.Domain.Modules.Execution.Services.Conditions;
using ExtendFile.Noctua.Domain.Modules.Execution.ValueObjects;

namespace ExtendFile.Noctua.Application.Modules.Execution.Conditions;

/// <summary>
/// Pergunta ao Claude se a condição vale, com o retorno da etapa como contexto: 1 turno, nenhuma ferramenta e o perfil
/// padrão da instância (RN-S05). Resposta que não é claramente "sim" nem "não" é repetida uma vez; persistindo, a condição
/// é falsa e o motivo fica registrado. O consumo entra na etapa de origem.
/// </summary>
public sealed class NaturalLanguageConditionEvaluator : IConditionEvaluator
{
    public const int Attempts = 2;

    private static readonly string[] AllTools =
        ["Read", "Glob", "Grep", "LS", "Write", "Edit", "MultiEdit", "NotebookEdit", "Bash", "WebSearch", "WebFetch"];

    private readonly IClaudeCodeRunner _claude;
    private readonly IUnitOfWork _unitOfWork;

    public NaturalLanguageConditionEvaluator(IClaudeCodeRunner claude, IUnitOfWork unitOfWork)
    {
        _claude = claude;
        _unitOfWork = unitOfWork;
    }

    public ConditionKind Kind => ConditionKind.NaturalLanguage;

    public async Task<ConditionOutcome> EvaluateAsync(Condition condition, StepResultView result, CancellationToken cancellationToken)
    {
        var settings = await _unitOfWork.InstanceSettingsRepository.GetSnapshotAsync(cancellationToken);
        var profile = settings.DefaultModelProfileId is { } id ? await _unitOfWork.ModelProfileRepository.GetByIdAsync(id, cancellationToken) : null;

        var folder = Directory.CreateTempSubdirectory("noctua-condition-");
        StepUsage? usage = null;
        string? lastAnswer = null;

        try
        {
            for (var attempt = 1; attempt <= Attempts; attempt++)
            {
                var run = await AskAsync(condition.Question ?? string.Empty, result, folder.FullName, profile, attempt, cancellationToken);
                usage = Sum(usage, run.Usage);

                if (run.Failure is not null)
                    return new ConditionOutcome(false, $"Não foi possível avaliar a pergunta: {run.Failure}", usage);

                lastAnswer = run.Text;
                if (ParseAnswer(run.Text) is { } answer)
                    return new ConditionOutcome(answer, answer ? "o Claude respondeu sim" : "o Claude respondeu não", usage);
            }
        }
        finally
        {
            try
            {
                folder.Delete(recursive: true);
            }
            catch (IOException)
            {
                // Sobra na pasta temporária do sistema.
            }
        }

        return new ConditionOutcome(false, $"resposta ambígua depois de {Attempts} tentativas: \"{Trim(lastAnswer)}\"", usage);
    }

    /// <summary>"Sim"/"não" no começo da resposta, sem acento, pontuação ou caixa; qualquer outra coisa é ambígua.</summary>
    public static bool? ParseAnswer(string? text)
    {
        var first = (text ?? string.Empty).Trim().TrimStart('*', '"', '\'', '`', '#', ' ');
        var word = new string(first.TakeWhile(char.IsLetter).ToArray()).ToLowerInvariant();

        return word switch
        {
            "sim" or "s" => true,
            "nao" or "não" => false,
            _ => null
        };
    }

    private async Task<(string? Text, string? Failure, StepUsage? Usage)> AskAsync(
        string question, StepResultView result, string folder, Domain.Modules.ModelProfile.Aggregates.ModelProfile? profile,
        int attempt, CancellationToken cancellationToken)
    {
        var instruction = new StringBuilder()
            .AppendLine("Responda a pergunta abaixo com uma única palavra: SIM ou NAO. Não escreva mais nada.")
            .AppendLine(attempt > 1 ? "Sua resposta anterior não foi clara. Responda somente SIM ou NAO." : string.Empty)
            .AppendLine($"Pergunta: {question}")
            .AppendLine()
            .AppendLine("Resultado da etapa:")
            .AppendLine($"Resumo: {result.Output?.Summary}")
            .AppendLine($"Campos: {result.Output?.FieldsJson}")
            .ToString();

        var invocation = new ClaudeInvocation
        {
            WorkingDirectory = folder,
            Instruction = instruction,
            Timeout = TimeSpan.FromMinutes(5),
            Model = profile?.Model,
            Effort = profile?.Effort,
            MaxTurns = 1,
            DisallowedTools = AllTools
        };

        string? text = null;
        string? failure = null;
        StepUsage? usage = null;

        await foreach (var claudeEvent in _claude.RunAsync(invocation, cancellationToken))
        {
            switch (claudeEvent)
            {
                case ClaudeResult claudeResult:
                    text = claudeResult.Text;
                    break;
                case ClaudeUsage u:
                    usage = new StepUsage(u.DurationMs, u.InputTokens, u.OutputTokens, u.CacheReadTokens, u.CacheCreationTokens, null);
                    break;
                case ClaudeError error:
                    failure = error.Failure.Message;
                    break;
            }
        }

        return (text, failure, usage);
    }

    private static StepUsage? Sum(StepUsage? a, StepUsage? b)
        => a is null ? b : b is null ? a : new StepUsage(
            a.DurationMs + b.DurationMs, a.InputTokens + b.InputTokens, a.OutputTokens + b.OutputTokens,
            a.CacheReadTokens + b.CacheReadTokens, a.CacheCreationTokens + b.CacheCreationTokens, null);

    private static string Trim(string? text) => (text ?? string.Empty).Length <= 80 ? text ?? string.Empty : text![..80] + "…";
}
