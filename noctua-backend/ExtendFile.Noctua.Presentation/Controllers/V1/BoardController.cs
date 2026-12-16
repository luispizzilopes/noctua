using Asp.Versioning;
using ExtendFile.Noctua.Application.Modules.Board.Commands.AddColumn;
using ExtendFile.Noctua.Application.Modules.Board.Commands.ArchiveCard;
using ExtendFile.Noctua.Application.Modules.Board.Commands.CreateBoard;
using ExtendFile.Noctua.Application.Modules.Board.Commands.CreateCard;
using ExtendFile.Noctua.Application.Modules.Board.Commands.DeleteBoard;
using ExtendFile.Noctua.Application.Modules.Board.Commands.DeleteCard;
using ExtendFile.Noctua.Application.Modules.Board.Commands.MoveCard;
using ExtendFile.Noctua.Application.Modules.Board.Commands.RemoveColumn;
using ExtendFile.Noctua.Application.Modules.Board.Commands.RenameBoard;
using ExtendFile.Noctua.Application.Modules.Board.Commands.RenameColumn;
using ExtendFile.Noctua.Application.Modules.Board.Commands.ReorderColumns;
using ExtendFile.Noctua.Application.Modules.Board.Commands.UpdateCard;
using ExtendFile.Noctua.Application.Modules.Board.Queries.GetBoard;
using ExtendFile.Noctua.Application.Modules.Board.Queries.GetCard;
using ExtendFile.Noctua.Application.Modules.Board.Queries.ListBoards;
using ExtendFile.Noctua.Application.Modules.Board.Queries.ListCards;
using ExtendFile.Noctua.Application.Modules.Board.Requests.AddColumn;
using ExtendFile.Noctua.Application.Modules.Board.Requests.CreateBoard;
using ExtendFile.Noctua.Application.Modules.Board.Requests.CreateCard;
using ExtendFile.Noctua.Application.Modules.Board.Requests.MoveCard;
using ExtendFile.Noctua.Application.Modules.Board.Requests.RenameBoard;
using ExtendFile.Noctua.Application.Modules.Board.Requests.RenameColumn;
using ExtendFile.Noctua.Application.Modules.Board.Requests.ReorderColumns;
using ExtendFile.Noctua.Application.Modules.Board.Requests.UpdateCard;
using ExtendFile.Noctua.Application.Modules.Board.Responses;
using ExtendFile.Noctua.BuildingBlocks.Pagination;
using ExtendFile.Noctua.Presentation.Extensions;
using MediatR;
using Microsoft.AspNetCore.Mvc;

namespace ExtendFile.Noctua.Presentation.Controllers.V1;

[Route("api/v{version:apiVersion}/boards")]
[ApiVersion("1.0")]
[ApiController]
public class BoardController : ControllerBase
{
    private readonly IMediator _mediator;

    public BoardController(IMediator mediator) => _mediator = mediator;

    // ---------- quadros

