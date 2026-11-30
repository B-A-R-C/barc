using Barc.Core.Budget;
using Barc.Core.Domain;

namespace Barc.Persistence.Sqlite.Tests;

internal sealed class ManualTimeProvider(DateTimeOffset start) : TimeProvider
{
    public DateTimeOffset Now { get; set; } = start;

    public override DateTimeOffset GetUtcNow() => Now;
}

/// <summary>Budget ledger rules, run against every <see cref="ILedgerStorage"/>.</summary>
public abstract class BudgetLedgerContractTests
{
    protected static readonly Actor Operator = new(ActorKind.Human, "operator");
    protected static readonly Actor Agent = new(ActorKind.Agent, "session-1");
    protected static readonly BudgetScope Task1 = new("task:1");
    protected static readonly BudgetScope Month = new("month:2026-11");

    private readonly ManualTimeProvider _clock = new(new DateTimeOffset(2026, 11, 30, 12, 0, 0, TimeSpan.Zero));
    private int _keys;

    protected static CancellationToken Token => TestContext.Current.CancellationToken;

    protected abstract ILedgerStorage CreateStorage();

    protected static Money Usd(decimal amount) => new(amount, "USD");

    protected static ReservationRequest Request(string key, decimal amount, params (BudgetScope Scope, decimal Limit)[] scopes) =>
        new(key, Usd(amount), [.. scopes.Select(s => new ScopeLimit(s.Scope, Usd(s.Limit)))], TimeSpan.FromMinutes(30), "run-1", "task-1");

    protected static CostRecord Reported(decimal amount, string currency = "USD") =>
        new(CostKind.Reported, new Money(amount, currency), new TokenUsage(1000, 100, 0, 0), "anthropic", "model-x", null, DateTimeOffset.UnixEpoch, "provider-response");

    protected async Task<BudgetLedger> InitializedLedger(ILedgerStorage? storage = null)
    {
        var ledger = new BudgetLedger(storage ?? CreateStorage(), _clock);
        await ledger.InitializeAsync("init", Operator, "test setup", Token);
        return ledger;
    }

    private string Key() => $"op-{Interlocked.Increment(ref _keys)}";

    [Fact]
    public async Task An_uninitialized_ledger_denies_everything()
    {
        var ledger = new BudgetLedger(CreateStorage(), _clock);
        var outcome = await ledger.TryReserveAsync(Request("r1", 1m, (Task1, 10m)), Token);
        Assert.Equal(new ReservationDenied(DenialReason.LedgerNotInitialized, null, null), outcome);
        Assert.Equal(0m, (await ledger.GetBalanceAsync(Task1, Token)).Spent);
    }

    [Fact]
    public async Task Only_humans_initialize() =>
        await Assert.ThrowsAsync<ArgumentException>(() => new BudgetLedger(CreateStorage(), _clock).InitializeAsync("i", Agent, "self-service", Token));

    [Fact]
    public async Task Reserve_commit_release_keep_balances_exact()
    {
        var ledger = await InitializedLedger();
        var first = Assert.IsType<Reservation>(await ledger.TryReserveAsync(Request("r1", 1.00m, (Task1, 5m), (Month, 100m)), Token));
        Assert.Equal(_clock.Now.AddMinutes(30), first.ExpiresAt);
        Assert.Equal(1.00m, (await ledger.GetBalanceAsync(Month, Token)).Reserved);

        var commit = await ledger.CommitAsync("c1", first.Id, Reported(0.60m), Token);
        Assert.False(commit.Overrun);
        var month = await ledger.GetBalanceAsync(Month, Token);
        Assert.Equal((0.60m, 0m, 0.60m, "USD"), (month.Committed, month.Reserved, month.Spent, month.Currency));

        var second = Assert.IsType<Reservation>(await ledger.TryReserveAsync(Request("r2", 2.00m, (Task1, 5m), (Month, 100m)), Token));
        await ledger.ReleaseAsync("rel", second.Id, Token);
        Assert.Equal(0.60m, (await ledger.GetBalanceAsync(Task1, Token)).Spent);
    }

