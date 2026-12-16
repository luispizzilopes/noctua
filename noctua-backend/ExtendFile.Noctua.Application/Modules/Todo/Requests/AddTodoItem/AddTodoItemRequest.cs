using ExtendFile.Noctua.Domain.Modules.Shared.ValueObjects;

namespace ExtendFile.Noctua.Application.Modules.Todo.Requests.AddTodoItem;

/// <summary>Item manual (RN-K12): nasce pendente, sem vínculo com execução, no fim da lista.</summary>
public record AddTodoItemRequest(
    string Title,
    string? Summary = null,
    IReadOnlyList<string>? Labels = null,
    DateTime? Date = null,
    IReadOnlyList<TaskArtifact>? Artifacts = null);
