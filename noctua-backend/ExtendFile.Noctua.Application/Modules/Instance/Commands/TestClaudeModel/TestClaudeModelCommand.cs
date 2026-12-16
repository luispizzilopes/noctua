using ErrorOr;
using ExtendFile.Noctua.Application.Modules.Instance.Requests.TestClaudeModel;
using ExtendFile.Noctua.Application.Modules.Instance.Responses;
using MediatR;

namespace ExtendFile.Noctua.Application.Modules.Instance.Commands.TestClaudeModel;

public record TestClaudeModelCommand(TestClaudeModelRequest Request) : IRequest<ErrorOr<ClaudeModelTestResponse>>;