    [Fact]
    public async Task Limits_include_committed_and_open_reservations()
    {
        var ledger = await InitializedLedger();
        Assert.IsType<Reservation>(await ledger.TryReserveAsync(Request("r1", 3m, (Task1, 5m)), Token));
        var denied = Assert.IsType<ReservationDenied>(await ledger.TryReserveAsync(Request("r2", 2.01m, (Task1, 5m)), Token));
        Assert.Equal((DenialReason.InsufficientBudget, Task1, Usd(2m)), (denied.Reason, denied.Scope!.Value, denied.Remaining!.Value));
        Assert.IsType<Reservation>(await ledger.TryReserveAsync(Request("r3", 2.00m, (Task1, 5m)), Token));
    }

    [Fact]
    public async Task A_reservation_must_fit_every_scope_or_nothing_is_appended()
    {
        var ledger = await InitializedLedger();
        Assert.IsType<Reservation>(await ledger.TryReserveAsync(Request("fill", 9m, (Month, 10m)), Token));
        var before = await ledger.GetBalanceAsync(Task1, Token);

        var denied = Assert.IsType<ReservationDenied>(await ledger.TryReserveAsync(Request("r", 2m, (Task1, 5m), (Month, 10m)), Token));

        Assert.Equal(Month, denied.Scope);
        Assert.Equal(before, await ledger.GetBalanceAsync(Task1, Token));
        Assert.Equal(9m, (await ledger.GetBalanceAsync(Month, Token)).Spent);
    }

    [Fact]
    public async Task Overruns_are_recorded_in_full_and_block_the_scope_until_acknowledged()
    {
        var ledger = await InitializedLedger();
        var reservation = Assert.IsType<Reservation>(await ledger.TryReserveAsync(Request("r1", 1m, (Task1, 50m), (Month, 100m)), Token));
        var commit = await ledger.CommitAsync("c1", reservation.Id, Reported(1.50m), Token);

        Assert.True(commit.Overrun);
        Assert.Equal(1.50m, (await ledger.GetBalanceAsync(Month, Token)).Committed);
        Assert.True((await ledger.GetBalanceAsync(Month, Token)).OverrunBlocked);
        var denied = Assert.IsType<ReservationDenied>(await ledger.TryReserveAsync(Request("r2", 0.01m, (Month, 100m)), Token));
        Assert.Equal(DenialReason.ScopeOverrun, denied.Reason);

        await Assert.ThrowsAsync<ArgumentException>(() => ledger.AcknowledgeOverrunAsync("a0", Month, Agent, "fine", Token));
        await ledger.AcknowledgeOverrunAsync("a1", Month, Operator, "provider reported more cache writes than estimated", Token);
        Assert.IsType<Reservation>(await ledger.TryReserveAsync(Request("r3", 0.01m, (Month, 100m)), Token));
        await Assert.ThrowsAsync<InvalidOperationException>(() => ledger.AcknowledgeOverrunAsync("a2", Month, Operator, "again", Token));
    }

    [Fact]
    public async Task Expired_leases_keep_counting_as_spent_until_an_operator_releases_them()
    {
        var ledger = await InitializedLedger();
        var stale = Assert.IsType<Reservation>(await ledger.TryReserveAsync(Request("r1", 4m, (Task1, 5m)), Token));
        _clock.Now = _clock.Now.AddHours(1);

        Assert.Equal(4m, (await ledger.GetBalanceAsync(Task1, Token)).Reserved);
        Assert.IsType<ReservationDenied>(await ledger.TryReserveAsync(Request("r2", 2m, (Task1, 5m)), Token));
        await Assert.ThrowsAsync<InvalidOperationException>(() => ledger.ReleaseAsync("rel", stale.Id, Token));
        await Assert.ThrowsAsync<ArgumentException>(() => ledger.ReleaseExpiredAsync("rel-agent", stale.Id, Agent, "trust me", Token));
        await Assert.ThrowsAnyAsync<ArgumentException>(() => ledger.ReleaseExpiredAsync("rel-noreason", stale.Id, Operator, " ", Token));

        await ledger.ReleaseExpiredAsync("rel-op", stale.Id, Operator, "provider console shows no request", Token);
        Assert.Equal(0m, (await ledger.GetBalanceAsync(Task1, Token)).Spent);
    }

