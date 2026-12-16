using ExtendFile.Noctua.Domain.Modules.Board.Constants;
using ExtendFile.Noctua.Domain.Modules.Board.Events;
using ExtendFile.Noctua.Domain.Modules.Board.Services;
using ExtendFile.Noctua.Domain.Modules.Shared.Constants;
using ExtendFile.Noctua.Domain.Modules.Shared.Enums;
using ExtendFile.Noctua.Domain.Modules.Shared.Services;
using ExtendFile.Noctua.Domain.Modules.Shared.ValueObjects;
using ExtendFile.Noctua.Tests.Support;
using BoardAggregate = ExtendFile.Noctua.Domain.Modules.Board.Aggregates.Board;
using CardAggregate = ExtendFile.Noctua.Domain.Modules.Board.Aggregates.Card;

namespace ExtendFile.Noctua.Tests.Domain;

public class TaskContentTests
{
    private static TaskContent Manual(string title = "Revisar contrato", string? summary = null, string[]? labels = null)
        => TaskContent.CreateManual(title, summary, labels, null, null).Value;

    [Fact]
    public void Manual_content_has_no_run_state_and_no_links()
    {
        var content = Manual("  Revisar contrato  ", "  resumo  ", ["b", "a"]);

        Assert.Equal("Revisar contrato", content.Title);
        Assert.Equal("resumo", content.Summary);
        Assert.Null(content.RunState);
        Assert.Null(content.RunId);
        Assert.Null(content.AutomationId);
        Assert.Equal(["b", "a"], content.Labels);
    }

    [Fact]
    public void Contents_with_the_same_values_are_equal_including_lists()
    {
        var artifact = new TaskArtifact(TaskArtifactKind.PullRequest, "PR 12", "https://github.com/x/y/pull/12");
        var runId = Guid.NewGuid();

        var a = TaskContent.Create("T", "S", TaskRunState.Succeeded, ["x", "y"], FakeClock.DefaultNow, [artifact], runId, null).Value;
        var b = TaskContent.Create("T", "S", TaskRunState.Succeeded, ["x", "y"], FakeClock.DefaultNow, [artifact], runId, null).Value;
        var different = TaskContent.Create("T", "S", TaskRunState.Failed, ["x", "y"], FakeClock.DefaultNow, [artifact], runId, null).Value;

        Assert.Equal(a, b);
        Assert.Equal(a.GetHashCode(), b.GetHashCode());
        Assert.NotEqual(a, different);
        Assert.NotEqual(a, Manual());
    }

    [Fact]
    public void Labels_are_trimmed_deduplicated_ignoring_case_and_blanks_dropped()
        => Assert.Equal(["Urgente", "api"], Manual(labels: [" Urgente ", "urgente", "  ", "api"]).Labels);

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void Blank_title_is_rejected(string title)
        => Assert.Contains(TaskContentErrors.TitleInvalid, TaskContent.CreateManual(title, null, null, null, null).Errors);

    [Fact]
    public void Title_at_the_limit_is_accepted_and_above_it_rejected()
    {
        Assert.False(TaskContent.CreateManual(new string('a', TaskContent.TitleMaxLength), null, null, null, null).IsError);
        Assert.Contains(TaskContentErrors.TitleInvalid,
            TaskContent.CreateManual(new string('a', TaskContent.TitleMaxLength + 1), null, null, null, null).Errors);
    }

    [Fact]
    public void Summary_above_the_limit_is_rejected()
        => Assert.Contains(TaskContentErrors.SummaryInvalid,
            TaskContent.CreateManual("T", new string('a', TaskContent.SummaryMaxLength + 1), null, null, null).Errors);

    [Fact]
    public void Too_many_or_too_long_labels_are_rejected()
    {
        var many = Enumerable.Range(0, TaskContent.MaxLabels + 1).Select(i => $"l{i}");
        var long_ = new[] { new string('a', TaskContent.LabelMaxLength + 1) };

        Assert.Contains(TaskContentErrors.LabelsInvalid, TaskContent.CreateManual("T", null, many, null, null).Errors);
        Assert.Contains(TaskContentErrors.LabelsInvalid, TaskContent.CreateManual("T", null, long_, null, null).Errors);
    }

    [Fact]
    public void Artifact_without_target_or_with_unknown_kind_is_rejected()
    {
        Assert.Contains(TaskContentErrors.ArtifactsInvalid,
            TaskContent.CreateManual("T", null, null, null, [new TaskArtifact(TaskArtifactKind.Link, "x", "  ")]).Errors);
        Assert.Contains(TaskContentErrors.ArtifactsInvalid,
            TaskContent.CreateManual("T", null, null, null, [new TaskArtifact((TaskArtifactKind)99, "x", "y")]).Errors);
    }

