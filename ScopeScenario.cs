using System.Diagnostics;
using System.Transactions;
using Oracle.ManagedDataAccess.Client;

namespace OraclePoolLab;

/// <summary>
/// Scenario "scope": does a connection that is enlisted in a TransactionScope stay checked out
/// until the scope completes, even after Dispose()? In ADO.NET for SQL Server it does.
/// This is a TEST of that claim for ODP.NET, not a proof: whatever it prints is the finding.
///
/// Case A: work, Dispose, then 6s of unrelated waiting (like an HTTP call) -> connection is free again at once.
/// Case B: the same, but all of it inside a TransactionScope.
/// While the holders wait, late-coming workers try to get a connection from a pool of 2.
/// </summary>
internal static class ScopeScenario
{
    private const int PoolSize = 2;
    private const int Holders = 2;
    private const int Latecomers = 4;
    private const int HoldSeconds = 6;

    public static async Task RunAsync()
    {
        var cs = Cs.Pooled($"Max Pool Size={PoolSize};Min Pool Size=0;Connection Timeout=3");
        Console.WriteLine($"Pool size {PoolSize}. {Holders} holders use a connection, dispose it, then wait {HoldSeconds}s.");
        Console.WriteLine($"After 1s, {Latecomers} latecomers each try to get a connection (wait limit 3s).");

        await CaseAsync("Case A: no TransactionScope (expect all latecomers OK)", useScope: false, cs);
        OracleConnection.ClearAllPools();
        await Task.Delay(2000);
        await CaseAsync("Case B: inside TransactionScope (if connections stay enlisted, expect latecomers to FAIL)", useScope: true, cs);
        OracleConnection.ClearAllPools();
    }

    private static async Task CaseAsync(string title, bool useScope, string cs)
    {
        Console.WriteLine($"\n{title}");
        var clock = Stopwatch.StartNew();
        var tasks = new List<Task<Outcome>>();

        for (var i = 1; i <= Holders; i++)
        {
            var id = i;
            tasks.Add(Task.Run(() => HolderAsync(id, useScope, cs, clock)));
        }

        await Task.Delay(1000);

        for (var i = 1; i <= Latecomers; i++)
        {
            var id = 100 + i;
            tasks.Add(Task.Run(() => LatecomerAsync(id, cs, clock)));
        }

        var results = await Task.WhenAll(tasks);
        foreach (var o in results.OrderBy(x => x.Id))
        {
            var role = o.Id < 100 ? "holder   " : "latecomer";
            Console.WriteLine($"  {role} {o.Id,3}: {(o.Ok ? "OK    " : "FAILED")} {o.Message}");
        }

        var late = results.Where(x => x.Id >= 100).ToList();
        Console.WriteLine($"  -> latecomers: {late.Count(x => x.Ok)} ok, {late.Count(x => !x.Ok)} failed");
    }

    private static async Task<Outcome> HolderAsync(int id, bool useScope, string cs, Stopwatch clock)
    {
        try
        {
            if (useScope)
            {
                using var scope = new TransactionScope(
                    TransactionScopeOption.Required,
                    TimeSpan.FromSeconds(30),
                    TransactionScopeAsyncFlowOption.Enabled);
                await UseAndDisposeConnectionAsync(cs);
                await Task.Delay(TimeSpan.FromSeconds(HoldSeconds));   // stands in for an HTTP call inside the scope
                scope.Complete();
            }
            else
            {
                await UseAndDisposeConnectionAsync(cs);
                await Task.Delay(TimeSpan.FromSeconds(HoldSeconds));
            }
            return new Outcome(id, true, $"finished at {Lab.Seconds(clock.Elapsed)}");
        }
        catch (Exception ex)
        {
            return new Outcome(id, false, $"failed at {Lab.Seconds(clock.Elapsed)}: {Lab.Describe(ex)}");
        }
    }

    private static async Task<Outcome> LatecomerAsync(int id, string cs, Stopwatch clock)
    {
        try
        {
            await using var conn = await Lab.OpenTaggedAsync(cs);
            return new Outcome(id, true, $"got a connection at {Lab.Seconds(clock.Elapsed)}");
        }
        catch (Exception ex)
        {
            return new Outcome(id, false, $"gave up at {Lab.Seconds(clock.Elapsed)}: {Lab.Describe(ex)}");
        }
    }

    private static async Task UseAndDisposeConnectionAsync(string cs)
    {
        await using var conn = await Lab.OpenTaggedAsync(cs);
        await Lab.ScalarAsync(conn, "SELECT 1 FROM dual");
    }
}
