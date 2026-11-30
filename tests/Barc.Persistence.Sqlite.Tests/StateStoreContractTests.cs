using Barc.Core.Persistence;
using Barc.Core.Tasks;
using static Barc.Persistence.Sqlite.Tests.TestData;

namespace Barc.Persistence.Sqlite.Tests;

/// <summary>
/// The behavior every <see cref="IStateStore"/> must have. Run against the in-memory and SQLite implementations so that
/// tests written against the in-memory store remain valid for production.
/// </summary>
public abstract class StateStoreContractTests
{
    private static CancellationToken Token => TestContext.Current.CancellationToken;

    protected abstract IStateStore CreateStore();

    [Fact]
    public async Task Tasks_round_trip_with_their_complete_history()
    {
        var store = CreateStore();
        var original = BusyTask();
        await using (var tx = await store.BeginAsync(Token))
        {
            await tx.Tasks.SaveAsync(original, 0, Token);
            await tx.CommitAsync(Token);
        }

        await using var read = await store.BeginAsync(Token);
        var loaded = await read.Tasks.GetAsync(original.Id, Token);
        Assert.NotNull(loaded);
        Assert.Equal(original.EventCount + 1, loaded.Version);
        Assert.Equivalent(original.ToSnapshot(), loaded.Task.ToSnapshot(), strict: true);
        Assert.Equal(original.History, loaded.Task.History);
        Assert.Equal(original.Attempts, loaded.Task.Attempts);
        Assert.Equal(original.State, loaded.Task.State);
    }

    [Fact]
    public async Task Saving_appends_only_new_events()
    {
        var store = CreateStore();
        var task = NewTask();
        await Save(store, task, 0);

        var stored = await Load(store, task.Id);
        stored.Task.TransitionTo(TaskState.Evaluated, SystemActor, "scored", Now);
        stored.Task.TransitionTo(TaskState.Deferred, Maintainer, "later", Now);
        await Save(store, stored.Task, stored.Version);

        var reloaded = await Load(store, task.Id);
        Assert.Equal(1, stored.Version);   // stored with no events
        Assert.Equal(3, reloaded.Version);
        Assert.Equal(TaskState.Deferred, reloaded.Task.State);
    }

    [Fact]
    public async Task Missing_tasks_load_as_null()
    {
        await using var tx = await CreateStore().BeginAsync(Token);
        Assert.Null(await tx.Tasks.GetAsync(new TaskId(Guid.NewGuid()), Token));
    }

    [Fact]
    public async Task Creating_an_existing_task_conflicts()
    {
        var store = CreateStore();
        var task = NewTask();
        await Save(store, task, 0);
        await Assert.ThrowsAsync<ConcurrencyConflictException>(() => Save(store, task, 0));
    }

    [Fact]
    public async Task Saving_a_stale_version_conflicts()
    {
        var store = CreateStore();
        var task = NewTask();
        await Save(store, task, 0);
        var first = await Load(store, task.Id);
        var second = await Load(store, task.Id);

        first.Task.TransitionTo(TaskState.Evaluated, SystemActor, "first writer", Now);
        await Save(store, first.Task, first.Version);

        second.Task.TransitionTo(TaskState.Rejected, Maintainer, "second writer", Now);
        await Assert.ThrowsAsync<ConcurrencyConflictException>(() => Save(store, second.Task, second.Version));
        Assert.Equal(TaskState.Evaluated, (await Load(store, task.Id)).Task.State);
    }

    [Fact]
    public async Task Concurrent_saves_of_the_same_version_let_exactly_one_succeed()
    {
        var store = CreateStore();
        var task = NewTask();
        await Save(store, task, 0);
        var copies = new[] { await Load(store, task.Id), await Load(store, task.Id) };
        copies[0].Task.TransitionTo(TaskState.Evaluated, SystemActor, "writer A", Now);
        copies[1].Task.TransitionTo(TaskState.Rejected, Maintainer, "writer B", Now);

        var results = await Task.WhenAll(copies.Select(copy => Task.Run(async () =>
        {
            try
            {
                await Save(store, copy.Task, copy.Version);
                return true;
            }
            catch (ConcurrencyConflictException)
            {
                return false;
            }
        })));

        Assert.Single(results, succeeded => succeeded);
        Assert.Equal(2, (await Load(store, task.Id)).Version);
    }

    [Fact]
    public async Task Uncommitted_transactions_leave_no_partial_state()
    {
        var store = CreateStore();
        var task = NewTask();
        var finding = Finding();
        await using (var tx = await store.BeginAsync(Token))
        {
            await tx.Tasks.SaveAsync(task, 0, Token);
            await tx.Findings.AddAsync(finding, Token);
            await tx.Values.SetAsync("suppressions", "fp1:x", "won't fix", Token);
            Assert.NotNull(await tx.Tasks.GetAsync(task.Id, Token));   // read-your-writes
        }

        await using var read = await store.BeginAsync(Token);
        Assert.Null(await read.Tasks.GetAsync(task.Id, Token));
        Assert.Null(await read.Findings.GetAsync(finding.Id, Token));
        Assert.Null(await read.Values.GetAsync("suppressions", "fp1:x", Token));
    }

