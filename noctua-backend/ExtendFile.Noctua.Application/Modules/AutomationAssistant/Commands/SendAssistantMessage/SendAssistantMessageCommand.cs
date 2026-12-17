using ErrorOr;
using ExtendFile.Noctua.Application.Modules.AutomationAssistant.Requests;
using ExtendFile.Noctua.Application.Modules.AutomationAssistant.Responses;
using ExtendFile.Noctua.Application.Modules.AutomationAssistant.UseCases;
using FluentValidation;
using MediatR;

namespace ExtendFile.Noctua.Application.Modules.AutomationAssistant.Commands.SendAssistantMessage;

public record SendAssistantMessageCommand(SendAssistantMessageRequest Request) : IRequest<ErrorOr<AssistantReplyResponse>>;
