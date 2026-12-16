using System.Text.Json;
using Asp.Versioning;
using ErrorOr;
using ExtendFile.Noctua.Application.Modules.Portability.Commands.AnalyzeImport;
using ExtendFile.Noctua.Application.Modules.Portability.Commands.ConfirmImport;
using ExtendFile.Noctua.Application.Modules.Portability.Format;
using ExtendFile.Noctua.Application.Modules.Portability.Queries.ExportPackage;
using ExtendFile.Noctua.Application.Modules.Portability.Requests;
using ExtendFile.Noctua.Application.Modules.Portability.Responses;
using ExtendFile.Noctua.Domain.Modules.Automation.Services;
using ExtendFile.Noctua.Presentation.Extensions;
using MediatR;
using Microsoft.AspNetCore.Mvc;

namespace ExtendFile.Noctua.Presentation.Controllers.V1;

[Route("api/v{version:apiVersion}/portability")]
[ApiVersion("1.0")]
[ApiController]
public class PortabilityController : ControllerBase
{
    private readonly IMediator _mediator;

    public PortabilityController(IMediator mediator) => _mediator = mediator;

    /// <summary>
    /// Exporta automações, perfis de modelo e estruturas de quadros em um arquivo <c>.noctua.json</c> para baixar
    /// (<c>Content-Disposition: attachment</c>). Nunca leva segredos, histórico, tarefas, caminhos da máquina nem
    /// identificadores internos; espaços de trabalho e segredos viram pendências. Com <c>includeDependencies</c>,
    /// inclui os perfis usados e a estrutura dos quadros de destino.
    /// </summary>
    [HttpPost("export")]
    [ProducesResponseType(typeof(FileContentResult), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> Export([FromBody] ExportPackageRequest request, CancellationToken cancellationToken)
    {
        var result = await _mediator.Send(new ExportPackageQuery(request), cancellationToken);
        return result.IsError
            ? result.ToActionResult(this)
            : File(result.Value.Content, "application/json", result.Value.FileName);
    }

    // Margem sobre o limite do arquivo para o envelope do multipart; o tamanho do arquivo em si é conferido pelo leitor.
    private const long MaxRequestBytes = PortabilityFormat.MaxFileBytes + 64 * 1024;

    /// <summary>
    /// Fase 1 da importação: lê e valida o arquivo (<c>multipart</c>, campo <c>file</c>) com as mesmas regras do cadastro
    /// <b>sem gravar nada</b> e devolve o resumo completo para revisão (etapas, instruções, permissões, comandos, sites,
    /// integrações, modo "sem restrições", pendências, conflitos) e o <c>analysisHash</c> que a confirmação exige.
    /// Arquivo malformado, inválido ou de versão de formato mais nova que a suportada é recusado com os problemas listados.
    /// </summary>
    [HttpPost("import/analyze")]
    [Consumes("multipart/form-data")]
    [RequestSizeLimit(MaxRequestBytes)]
    [RequestFormLimits(MultipartBodyLengthLimit = MaxRequestBytes)]
    [ProducesResponseType(typeof(ImportAnalysisResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> AnalyzeImport(IFormFile? file, CancellationToken cancellationToken)
    {
        if (file is null || file.Length == 0)
            return Invalid("file", "Envie o arquivo a importar no campo \"file\".");

        var result = await _mediator.Send(new AnalyzeImportCommand(await ReadAsync(file, cancellationToken)), cancellationToken);
        return result.ToActionResult(this);
    }

    /// <summary>
    /// Fase 2 da importação: recebe o <b>mesmo arquivo</b>, o <c>analysisHash</c> da análise e as <c>decisions</c> (JSON) por
    /// conflito de nome — criar cópia (<c>Copy</c>, com <c>newName</c>) ou substituir (<c>Replace</c>); perfis e quadros
    /// reaproveitam o existente por padrão (<c>UseExisting</c>). Hash diferente é recusado. Tudo é gravado em um só commit; toda
    /// automação entra como Rascunho, com as pendências registradas.
    /// </summary>
    [HttpPost("import/confirm")]
    [Consumes("multipart/form-data")]
    [RequestSizeLimit(MaxRequestBytes)]
    [RequestFormLimits(MultipartBodyLengthLimit = MaxRequestBytes)]
    [ProducesResponseType(typeof(ImportResultResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> ConfirmImport([FromForm] ConfirmImportForm form, CancellationToken cancellationToken)
    {
        if (form.File is null || form.File.Length == 0)
            return Invalid("file", "Envie o arquivo a importar no campo \"file\".");

        List<ImportDecision> decisions;
        try
        {
            decisions = string.IsNullOrWhiteSpace(form.Decisions)
                ? []
                : JsonSerializer.Deserialize<List<ImportDecision>>(form.Decisions, AutomationJson.Options) ?? [];
        }
        catch (JsonException)
        {
            return Invalid("decisions", "As decisões devem ser uma lista JSON de { kind, name, action, newName }.");
        }

        var result = await _mediator.Send(
            new ConfirmImportCommand(await ReadAsync(form.File, cancellationToken), form.AnalysisHash ?? string.Empty, decisions), cancellationToken);
        return result.ToActionResult(this);
    }

    private IActionResult Invalid(string field, string message)
        => ((ErrorOr<Success>)Error.Validation(field, message)).ToActionResult(this);

    private static async Task<byte[]> ReadAsync(IFormFile file, CancellationToken cancellationToken)
    {
        await using var stream = file.OpenReadStream();
        using var memory = new MemoryStream();
        await stream.CopyToAsync(memory, cancellationToken);
        return memory.ToArray();
    }
}

/// <summary>Campos do envio da confirmação (<c>multipart/form-data</c>).</summary>
public class ConfirmImportForm
{
    /// <summary>O mesmo arquivo analisado.</summary>
    public IFormFile? File { get; set; }

    /// <summary>O <c>analysisHash</c> devolvido pela análise.</summary>
    public string? AnalysisHash { get; set; }

    /// <summary>JSON: lista de <c>{ kind, name, action, newName }</c>.</summary>
    public string? Decisions { get; set; }
}
