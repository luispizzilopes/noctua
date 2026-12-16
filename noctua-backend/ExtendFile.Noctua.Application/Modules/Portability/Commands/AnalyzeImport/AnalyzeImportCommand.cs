using ErrorOr;
using ExtendFile.Noctua.Application.Modules.Portability.Responses;
using MediatR;

namespace ExtendFile.Noctua.Application.Modules.Portability.Commands.AnalyzeImport;

/// <summary>Analisa o arquivo sem gravar nada (RN-A14). Não é uma consulta no sentido de cache: lê o banco e valida.</summary>
public record AnalyzeImportCommand(byte[] Content) : IRequest<ErrorOr<ImportAnalysisResponse>>;