    [Fact]
    public async Task Late_commits_reconcile_expired_reservations()
    {
        var ledger = await InitializedLedger();
        var reservation = Assert.IsType<Reservation>(await ledger.TryReserveAsync(Request("r1", 2m, (Task1, 5m)), Token));
        _clock.Now = _clock.Now.AddHours(2);
        await ledger.CommitAsync("late", reservation.Id, Reported(1.25m), Token);
        var balance = await ledger.GetBalanceAsync(Task1, Token);
        Assert.Equal((1.25m, 0m), (balance.Committed, balance.Reserved));
    }

    [Fact]
    public async Task Unexpired_reservations_cannot_be_released_as_expired()
    {
        var ledger = await InitializedLedger();
        var reservation = Assert.IsType<Reservation>(await ledger.TryReserveAsync(Request("r1", 1m, (Task1, 5m)), Token));
        await Assert.ThrowsAsync<InvalidOperationException>(() => ledger.ReleaseExpiredAsync("x", reservation.Id, Operator, "why not", Token));
    }

    [Fact]
    public async Task Replays_return_the_original_result_and_append_nothing()
    {
        var ledger = await InitializedLedger();
        var request = Request("same-key", 1m, (Task1, 5m));
        var first = await ledger.TryReserveAsync(request, Token);
        var replay = await ledger.TryReserveAsync(request, Token);

        Assert.Equal(first, replay);
        Assert.Equal(1m, (await ledger.GetBalanceAsync(Task1, Token)).Reserved);

        var reservation = (Reservation)first;
        var commit = await ledger.CommitAsync("commit-key", reservation.Id, Reported(0.5m), Token);
        Assert.Equal(commit, await ledger.CommitAsync("commit-key", reservation.Id, Reported(0.5m), Token));
        Assert.Equal(0.5m, (await ledger.GetBalanceAsync(Task1, Token)).Committed);
    }

    [Fact]
    public async Task Denials_are_replayed_too()
    {
        var ledger = await InitializedLedger();
        var reservation = Assert.IsType<Reservation>(await ledger.TryReserveAsync(Request("fill", 5m, (Task1, 5m)), Token));
        var request = Request("denied-key", 1m, (Task1, 5m));
        var denied = Assert.IsType<ReservationDenied>(await ledger.TryReserveAsync(request, Token));
        await ledger.ReleaseAsync("free", reservation.Id, Token);

        Assert.Equal(denied, await ledger.TryReserveAsync(request, Token));   // the original result, not a new decision
    }

    [Fact]
    public async Task Reusing_a_key_for_a_different_request_is_rejected()
    {
        var ledger = await InitializedLedger();
        await ledger.TryReserveAsync(Request("k", 1m, (Task1, 5m)), Token);
        await Assert.ThrowsAsync<IdempotencyKeyReusedException>(() => ledger.TryReserveAsync(Request("k", 2m, (Task1, 5m)), Token));
    }

