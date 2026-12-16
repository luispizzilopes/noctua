using ErrorOr;
using ExtendFile.Noctua.Application.Modules.Portability.Requests;
using ExtendFile.Noctua.Application.Modules.Portability.Responses;
using MediatR;

namespace ExtendFile.Noctua.Application.Modules.Portability.Commands.ConfirmImport;

public record ConfirmImportCommand(byte[] Content, string AnalysisHash, IReadOnlyList<ImportDecision> Decisions)
    : IRequest<ErrorOr<ImportResultResponse>>;