    [Fact]
    public async Task A_conflict_rolls_back_the_whole_transaction()
    {
        var store = CreateStore();
        var existing = NewTask();
        await Save(store, existing, 0);

        await using (var tx = await store.BeginAsync(Token))
        {
            await tx.Values.SetAsync("runs", "run-1", "started", Token);
            await Assert.ThrowsAsync<ConcurrencyConflictException>(() => tx.Tasks.SaveAsync(existing, 0, Token));
        }

        await using var read = await store.BeginAsync(Token);
        Assert.Null(await read.Values.GetAsync("runs", "run-1", Token));
    }

    [Fact]
    public async Task Findings_round_trip_and_are_found_by_fingerprint_in_insertion_order()
    {
        var store = CreateStore();
        var shared = Fingerprint('e');
        var first = Finding(shared);
        var second = Finding(shared) with { Title = "second observation" };
        var other = Finding(Fingerprint('f'));
        await using (var tx = await store.BeginAsync(Token))
        {
            await tx.Findings.AddAsync(first, Token);
            await tx.Findings.AddAsync(other, Token);
            await tx.Findings.AddAsync(second, Token);
            await tx.CommitAsync(Token);
        }

        await using var read = await store.BeginAsync(Token);
        Assert.Equivalent(first, await read.Findings.GetAsync(first.Id, Token), strict: true);
        var matches = await read.Findings.FindByFingerprintAsync(shared, Token);
        Assert.Equal([first.Id, second.Id], matches.Select(f => f.Id));
        Assert.Empty(await read.Findings.FindByFingerprintAsync(Fingerprint('9'), Token));
    }

    [Fact]
    public async Task Duplicate_finding_ids_conflict()
    {
        var store = CreateStore();
        var finding = Finding();
        await using (var tx = await store.BeginAsync(Token))
        {
            await tx.Findings.AddAsync(finding, Token);
            await tx.CommitAsync(Token);
        }

        await using var again = await store.BeginAsync(Token);
        await Assert.ThrowsAsync<ConcurrencyConflictException>(() => again.Findings.AddAsync(finding, Token));
    }

    [Fact]
    public async Task Values_can_be_set_replaced_and_deleted()
    {
        var store = CreateStore();
        await using (var tx = await store.BeginAsync(Token))
        {
            await tx.Values.SetAsync("ns", "k", "one", Token);
            await tx.Values.SetAsync("ns", "k", "two", Token);
            await tx.Values.SetAsync("other", "k", "x", Token);
            await tx.CommitAsync(Token);
        }

        await using (var tx = await store.BeginAsync(Token))
        {
            Assert.Equal("two", await tx.Values.GetAsync("ns", "k", Token));
            Assert.True(await tx.Values.DeleteAsync("ns", "k", Token));
            Assert.False(await tx.Values.DeleteAsync("ns", "missing", Token));
            Assert.Null(await tx.Values.GetAsync("ns", "k", Token));
            await tx.CommitAsync(Token);
        }

        await using var read = await store.BeginAsync(Token);
        Assert.Null(await read.Values.GetAsync("ns", "k", Token));
        Assert.Equal("x", await read.Values.GetAsync("other", "k", Token));
    }

    [Theory]
    [InlineData("", "k")]
    [InlineData("ns", "")]
    [InlineData("ns", "a\nb")]
    public async Task Invalid_value_names_are_rejected(string ns, string key)
    {
        await using var tx = await CreateStore().BeginAsync(Token);
        await Assert.ThrowsAnyAsync<ArgumentException>(() => tx.Values.SetAsync(ns, key, "v", Token));
    }

    [Fact]
    public async Task Expected_versions_must_be_plausible()
    {
        await using var tx = await CreateStore().BeginAsync(Token);
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() => tx.Tasks.SaveAsync(NewTask(), 2, Token));
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() => tx.Tasks.SaveAsync(NewTask(), -1, Token));
    }

    [Fact]
    public async Task Completed_transactions_cannot_be_reused()
    {
        var tx = await CreateStore().BeginAsync(Token);
        await tx.CommitAsync(Token);
        await Assert.ThrowsAsync<ObjectDisposedException>(() => tx.CommitAsync(Token));
        await Assert.ThrowsAsync<ObjectDisposedException>(() => tx.Values.GetAsync("ns", "k", Token));
        await tx.DisposeAsync();
    }

    private static async Task Save(IStateStore store, EngineeringTask task, long expectedVersion)
    {
        await using var tx = await store.BeginAsync(Token);
        await tx.Tasks.SaveAsync(task, expectedVersion, Token);
        await tx.CommitAsync(Token);
    }

    private static async Task<StoredTask> Load(IStateStore store, TaskId id)
    {
        await using var tx = await store.BeginAsync(Token);
        return await tx.Tasks.GetAsync(id, Token) ?? throw new InvalidOperationException("Task not found.");
    }
}

public sealed class InMemoryStateStoreContractTests : StateStoreContractTests
{
    protected override IStateStore CreateStore() => new InMemoryStateStore();
}

public sealed class SqliteStateStoreContractTests : StateStoreContractTests, IDisposable
{
    private readonly string _directory = Directory.CreateTempSubdirectory("barc-sqlite-contract-").FullName;

    public void Dispose() => Directory.Delete(_directory, recursive: true);

    protected override IStateStore CreateStore() => SqliteStateStore.Open(Path.Combine(_directory, Guid.NewGuid().ToString("N") + ".db"));
}