    [Fact]
    public async Task Currencies_are_never_converted()
    {
        var ledger = await InitializedLedger();
        var eurLimit = new ReservationRequest("r1", Usd(1m), [new ScopeLimit(Task1, new Money(10m, "EUR"))], TimeSpan.FromMinutes(5));
        Assert.Equal(DenialReason.CurrencyMismatch, Assert.IsType<ReservationDenied>(await ledger.TryReserveAsync(eurLimit, Token)).Reason);

        var reservation = Assert.IsType<Reservation>(await ledger.TryReserveAsync(Request("r2", 1m, (Task1, 10m)), Token));
        var eurRequest = new ReservationRequest("r3", new Money(1m, "EUR"), [new ScopeLimit(Task1, new Money(10m, "EUR"))], TimeSpan.FromMinutes(5));
        Assert.Equal(DenialReason.CurrencyMismatch, Assert.IsType<ReservationDenied>(await ledger.TryReserveAsync(eurRequest, Token)).Reason);
        await Assert.ThrowsAsync<ArgumentException>(() => ledger.CommitAsync("c", reservation.Id, Reported(1m, "EUR"), Token));
    }

    [Fact]
    public async Task Commits_need_actual_costs_and_close_the_reservation_once()
    {
        var ledger = await InitializedLedger();
        var reservation = Assert.IsType<Reservation>(await ledger.TryReserveAsync(Request("r1", 1m, (Task1, 5m)), Token));
        var estimate = new CostRecord(CostKind.Estimated, Usd(1m), null, "p", "m", "v1", DateTimeOffset.UnixEpoch, null);
        await Assert.ThrowsAsync<ArgumentException>(() => ledger.CommitAsync("c0", reservation.Id, estimate, Token));
        await ledger.CommitAsync("c1", reservation.Id, Reported(1m), Token);
        await Assert.ThrowsAsync<InvalidOperationException>(() => ledger.CommitAsync("c2", reservation.Id, Reported(1m), Token));
        await Assert.ThrowsAsync<InvalidOperationException>(() => ledger.ReleaseAsync("rel", reservation.Id, Token));
        await Assert.ThrowsAsync<InvalidOperationException>(() => ledger.CommitAsync("c3", new ReservationId(Guid.NewGuid()), Reported(1m), Token));
    }

    [Fact]
    public async Task Operator_adjustments_change_spend_and_are_audited()
    {
        var ledger = await InitializedLedger();
        await ledger.AdjustAsync(Key(), [Task1, Month], Usd(2.5m), Operator, "invoice reconciliation", Token);
        await ledger.AdjustAsync(Key(), [Month], Usd(-0.5m), Operator, "refund", Token);
        Assert.Equal((2.5m, 2.0m), ((await ledger.GetBalanceAsync(Task1, Token)).Adjusted, (await ledger.GetBalanceAsync(Month, Token)).Spent));
        await Assert.ThrowsAsync<ArgumentException>(() => ledger.AdjustAsync(Key(), [Month], Usd(1m), Agent, "self-service", Token));
        await Assert.ThrowsAsync<ArgumentException>(() => ledger.AdjustAsync(Key(), [Month], new Money(1m, "EUR"), Operator, "wrong currency", Token));
    }

    [Theory]
    [InlineData(-1, 30, 1)]
    [InlineData(1, 0, 1)]
    [InlineData(1, 30, 0)]
    public async Task Invalid_requests_are_rejected(int amount, int leaseMinutes, int scopes)
    {
        var ledger = await InitializedLedger();
        var request = new ReservationRequest("k", Usd(amount), [.. Enumerable.Repeat(new ScopeLimit(Task1, Usd(10m)), scopes)], TimeSpan.FromMinutes(leaseMinutes));
        await Assert.ThrowsAsync<ArgumentException>(() => ledger.TryReserveAsync(request, Token));
    }

    [Fact]
    public async Task Duplicate_scopes_are_rejected()
    {
        var ledger = await InitializedLedger();
        await Assert.ThrowsAsync<ArgumentException>(() => ledger.TryReserveAsync(Request("k", 1m, (Task1, 5m), (Task1, 5m)), Token));
    }
}

public sealed class InMemoryBudgetLedgerTests : BudgetLedgerContractTests, IDisposable
{
    private readonly List<InMemoryLedgerStorage> _storages = [];

    public void Dispose() => _storages.ForEach(s => s.Dispose());

    protected override ILedgerStorage CreateStorage()
    {
        var storage = new InMemoryLedgerStorage();
        _storages.Add(storage);
        return storage;
    }
}

