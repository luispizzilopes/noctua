using ErrorOr;
using ExtendFile.Noctua.Application.Modules.Todo.Responses;
using ExtendFile.Noctua.BuildingBlocks.Pagination;
using MediatR;

namespace ExtendFile.Noctua.Application.Modules.Todo.Queries.ListTodoItems;

public record ListTodoItemsQuery(Guid TodoListId, bool IncludeCompleted, PaginationParams Pagination) : IRequest<ErrorOr<PaginedResult<TodoItemResponse>>>;
