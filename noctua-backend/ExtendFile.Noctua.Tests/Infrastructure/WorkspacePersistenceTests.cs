using ExtendFile.Noctua.BuildingBlocks.Pagination;
using ExtendFile.Noctua.Domain.Modules.Workspace.Enums;
using ExtendFile.Noctua.Tests.Support;
using Microsoft.EntityFrameworkCore;
using WorkspaceAggregate = ExtendFile.Noctua.Domain.Modules.Workspace.Aggregates.Workspace;

namespace ExtendFile.Noctua.Tests.Infrastructure;

/// <summary>Repositório de espaços de trabalho sobre SQLite real em arquivo temporário.</summary>
public class WorkspacePersistenceTests : IDisposable
{
    private readonly TempDirectory _temp = new();
    private string DatabasePath => _temp.Combine("noctua.db");

    public void Dispose() => _temp.Dispose();

    private static WorkspaceAggregate NewWorkspace(
        string name = "Kerdos",
        string path = "/home/luis/projetos/kerdos",
        WorkspaceKind kind = WorkspaceKind.Repository,
        string? branch = "main",
        LocalChangesPolicy policy = LocalChangesPolicy.IsolatedCopy)
        => WorkspaceAggregate.Create(name, path, "App financeiro", kind, kind == WorkspaceKind.Repository ? branch : null, policy, FakeClock.DefaultNow).Value;

    [Fact]
    public async Task Every_field_survives_a_round_trip_and_enums_are_stored_as_text()
    {
        var (context, unitOfWork, _) = TestFactories.UnitOfWork(DatabasePath);
        var workspace = NewWorkspace(policy: LocalChangesPolicy.Fail, branch: "release");
        await unitOfWork.WorkspaceRepository.AddAsync(workspace);
        await unitOfWork.CommitAsync();

        var kinds = await context.Database.SqlQueryRaw<string>("SELECT Kind AS Value FROM Workspaces").ToListAsync();
        Assert.Equal(["Repository"], kinds);
        await context.DisposeAsync();

        var (reader, readerUnitOfWork, _) = TestFactories.UnitOfWork(DatabasePath);
        var loaded = await readerUnitOfWork.WorkspaceRepository.GetByIdAsync(workspace.Id);

        Assert.NotNull(loaded);
        Assert.Equal("Kerdos", loaded.Name);
        Assert.Equal("/home/luis/projetos/kerdos", loaded.Path);
        Assert.Equal("App financeiro", loaded.Description);
        Assert.Equal(WorkspaceKind.Repository, loaded.Kind);
        Assert.Equal("release", loaded.BaseBranch);
        Assert.Equal(LocalChangesPolicy.Fail, loaded.LocalChangesPolicy);
        Assert.Equal(FakeClock.DefaultNow, loaded.CreatedAtUtc);
        Assert.Equal(DateTimeKind.Utc, loaded.CreatedAtUtc.Kind);
        Assert.Equal(1, loaded.Version);
        await reader.DisposeAsync();
    }

    [Fact]
    public async Task Name_is_unique_regardless_of_case()
    {
        var (context, unitOfWork, _) = TestFactories.UnitOfWork(DatabasePath);
        await unitOfWork.WorkspaceRepository.AddAsync(NewWorkspace("Kerdos", "/a"));
        await unitOfWork.CommitAsync();

        await unitOfWork.WorkspaceRepository.AddAsync(NewWorkspace("KERDOS", "/b"));

        await Assert.ThrowsAsync<DbUpdateException>(() => unitOfWork.CommitAsync());
        await context.DisposeAsync();
    }

    [Fact]
    public async Task Path_is_unique_regardless_of_case()
    {
        var (context, unitOfWork, _) = TestFactories.UnitOfWork(DatabasePath);
        await unitOfWork.WorkspaceRepository.AddAsync(NewWorkspace("Um", "/home/luis/Kerdos"));
        await unitOfWork.CommitAsync();

        await unitOfWork.WorkspaceRepository.AddAsync(NewWorkspace("Dois", "/home/luis/kerdos"));

        await Assert.ThrowsAsync<DbUpdateException>(() => unitOfWork.CommitAsync());
        await context.DisposeAsync();
    }