public sealed class SqliteBudgetLedgerTests : BudgetLedgerContractTests, IDisposable
{
    private readonly string _directory = Directory.CreateTempSubdirectory("barc-ledger-").FullName;

    public void Dispose() => Directory.Delete(_directory, recursive: true);

    protected override ILedgerStorage CreateStorage() => new SqliteLedgerStorage(SqliteStateStore.Open(Path.Combine(_directory, Guid.NewGuid().ToString("N") + ".db")));

    [Fact]
    public async Task Hundred_concurrent_reservations_against_room_for_ten_yield_exactly_ten()
    {
        var store = SqliteStateStore.Open(Path.Combine(_directory, "concurrent.db"));
        var ledger = await InitializedLedger(new SqliteLedgerStorage(store));

        var outcomes = await Task.WhenAll(Enumerable.Range(0, 100).Select(i => Task.Run(() =>
            new BudgetLedger(new SqliteLedgerStorage(store), TimeProvider.System).TryReserveAsync(Request($"parallel-{i}", 1m, (Month, 10m)), Token))));

        Assert.Equal(10, outcomes.Count(o => o is Reservation));
        Assert.Equal(90, outcomes.Count(o => o is ReservationDenied { Reason: DenialReason.InsufficientBudget }));
        Assert.Equal(10m, (await ledger.GetBalanceAsync(Month, Token)).Spent);
    }

    [Fact]
    public async Task Reservations_survive_reopening_the_store()
    {
        var path = Path.Combine(_directory, "reopen.db");
        var ledger = await InitializedLedger(new SqliteLedgerStorage(SqliteStateStore.Open(path)));
        Assert.IsType<Reservation>(await ledger.TryReserveAsync(Request("r1", 3m, (Month, 10m)), Token));

        var reopened = new BudgetLedger(new SqliteLedgerStorage(SqliteStateStore.Open(path)), TimeProvider.System);
        Assert.Equal(3m, (await reopened.GetBalanceAsync(Month, Token)).Reserved);
        Assert.IsType<ReservationDenied>(await reopened.TryReserveAsync(Request("r2", 8m, (Month, 10m)), Token));
    }

    [Fact]
    public async Task A_lost_store_treats_every_scope_as_exhausted_until_an_operator_initializes_it()
    {
        await InitializedLedger(new SqliteLedgerStorage(SqliteStateStore.Open(Path.Combine(_directory, "original.db"))));
        var replacement = new BudgetLedger(new SqliteLedgerStorage(SqliteStateStore.Open(Path.Combine(_directory, "replacement.db"))), TimeProvider.System);
        var denied = Assert.IsType<ReservationDenied>(await replacement.TryReserveAsync(Request("r1", 0.01m, (Month, 1000m)), Token));
        Assert.Equal(DenialReason.LedgerNotInitialized, denied.Reason);
    }

    [Fact]
    public async Task Ledger_tables_are_append_only()
    {
        var path = Path.Combine(_directory, "triggers.db");
        var ledger = await InitializedLedger(new SqliteLedgerStorage(SqliteStateStore.Open(path)));
        await ledger.TryReserveAsync(Request("r1", 1m, (Month, 10m)), Token);

        foreach (var sql in new[]
        {
            "UPDATE ledger_entries SET amount = '0'",
            "DELETE FROM ledger_entries",
            "DELETE FROM ledger_entry_scopes",
            "UPDATE ledger_operations SET outcome = '{}'",
        })
        {
            using var connection = new Microsoft.Data.Sqlite.SqliteConnection($"Data Source={path};Pooling=False");
            connection.Open();
            using var command = connection.CreateCommand();
            command.CommandText = sql;
            var ex = Assert.Throws<Microsoft.Data.Sqlite.SqliteException>(() => command.ExecuteNonQuery());
            Assert.Contains("append-only", ex.Message, StringComparison.Ordinal);
        }
    }
}
