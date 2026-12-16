using ErrorOr;
using ExtendFile.Noctua.Application.Modules.Portability.Requests;
using ExtendFile.Noctua.Application.Modules.Portability.Responses;
using MediatR;

namespace ExtendFile.Noctua.Application.Modules.Portability.Queries.ExportPackage;

public record ExportPackageQuery(ExportPackageRequest Request) : IRequest<ErrorOr<ExportedFile>>;
