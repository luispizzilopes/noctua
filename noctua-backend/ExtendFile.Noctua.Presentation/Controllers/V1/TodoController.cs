using Asp.Versioning;
using ExtendFile.Noctua.Application.Modules.Todo.Commands.AddTodoItem;
using ExtendFile.Noctua.Application.Modules.Todo.Commands.CreateTodoList;
using ExtendFile.Noctua.Application.Modules.Todo.Commands.DeleteTodoItem;
using ExtendFile.Noctua.Application.Modules.Todo.Commands.DeleteTodoList;
using ExtendFile.Noctua.Application.Modules.Todo.Commands.ReorderTodoItem;
using ExtendFile.Noctua.Application.Modules.Todo.Commands.ToggleTodoItem;
using ExtendFile.Noctua.Application.Modules.Todo.Commands.UpdateTodoItem;
using ExtendFile.Noctua.Application.Modules.Todo.Queries.GetTodoList;
using ExtendFile.Noctua.Application.Modules.Todo.Queries.ListTodoItems;
using ExtendFile.Noctua.Application.Modules.Todo.Queries.ListTodoLists;
using ExtendFile.Noctua.Application.Modules.Todo.Requests.AddTodoItem;
using ExtendFile.Noctua.Application.Modules.Todo.Requests.CreateTodoList;
using ExtendFile.Noctua.Application.Modules.Todo.Requests.ReorderTodoItem;
using ExtendFile.Noctua.Application.Modules.Todo.Requests.UpdateTodoItem;
using ExtendFile.Noctua.Application.Modules.Todo.Responses;
using ExtendFile.Noctua.BuildingBlocks.Pagination;
using ExtendFile.Noctua.Presentation.Extensions;
using MediatR;
using Microsoft.AspNetCore.Mvc;

namespace ExtendFile.Noctua.Presentation.Controllers.V1;

[Route("api/v{version:apiVersion}/todo-lists")]
[ApiVersion("1.0")]
[ApiController]
public class TodoController : ControllerBase
{
    private readonly IMediator _mediator;

    public TodoController(IMediator mediator) => _mediator = mediator;

    // ---------- listas

    /// <summary>Lista as TODO lists</summary>
    [HttpGet]
    [ProducesResponseType(typeof(PaginedResult<TodoListResponse>), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> List([FromQuery] PaginationParams pagination, CancellationToken cancellationToken)
        => (await _mediator.Send(new ListTodoListsQuery(pagination), cancellationToken)).ToActionResult(this);

    /// <summary>Detalha uma TODO list (os itens vêm paginados em <c>/todo-lists/{id}/items</c>)</summary>
    [HttpGet("{id:guid}")]
    [ProducesResponseType(typeof(TodoListResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> Get(Guid id, CancellationToken cancellationToken)
        => (await _mediator.Send(new GetTodoListQuery(id), cancellationToken)).ToActionResult(this);

    /// <summary>Cria uma TODO list; o nome é único</summary>
    [HttpPost]
    [ProducesResponseType(typeof(TodoListResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> Create([FromBody] CreateTodoListRequest request, CancellationToken cancellationToken)
        => (await _mediator.Send(new CreateTodoListCommand(request), cancellationToken)).ToActionResult(this);

    /// <summary>Exclui uma lista e seus itens; recusado (409) se alguma automação ativa aponta para ela</summary>
    [HttpDelete("{id:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> Delete(Guid id, CancellationToken cancellationToken)
        => (await _mediator.Send(new DeleteTodoListCommand(id), cancellationToken)).ToActionResult(this);

    // ---------- itens

    /// <summary>Lista os itens da lista em ordem; <c>includeCompleted=false</c> traz só os pendentes</summary>
    [HttpGet("{id:guid}/items")]
    [ProducesResponseType(typeof(PaginedResult<TodoItemResponse>), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> ListItems(
        Guid id, [FromQuery] bool includeCompleted, [FromQuery] PaginationParams pagination, CancellationToken cancellationToken)
        => (await _mediator.Send(new ListTodoItemsQuery(id, includeCompleted, pagination), cancellationToken)).ToActionResult(this);

    /// <summary>Adiciona um item manual (pendente, sem vínculo com execução) ao fim da lista</summary>
    [HttpPost("{id:guid}/items")]
    [ProducesResponseType(typeof(TodoItemResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> AddItem(Guid id, [FromBody] AddTodoItemRequest request, CancellationToken cancellationToken)
        => (await _mediator.Send(new AddTodoItemCommand(id, request), cancellationToken)).ToActionResult(this);

    /// <summary>Atualiza o conteúdo do item (documento completo)</summary>
    [HttpPut("{id:guid}/items/{itemId:guid}")]
    [ProducesResponseType(typeof(TodoItemResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> UpdateItem(Guid id, Guid itemId, [FromBody] UpdateTodoItemRequest request, CancellationToken cancellationToken)
        => (await _mediator.Send(new UpdateTodoItemCommand(id, itemId, request), cancellationToken)).ToActionResult(this);

    /// <summary>Alterna o item entre pendente e concluído (registrando ou limpando a data de conclusão)</summary>
    [HttpPost("{id:guid}/items/{itemId:guid}/toggle")]
    [ProducesResponseType(typeof(TodoItemResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> ToggleItem(Guid id, Guid itemId, CancellationToken cancellationToken)
        => (await _mediator.Send(new ToggleTodoItemCommand(id, itemId), cancellationToken)).ToActionResult(this);

    /// <summary>Move o item para outra posição da lista</summary>
    [HttpPost("{id:guid}/items/{itemId:guid}/move")]
    [ProducesResponseType(typeof(TodoItemResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> MoveItem(Guid id, Guid itemId, [FromBody] ReorderTodoItemRequest request, CancellationToken cancellationToken)
        => (await _mediator.Send(new ReorderTodoItemCommand(id, itemId, request), cancellationToken)).ToActionResult(this);

    /// <summary>Exclui o item</summary>
    [HttpDelete("{id:guid}/items/{itemId:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> DeleteItem(Guid id, Guid itemId, CancellationToken cancellationToken)
        => (await _mediator.Send(new DeleteTodoItemCommand(id, itemId), cancellationToken)).ToActionResult(this);
}
