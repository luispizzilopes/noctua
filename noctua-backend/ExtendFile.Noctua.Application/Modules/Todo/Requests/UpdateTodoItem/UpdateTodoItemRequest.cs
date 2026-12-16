using ExtendFile.Noctua.Domain.Modules.Shared.ValueObjects;

namespace ExtendFile.Noctua.Application.Modules.Todo.Requests.UpdateTodoItem;

/// <summary>Documento completo do conteúdo; o estado da execução e os vínculos do item são preservados.</summary>
public record UpdateTodoItemRequest(
    string Title,
    string? Summary = null,
    IReadOnlyList<string>? Labels = null,
    DateTime? Date = null,
    IReadOnlyList<TaskArtifact>? Artifacts = null);