    [Fact]
    public void Dates_are_normalized_to_utc()
    {
        var unspecified = new DateTime(2026, 12, 16, 10, 0, 0, DateTimeKind.Unspecified);

        var content = TaskContent.CreateManual("T", null, null, unspecified, null).Value;

        Assert.Equal(DateTimeKind.Utc, content.DateUtc!.Value.Kind);
        Assert.Equal(unspecified.Ticks, content.DateUtc.Value.Ticks);
    }

    [Fact]
    public void Edit_keeps_run_state_and_links()
    {
        var runId = Guid.NewGuid();
        var automationId = Guid.NewGuid();
        var original = TaskContent.Create("T", null, TaskRunState.AwaitingApproval, null, null, null, runId, automationId).Value;

        var edited = original.Edit("Novo título", "novo", ["x"], null, null).Value;

        Assert.Equal("Novo título", edited.Title);
        Assert.Equal(TaskRunState.AwaitingApproval, edited.RunState);
        Assert.Equal(runId, edited.RunId);
        Assert.Equal(automationId, edited.AutomationId);
    }
}

public class BoardTests
{
    private static readonly DateTime Now = FakeClock.DefaultNow;
    private static readonly DateTime Later = Now.AddHours(1);

    private static BoardAggregate New(params string[] columns)
        => BoardAggregate.Create("Kerdos", columns.Length == 0 ? null : columns, Now).Value;

    private static string[] Names(BoardAggregate board) => board.Columns.OrderBy(c => c.Position).Select(c => c.Name).ToArray();

    [Fact]
    public void Board_without_columns_gets_the_four_default_ones_in_order()
    {
        var board = New();

        Assert.Equal(["A fazer", "Para revisar", "Problemas", "Concluído"], Names(board));
        Assert.Equal([0, 1, 2, 3], board.Columns.Select(c => c.Position).ToArray());
        Assert.Equal(Now, board.CreatedAtUtc);
    }

    [Fact]
    public void Board_keeps_the_informed_columns()
        => Assert.Equal(["Ideias", "Feito"], Names(New("  Ideias ", "Feito")));

    [Fact]
    public void Invalid_board_name_and_column_names_are_rejected()
    {
        Assert.Contains(BoardErrors.NameInvalid, BoardAggregate.Create(" ", null, Now).Errors);
        Assert.Contains(BoardErrors.ColumnNameInvalid, BoardAggregate.Create("X", ["ok", " "], Now).Errors);
        Assert.Contains(BoardErrors.ColumnNameInUse, BoardAggregate.Create("X", ["Feito", "FEITO"], Now).Errors);
        Assert.Contains(BoardErrors.TooManyColumns,
            BoardAggregate.Create("X", Enumerable.Range(0, BoardAggregate.MaxColumns + 1).Select(i => $"c{i}"), Now).Errors);
    }

    [Fact]
    public void Added_column_goes_to_the_end_and_touches_the_board()
    {
        var board = New();

        var added = board.AddColumn("Bloqueado", Later);

        Assert.False(added.IsError);
        Assert.Equal("Bloqueado", Names(board)[^1]);
        Assert.Equal(4, added.Value.Position);
        Assert.Equal(Later, board.UpdatedAtUtc);
    }

    [Fact]
    public void Column_names_are_unique_ignoring_case_on_add_and_rename()
    {
        var board = New();
        var review = board.Columns.Single(c => c.Name == "Para revisar");

        Assert.Contains(BoardErrors.ColumnNameInUse, board.AddColumn("a fazer", Later).Errors);
        Assert.Contains(BoardErrors.ColumnNameInUse, board.RenameColumn(review.Id, "PROBLEMAS", Later).Errors);
        Assert.False(board.RenameColumn(review.Id, "para REVISAR", Later).IsError);   // o próprio nome não conflita
    }

    [Fact]
    public void Rename_unknown_column_is_not_found()
        => Assert.Contains(BoardErrors.ColumnNotFound, New().RenameColumn(Guid.NewGuid(), "X", Later).Errors);

    [Fact]
    public void Reorder_applies_the_new_order()
    {
        var board = New();
        var ids = board.Columns.OrderBy(c => c.Position).Select(c => c.Id).Reverse().ToList();

        var result = board.ReorderColumns(ids, Later);

        Assert.False(result.IsError);
        Assert.Equal(["Concluído", "Problemas", "Para revisar", "A fazer"], Names(board));
    }

