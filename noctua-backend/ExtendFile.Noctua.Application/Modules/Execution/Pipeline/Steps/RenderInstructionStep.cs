using System.Text;
using ExtendFile.Noctua.Domain.Interfaces.Services;
using ExtendFile.Noctua.Domain.Modules.Automation.Services;
using ExtendFile.Noctua.Domain.Modules.Execution.Services;
using ExtendFile.Noctua.Domain.Modules.Secret.Services;

namespace ExtendFile.Noctua.Application.Modules.Execution.Pipeline.Steps;

/// <summary>
/// Monta a instrução final: variáveis, <c>{item}</c>, resultados de etapas anteriores, data/hora, segredos (lidos do cofre
/// agora, nunca em cache) e arquivos de contexto. O que vai para o log passa pelo mascaramento (RN-P10).
/// </summary>
public sealed class RenderInstructionStep : IStepPipelineStep
{
    private readonly ISecretResolver _secrets;

    public RenderInstructionStep(ISecretResolver secrets)
    {
        _secrets = secrets;
    }

    public async Task<StepOutcome?> ExecuteAsync(StepExecutionContext context, CancellationToken cancellationToken)
    {
        var request = context.Request;

        var secrets = await _secrets.ResolveAsync(SecretReferences.Extract(request.Step.Instruction), cancellationToken);
        if (secrets.IsError)
            return StepFailures.Configuration(context, secrets.FirstError.Description);

        var rendered = InstructionRenderer.Render(request.Step.Instruction, new RenderContext(
            (request.Definition.Variables ?? []).Select(v => v.Name).ToList(),
            request.Variables, request.Item, request.PreviousOutputs, context.LocalNow, secrets.Value));
        if (rendered.IsError)
            return StepFailures.Configuration(context, string.Join(" ", rendered.Errors.Select(e => e.Description)));

        var files = ReadContextFiles(context);
        if (files.IsError)
            return StepFailures.Configuration(context, files.FirstError.Description);

        context.Instruction = ContextAttachment.Append(rendered.Value + RedoSection(request.Redo), files.Value);
        context.Log.Add("instruction", new { text = context.Instruction, contextFiles = files.Value.Select(f => f.Name) });
        return null;
    }

    /// <summary>Refação (RN-S24): a saída que o revisor recusou e o comentário dele, para a nova passagem corrigir.</summary>
    private static string RedoSection(RedoContext? redo)
        => redo is null
            ? string.Empty
            : $"\n\n# Saída anterior\n{redo.PreviousOutput?.Summary}\n{redo.PreviousOutput?.FieldsJson}\n\n# Comentário do revisor\n{redo.ReviewerComment}\nRefaça a etapa levando o comentário em conta.";

    private static ErrorOr.ErrorOr<IReadOnlyList<(string Name, string Content)>> ReadContextFiles(StepExecutionContext context)
    {
        var names = context.Request.Step.ContextFiles ?? [];
        if (names.Count == 0)
            return new List<(string, string)>();

        if (context.Request.Step.WorkspaceId is null)
            return ErrorOr.Error.Validation("Step.ContextFiles", "Arquivos de contexto só funcionam em etapas com espaço de trabalho.");

        var files = new List<(string, string)>();
        var total = 0;
        foreach (var name in names)
        {
            var path = ResolveInside(context.WorkingDirectory, name);
            if (path is null)
                return ErrorOr.Error.Validation("Step.ContextFiles", $"O arquivo de contexto \"{name}\" está fora do espaço de trabalho.");
            if (!File.Exists(path))
                return ErrorOr.Error.Validation("Step.ContextFiles", $"O arquivo de contexto \"{name}\" não foi encontrado no espaço de trabalho.");

            var content = File.ReadAllText(path, Encoding.UTF8);
            total += Encoding.UTF8.GetByteCount(content);
            if (total > ContextAttachment.MaxBytes)
                return ErrorOr.Error.Validation("Step.ContextFiles",
                    $"Os arquivos de contexto passam de {ContextAttachment.MaxBytes / 1024} KB no total. Reduza ou troque por trechos menores.");

            files.Add((name, content));
        }

        return files;
    }

    /// <summary>O caminho dentro da pasta, depois de seguir links simbólicos; nulo se escapar dela (RN-P01).</summary>
    private static string? ResolveInside(string root, string file)
    {
        if (!ContextFilePolicy.IsInside(root, file))
            return null;

        var full = Path.GetFullPath(Path.IsPathRooted(file) ? file : Path.Combine(root, file));
        var real = File.Exists(full) ? new FileInfo(full).ResolveLinkTarget(returnFinalTarget: true)?.FullName ?? full : full;
        return ContextFilePolicy.IsInside(Path.GetFullPath(root), real) || IsRealInside(root, real) ? full : null;
    }

    private static bool IsRealInside(string root, string real)
    {
        var realRoot = new DirectoryInfo(Path.GetFullPath(root)).ResolveLinkTarget(returnFinalTarget: true)?.FullName ?? Path.GetFullPath(root);
        return ContextFilePolicy.IsInside(realRoot, real);
    }
}