    [Fact]
    public async Task Existence_checks_ignore_case_and_can_exclude_the_workspace_being_edited()
    {
        var (context, unitOfWork, _) = TestFactories.UnitOfWork(DatabasePath);
        var workspace = NewWorkspace("Kerdos", "/home/luis/Kerdos");
        await unitOfWork.WorkspaceRepository.AddAsync(workspace);
        await unitOfWork.CommitAsync();
        var repository = unitOfWork.WorkspaceRepository;

        Assert.True(await repository.ExistsByNameAsync("kerdos"));
        Assert.True(await repository.ExistsByPathAsync("/HOME/LUIS/KERDOS"));
        Assert.False(await repository.ExistsByNameAsync("outro"));
        Assert.False(await repository.ExistsByNameAsync("kerdos", excludeId: workspace.Id));
        Assert.False(await repository.ExistsByPathAsync("/home/luis/Kerdos", excludeId: workspace.Id));
        Assert.True(await repository.ExistsByNameAsync("kerdos", excludeId: Guid.NewGuid()));
        await context.DisposeAsync();
    }

    [Fact]
    public async Task List_is_ordered_by_name_ignoring_case_and_paginated()
    {
        var (context, unitOfWork, _) = TestFactories.UnitOfWork(DatabasePath);
        foreach (var (name, path) in new[] { ("banana", "/b"), ("Abacaxi", "/a"), ("cereja", "/c"), ("Damasco", "/d"), ("Eucalipto", "/e") })
            await unitOfWork.WorkspaceRepository.AddAsync(NewWorkspace(name, path, WorkspaceKind.Folder));
        await unitOfWork.CommitAsync();

        var first = await unitOfWork.WorkspaceRepository.ListAsync(new PaginationParams { Page = 1, PageSize = 2 });
        var last = await unitOfWork.WorkspaceRepository.ListAsync(new PaginationParams { Page = 3, PageSize = 2 });

        Assert.Equal(["Abacaxi", "banana"], first.Items.Select(w => w.Name));
        Assert.Equal(["Eucalipto"], last.Items.Select(w => w.Name));
        Assert.Equal(5, first.TotalCount);
        Assert.Equal(3, first.TotalPages);
        await context.DisposeAsync();
    }

    [Fact]
    public async Task Update_is_saved_and_bumps_the_version()
    {
        var (context, unitOfWork, _) = TestFactories.UnitOfWork(DatabasePath);
        var workspace = NewWorkspace();
        await unitOfWork.WorkspaceRepository.AddAsync(workspace);
        await unitOfWork.CommitAsync();

        workspace.Update("Kerdos API", "/home/luis/projetos/kerdos-api", null, WorkspaceKind.Repository, "develop", LocalChangesPolicy.Fail, FakeClock.DefaultNow.AddHours(1));
        await unitOfWork.CommitAsync();
        await context.DisposeAsync();

        var (reader, readerUnitOfWork, _) = TestFactories.UnitOfWork(DatabasePath);
        var loaded = await readerUnitOfWork.WorkspaceRepository.GetByIdAsync(workspace.Id);
        Assert.Equal("Kerdos API", loaded!.Name);
        Assert.Equal("develop", loaded.BaseBranch);
        Assert.Equal(2, loaded.Version);
        await reader.DisposeAsync();
    }

    [Fact]
    public async Task Remove_deletes_the_row()
    {
        var (context, unitOfWork, _) = TestFactories.UnitOfWork(DatabasePath);
        var workspace = NewWorkspace();
        await unitOfWork.WorkspaceRepository.AddAsync(workspace);
        await unitOfWork.CommitAsync();

        unitOfWork.WorkspaceRepository.Remove(workspace);
        await unitOfWork.CommitAsync();

        Assert.Null(await unitOfWork.WorkspaceRepository.GetByIdAsync(workspace.Id));
        await context.DisposeAsync();
    }
}
