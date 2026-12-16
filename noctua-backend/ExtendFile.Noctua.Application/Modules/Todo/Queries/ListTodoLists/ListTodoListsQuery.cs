using ErrorOr;
using ExtendFile.Noctua.Application.Modules.Todo.Responses;
using ExtendFile.Noctua.BuildingBlocks.Pagination;
using MediatR;

namespace ExtendFile.Noctua.Application.Modules.Todo.Queries.ListTodoLists;

public record ListTodoListsQuery(PaginationParams Pagination) : IRequest<ErrorOr<PaginedResult<TodoListResponse>>>;