    /// <summary>Lista os quadros, com as colunas em ordem</summary>
    [HttpGet]
    [ProducesResponseType(typeof(PaginedResult<BoardResponse>), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> List([FromQuery] PaginationParams pagination, CancellationToken cancellationToken)
        => (await _mediator.Send(new ListBoardsQuery(pagination), cancellationToken)).ToActionResult(this);

    /// <summary>Detalha um quadro e suas colunas (os cartões vêm paginados em <c>/boards/{id}/cards</c>)</summary>
    [HttpGet("{id:guid}")]
    [ProducesResponseType(typeof(BoardResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> Get(Guid id, CancellationToken cancellationToken)
        => (await _mediator.Send(new GetBoardQuery(id), cancellationToken)).ToActionResult(this);

    /// <summary>Cria um quadro; sem colunas informadas, nasce com "A fazer", "Para revisar", "Problemas" e "Concluído"</summary>
    [HttpPost]
    [ProducesResponseType(typeof(BoardResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> Create([FromBody] CreateBoardRequest request, CancellationToken cancellationToken)
        => (await _mediator.Send(new CreateBoardCommand(request), cancellationToken)).ToActionResult(this);

    /// <summary>Renomeia um quadro</summary>
    [HttpPut("{id:guid}")]
    [ProducesResponseType(typeof(BoardResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> Rename(Guid id, [FromBody] RenameBoardRequest request, CancellationToken cancellationToken)
        => (await _mediator.Send(new RenameBoardCommand(id, request), cancellationToken)).ToActionResult(this);

    /// <summary>Exclui um quadro e seus cartões; recusado (409) se alguma automação ativa aponta para ele</summary>
    [HttpDelete("{id:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> Delete(Guid id, CancellationToken cancellationToken)
        => (await _mediator.Send(new DeleteBoardCommand(id), cancellationToken)).ToActionResult(this);

    // ---------- colunas

    /// <summary>Adiciona uma coluna ao fim do quadro</summary>
    [HttpPost("{id:guid}/columns")]
    [ProducesResponseType(typeof(BoardResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> AddColumn(Guid id, [FromBody] AddColumnRequest request, CancellationToken cancellationToken)
        => (await _mediator.Send(new AddColumnCommand(id, request), cancellationToken)).ToActionResult(this);

    /// <summary>Define a nova ordem das colunas (todas, cada uma uma vez)</summary>
    [HttpPut("{id:guid}/columns/order")]
    [ProducesResponseType(typeof(BoardResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> ReorderColumns(Guid id, [FromBody] ReorderColumnsRequest request, CancellationToken cancellationToken)
        => (await _mediator.Send(new ReorderColumnsCommand(id, request), cancellationToken)).ToActionResult(this);

    /// <summary>Renomeia uma coluna</summary>
    [HttpPut("{id:guid}/columns/{columnId:guid}")]
    [ProducesResponseType(typeof(BoardResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> RenameColumn(Guid id, Guid columnId, [FromBody] RenameColumnRequest request, CancellationToken cancellationToken)
        => (await _mediator.Send(new RenameColumnCommand(id, columnId, request), cancellationToken)).ToActionResult(this);

    /// <summary>
    /// Remove uma coluna. Com cartões, informe <c>destinationColumnId</c> para movê-los; a última coluna e colunas
    /// usadas como entrada de automação ativa são recusadas (409).
    /// </summary>
    [HttpDelete("{id:guid}/columns/{columnId:guid}")]
    [ProducesResponseType(typeof(BoardResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> RemoveColumn(Guid id, Guid columnId, [FromQuery] Guid? destinationColumnId, CancellationToken cancellationToken)
        => (await _mediator.Send(new RemoveColumnCommand(id, columnId, destinationColumnId), cancellationToken)).ToActionResult(this);

    // ---------- cartões

    /// <summary>Lista os cartões do quadro, por coluna e posição; arquivados só com <c>includeArchived</c></summary>
    [HttpGet("{id:guid}/cards")]
    [ProducesResponseType(typeof(PaginedResult<CardResponse>), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> ListCards(
        Guid id, [FromQuery] Guid? columnId, [FromQuery] bool includeArchived, [FromQuery] PaginationParams pagination, CancellationToken cancellationToken)
        => (await _mediator.Send(new ListCardsQuery(id, columnId, includeArchived, pagination), cancellationToken)).ToActionResult(this);

    /// <summary>Detalha um cartão</summary>
    [HttpGet("{id:guid}/cards/{cardId:guid}")]
    [ProducesResponseType(typeof(CardResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> GetCard(Guid id, Guid cardId, CancellationToken cancellationToken)
        => (await _mediator.Send(new GetCardQuery(id, cardId), cancellationToken)).ToActionResult(this);

    /// <summary>Cria um cartão manual, no topo da coluna, sem vínculo com execução</summary>
    [HttpPost("{id:guid}/cards")]
    [ProducesResponseType(typeof(CardResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> CreateCard(Guid id, [FromBody] CreateCardRequest request, CancellationToken cancellationToken)
        => (await _mediator.Send(new CreateCardCommand(id, request), cancellationToken)).ToActionResult(this);

    /// <summary>Atualiza o conteúdo do cartão (documento completo); cartão arquivado é recusado (409)</summary>
    [HttpPut("{id:guid}/cards/{cardId:guid}")]
    [ProducesResponseType(typeof(CardResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> UpdateCard(Guid id, Guid cardId, [FromBody] UpdateCardRequest request, CancellationToken cancellationToken)
        => (await _mediator.Send(new UpdateCardCommand(id, cardId, request), cancellationToken)).ToActionResult(this);

    /// <summary>Move o cartão para a posição de uma coluna do quadro e o marca como movido pelo usuário</summary>
    [HttpPost("{id:guid}/cards/{cardId:guid}/move")]
    [ProducesResponseType(typeof(CardResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> MoveCard(Guid id, Guid cardId, [FromBody] MoveCardRequest request, CancellationToken cancellationToken)
        => (await _mediator.Send(new MoveCardCommand(id, cardId, request), cancellationToken)).ToActionResult(this);

    /// <summary>Arquiva o cartão (some do quadro; continua consultável com <c>includeArchived</c>)</summary>
    [HttpPost("{id:guid}/cards/{cardId:guid}/archive")]
    [ProducesResponseType(typeof(CardResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> ArchiveCard(Guid id, Guid cardId, CancellationToken cancellationToken)
        => (await _mediator.Send(new ArchiveCardCommand(id, cardId), cancellationToken)).ToActionResult(this);

    /// <summary>Exclui o cartão</summary>
    [HttpDelete("{id:guid}/cards/{cardId:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> DeleteCard(Guid id, Guid cardId, CancellationToken cancellationToken)
        => (await _mediator.Send(new DeleteCardCommand(id, cardId), cancellationToken)).ToActionResult(this);
}
