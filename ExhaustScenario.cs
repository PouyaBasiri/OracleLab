using System.Diagnostics;
using Oracle.ManagedDataAccess.Client;

namespace OraclePoolLab;

/// <summary>
/// Scenario "exhaust": no leak at all, every connection is disposed, but queries are slow
/// and concurrency is higher than the pool size, so the pool still runs dry.
/// Needs DBMS_SESSION.SLEEP (Oracle 18c or newer).
/// </summary>
internal static class ExhaustScenario
{
    private const int PoolSize = 5;
    private const int Workers = 10;
    private const int SleepSeconds = 5;

    public static async Task RunAsync()
    {
        var cs = Cs.Pooled($"Max Pool Size={PoolSize};Min Pool Size=0;Connection Timeout=3");
        Console.WriteLine($"{Workers} concurrent workers, each runs a {SleepSeconds}s query. Pool size {PoolSize}, wait limit 3s.");
        Console.WriteLine("Nothing leaks: connections ARE disposed, they are just busy for too long.\n");

        var clock = Stopwatch.StartNew();
        var tasks = Enumerable.Range(1, Workers)
            .Select(id => Task.Run(() => WorkerAsync(id, cs, clock)))
            .ToList();

        await Task.Delay(2000);
        await SessionView.PrintAsync($"2s in (expect {PoolSize} ACTIVE: all of them inside the slow query)");

        var results = await Task.WhenAll(tasks);
        foreach (var o in results.OrderBy(x => x.Id))
        {
            Console.WriteLine($"  worker {o.Id,2}: {(o.Ok ? "OK    " : "FAILED")} {o.Message}");
        }

        Console.WriteLine($"\nSummary: {results.Count(x => x.Ok)} ok, {results.Count(x => !x.Ok)} failed (expected {PoolSize} ok, {Workers - PoolSize} failed).");
        await SessionView.PrintAsync("after all workers finished (expect INACTIVE sessions parked in the pool)");

        OracleConnection.ClearAllPools();
    }

    private static async Task<Outcome> WorkerAsync(int id, string cs, Stopwatch clock)
    {
        try
        {
            await using var conn = await Lab.OpenTaggedAsync(cs);
            await Lab.ExecAsync(conn, $"BEGIN DBMS_SESSION.SLEEP({SleepSeconds}); END;");
            return new Outcome(id, true, $"finished at {Lab.Seconds(clock.Elapsed)}");
        }
        catch (Exception ex)
        {
            return new Outcome(id, false, $"gave up at {Lab.Seconds(clock.Elapsed)}: {Lab.Describe(ex)}");
        }
    }
}