    [Fact]
    public void Reorder_must_list_every_column_exactly_once()
    {
        var board = New();
        var ids = board.Columns.Select(c => c.Id).ToList();

        Assert.Contains(BoardErrors.ColumnOrderInvalid, board.ReorderColumns(ids.Take(3).ToList(), Later).Errors);
        Assert.Contains(BoardErrors.ColumnOrderInvalid, board.ReorderColumns([ids[0], ids[0], ids[1], ids[2]], Later).Errors);
        Assert.Contains(BoardErrors.ColumnOrderInvalid, board.ReorderColumns([ids[0], ids[1], ids[2], Guid.NewGuid()], Later).Errors);
        Assert.Equal(["A fazer", "Para revisar", "Problemas", "Concluído"], Names(board));
    }

    [Fact]
    public void Removing_an_empty_column_renumbers_the_rest()
    {
        var board = New();
        var problems = board.Columns.Single(c => c.Name == "Problemas");

        var result = board.RemoveColumn(problems.Id, null, columnHasCards: false, Later);

        Assert.False(result.IsError);
        Assert.Equal(["A fazer", "Para revisar", "Concluído"], Names(board));
        Assert.Equal([0, 1, 2], board.Columns.OrderBy(c => c.Position).Select(c => c.Position).ToArray());
    }

    [Fact]
    public void Removing_a_column_with_cards_needs_a_destination_of_the_same_board()
    {
        var board = New();
        var problems = board.Columns.Single(c => c.Name == "Problemas");
        var todo = board.Columns.Single(c => c.Name == "A fazer");

        Assert.Contains(BoardErrors.ColumnNotEmpty, board.RemoveColumn(problems.Id, null, true, Later).Errors);
        Assert.Contains(BoardErrors.DestinationInvalid, board.RemoveColumn(problems.Id, problems.Id, true, Later).Errors);
        Assert.Contains(BoardErrors.DestinationInvalid, board.RemoveColumn(problems.Id, Guid.NewGuid(), true, Later).Errors);
        Assert.Equal(4, board.Columns.Count);

        Assert.False(board.RemoveColumn(problems.Id, todo.Id, true, Later).IsError);
        Assert.Equal(3, board.Columns.Count);
    }

    [Fact]
    public void The_last_column_cannot_be_removed()
    {
        var board = New("Única");

        var result = board.RemoveColumn(board.Columns[0].Id, null, false, Later);

        Assert.Contains(BoardErrors.LastColumn, result.Errors);
        Assert.Single(board.Columns);
    }

    [Fact]
    public void Placement_policy_accepts_only_columns_of_the_board()
    {
        var board = New();

        Assert.False(CardPlacementPolicy.EnsureColumnBelongsToBoard(board, board.Columns[0].Id).IsError);
        Assert.Contains(BoardErrors.ColumnNotFound, CardPlacementPolicy.EnsureColumnBelongsToBoard(board, Guid.NewGuid()).Errors);
    }
}

public class CardTests
{
    private static readonly DateTime Now = FakeClock.DefaultNow;
    private static readonly DateTime Later = Now.AddHours(1);
    private static readonly Guid BoardId = Guid.NewGuid();
    private static readonly Guid Todo = Guid.NewGuid();
    private static readonly Guid Review = Guid.NewGuid();

    private static CardAggregate New()
    {
        var card = CardAggregate.Create(BoardId, Todo, TaskContent.CreateManual("Revisar", null, null, null, null).Value, 1024, Now);
        card.ClearDomainEvents();
        return card;
    }

    [Fact]
    public void New_card_is_not_moved_by_the_user_and_raises_created()
    {
        var card = CardAggregate.Create(BoardId, Todo, TaskContent.CreateManual("X", null, null, null, null).Value, 1024, Now);

        Assert.False(card.MovedByUser);
        Assert.False(card.IsArchived);
        Assert.Equal(new CardChanged(card.Id, BoardId, CardChange.Created), Assert.Single(card.DomainEvents));
    }

    [Fact]
    public void Move_by_user_marks_the_card_and_moves_it()
    {
        var card = New();

        var result = card.MoveByUser(Review, 512, Later);

        Assert.False(result.IsError);
        Assert.True(card.MovedByUser);
        Assert.Equal(Review, card.ColumnId);
        Assert.Equal(512, card.Position);
        Assert.Equal(Later, card.UpdatedAtUtc);
        Assert.Equal(CardChange.Moved, ((CardChanged)Assert.Single(card.DomainEvents)).Change);
    }

