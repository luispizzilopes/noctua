using ExtendFile.Noctua.Domain.Modules.Automation.Enums;
using ExtendFile.Noctua.Domain.Modules.Execution.ValueObjects;
using ExtendFile.Noctua.Infrastructure.Services.Execution;
using ExtendFile.Noctua.Tests.Support;

namespace ExtendFile.Noctua.Tests.Infrastructure;

/// <summary>Fila em memória: prioridade, posição preservada e pausa (RN-L01 a RN-L03).</summary>
public class RunQueueTests
{
    private readonly FakeClock _clock = new();
    private readonly ChannelRunQueue _queue;

    public RunQueueTests()
    {
        _queue = new ChannelRunQueue(_clock);
    }

    private QueuedRun Item(
        AutomationPriority priority = AutomationPriority.Normal, int minute = 0, int created = 0, Guid? workspace = null, Guid? automation = null)
        => new(Guid.NewGuid(), automation ?? Guid.NewGuid(), priority, FakeClock.DefaultNow.AddMinutes(minute),
            FakeClock.DefaultNow.AddSeconds(created), workspace);

    private List<Guid> Order() => _queue.Snapshot().Select(i => i.RunId).ToList();

    [Fact]
    public void High_priority_arriving_later_goes_first()
    {
        var normal = Item(AutomationPriority.Normal, minute: 0);
        var high = Item(AutomationPriority.High, minute: 5);
        var low = Item(AutomationPriority.Low, minute: -30);

        _queue.Enqueue(normal);
        _queue.Enqueue(low);
        _queue.Enqueue(high);

        Assert.Equal([high.RunId, normal.RunId, low.RunId], Order());
    }

    [Fact]
    public void Same_priority_orders_by_scheduled_time_then_creation()
    {
        var late = Item(minute: 10);
        var early = Item(minute: 1, created: 5);
        var earlyFirst = Item(minute: 1, created: 1);

        _queue.Enqueue(late);
        _queue.Enqueue(early);
        _queue.Enqueue(earlyFirst);

        Assert.Equal([earlyFirst.RunId, early.RunId, late.RunId], Order());
    }

    [Fact]
    public void Take_skips_what_cannot_run_without_losing_its_position()
    {
        var blocked = Item(minute: 0, workspace: Guid.NewGuid());
        var free = Item(minute: 1);
        _queue.Enqueue(blocked);
        _queue.Enqueue(free);

        Assert.True(_queue.TryTake(i => i.WorkspaceId is null, out var taken));

        Assert.Equal(free.RunId, taken!.RunId);
        Assert.Equal([blocked.RunId], Order());
        Assert.False(_queue.TryTake(i => i.WorkspaceId is null, out _));
        Assert.Equal(blocked.RunId, _queue.Snapshot()[0].RunId);
    }

    [Fact]
    public void Enqueuing_the_same_run_again_does_not_duplicate_it_and_remove_works()
    {
        var item = Item();
        _queue.Enqueue(item);
        _queue.Enqueue(item with { Priority = AutomationPriority.High });

        Assert.Equal(1, _queue.Count);
        Assert.Equal(AutomationPriority.High, _queue.Snapshot()[0].Priority);
        Assert.True(_queue.Remove(item.RunId));
        Assert.False(_queue.Remove(item.RunId));
        Assert.Equal(0, _queue.Count);
    }

    [Fact]
    public void Pause_blocks_taking_until_the_time_passes_and_the_longest_pause_wins()
    {
        _queue.Enqueue(Item());
        _queue.PauseUntil(_clock.UtcNow.AddHours(2));
        _queue.PauseUntil(_clock.UtcNow.AddMinutes(10));

        Assert.False(_queue.TryTake(_ => true, out _));
        Assert.Equal(_clock.UtcNow.AddHours(2), _queue.PausedUntilUtc);

        _clock.Advance(TimeSpan.FromHours(2) + TimeSpan.FromSeconds(1));
        Assert.Null(_queue.PausedUntilUtc);
        Assert.True(_queue.TryTake(_ => true, out _));
    }

    [Fact]
    public async Task Waiting_for_a_change_wakes_when_something_is_enqueued_or_times_out()
    {
        var waiting = _queue.WaitForChangeAsync(TimeSpan.FromSeconds(30), CancellationToken.None);
        Assert.False(waiting.IsCompleted);

        _queue.Enqueue(Item());

        await waiting.WaitAsync(TimeSpan.FromSeconds(5));
        await _queue.WaitForChangeAsync(TimeSpan.FromMilliseconds(20), CancellationToken.None);
    }
}

public class WorkspaceLockTests
{
    private readonly InMemoryWorkspaceLock _lock = new();

    [Fact]
    public void Two_runs_cannot_hold_the_same_workspace_at_once()
    {
        var workspace = Guid.NewGuid();
        var a = Guid.NewGuid();
        var b = Guid.NewGuid();

        Assert.True(_lock.TryAcquire(workspace, a));
        Assert.False(_lock.TryAcquire(workspace, b));
        Assert.False(_lock.IsFree(workspace, b));
        Assert.True(_lock.IsFree(workspace, a));
        Assert.True(_lock.TryAcquire(workspace, a));
    }

    [Fact]
    public void Releasing_frees_the_workspace_and_only_the_owner_can_release()
    {
        var workspace = Guid.NewGuid();
        var a = Guid.NewGuid();
        var b = Guid.NewGuid();
        _lock.TryAcquire(workspace, a);

        _lock.Release(workspace, b);
        Assert.False(_lock.TryAcquire(workspace, b));

        _lock.Release(workspace, a);
        Assert.True(_lock.TryAcquire(workspace, b));
    }

    [Fact]
    public void Different_workspaces_do_not_interfere()
    {
        Assert.True(_lock.TryAcquire(Guid.NewGuid(), Guid.NewGuid()));
        Assert.True(_lock.TryAcquire(Guid.NewGuid(), Guid.NewGuid()));
    }
}
