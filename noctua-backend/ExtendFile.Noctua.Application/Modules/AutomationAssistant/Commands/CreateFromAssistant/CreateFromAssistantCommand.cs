using ErrorOr;
using ExtendFile.Noctua.Application.Modules.AutomationAssistant.Requests;
using ExtendFile.Noctua.Application.Modules.AutomationAssistant.Responses;
using ExtendFile.Noctua.Application.Modules.AutomationAssistant.UseCases;
using ExtendFile.Noctua.Application.Modules.Automation.Responses;
using FluentValidation;
using MediatR;

namespace ExtendFile.Noctua.Application.Modules.AutomationAssistant.Commands.CreateFromAssistant;

public record CreateFromAssistantCommand(CreateFromAssistantRequest Request) : IRequest<ErrorOr<AutomationResponse>>;