    [Fact]
    public void Move_by_system_moves_an_untouched_card_without_marking_it()
    {
        var card = New();

        var moved = card.MoveBySystem(Review, 512, Later);

        Assert.True(moved);
        Assert.False(card.MovedByUser);
        Assert.Equal(Review, card.ColumnId);
    }

    [Fact]
    public void Move_by_system_respects_the_user_mark_and_only_content_changes_afterwards()
    {
        var card = New();
        card.MoveByUser(Review, 512, Later);
        card.ClearDomainEvents();

        var moved = card.MoveBySystem(Todo, 100, Later.AddHours(1));
        var updated = card.UpdateContent(TaskContent.CreateManual("Atualizado", null, null, null, null).Value, Later.AddHours(1));

        Assert.False(moved);
        Assert.Equal(Review, card.ColumnId);
        Assert.Equal(512, card.Position);
        Assert.False(updated.IsError);
        Assert.Equal("Atualizado", card.Content.Title);
        Assert.Equal(CardChange.Updated, ((CardChanged)Assert.Single(card.DomainEvents)).Change);
    }

    [Fact]
    public void Relocating_after_a_column_removal_does_not_count_as_a_user_move()
    {
        var card = New();

        card.RelocateAfterColumnRemoval(Review, 2048, Later);

        Assert.False(card.MovedByUser);
        Assert.Equal(Review, card.ColumnId);
    }

    [Fact]
    public void Archived_card_cannot_be_edited_or_moved()
    {
        var card = New();
        card.Archive(Later);
        card.ClearDomainEvents();

        Assert.True(card.IsArchived);
        Assert.Contains(CardErrors.Archived, card.MoveByUser(Review, 1, Later).Errors);
        Assert.Contains(CardErrors.Archived, card.UpdateContent(card.Content, Later).Errors);
        Assert.False(card.MoveBySystem(Review, 1, Later));
        Assert.Equal(Todo, card.ColumnId);
        Assert.Empty(card.DomainEvents);
    }

    [Fact]
    public void Archiving_twice_keeps_the_first_date_and_raises_one_event()
    {
        var card = New();

        card.Archive(Later);
        card.Archive(Later.AddDays(1));

        Assert.Equal(Later, card.ArchivedAtUtc);
        Assert.Equal(CardChange.Archived, ((CardChanged)Assert.Single(card.DomainEvents)).Change);
    }

    [Fact]
    public void Reposition_changes_only_the_position_silently()
    {
        var card = New();

        card.Reposition(4096);

        Assert.Equal(4096, card.Position);
        Assert.False(card.MovedByUser);
        Assert.Empty(card.DomainEvents);
    }

    [Fact]
    public void Mark_deleted_raises_the_deleted_event()
    {
        var card = New();

        card.MarkDeleted();

        Assert.Equal(CardChange.Deleted, ((CardChanged)Assert.Single(card.DomainEvents)).Change);
    }
}

public class FractionalPositionTests
{
    [Fact]
    public void Empty_column_starts_at_the_step_for_any_index()
    {
        Assert.Equal(FractionalPosition.Step, FractionalPosition.Top([]));
        Assert.Equal(FractionalPosition.Step, FractionalPosition.Bottom([]));
        Assert.Equal((FractionalPosition.Step, false), FractionalPosition.At([], 3));
    }

    [Fact]
    public void Top_and_bottom_go_beyond_the_neighbours()
    {
        double[] others = [1024, 2048];

        Assert.Equal(0, FractionalPosition.Top(others));
        Assert.Equal(3072, FractionalPosition.Bottom(others));
        Assert.Equal((0d, false), FractionalPosition.At(others, 0));
        Assert.Equal((0d, false), FractionalPosition.At(others, -5));
        Assert.Equal((3072d, false), FractionalPosition.At(others, 2));
        Assert.Equal((3072d, false), FractionalPosition.At(others, 99));
    }

    [Fact]
    public void Middle_index_lands_between_the_neighbours()
        => Assert.Equal((1536d, false), FractionalPosition.At([1024, 2048], 1));

    [Fact]
    public void Gap_below_the_minimum_asks_for_renormalization()
    {
        var (_, needs) = FractionalPosition.At([1, 1 + 1.5e-6], 1);

        Assert.True(needs);
    }

    [Fact]
    public void Renormalized_positions_are_evenly_spaced()
        => Assert.Equal([1024d, 2048d, 3072d], Enumerable.Range(0, 3).Select(FractionalPosition.Renormalized).ToArray());
}
