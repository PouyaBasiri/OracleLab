using Oracle.ManagedDataAccess.Client;

namespace OraclePoolLab;

/// <summary>
/// Scenario "leak": connections that are opened and never disposed use up the pool.
/// Phase 1 is the buggy pattern, phase 2 is the fixed pattern, on the same tiny pool.
/// </summary>
internal static class LeakScenario
{
    private const int PoolSize = 5;

    public static async Task RunAsync()
    {
        var cs = Cs.Pooled($"Max Pool Size={PoolSize};Min Pool Size=0;Connection Timeout=3");
        Console.WriteLine($"Pool: Max Pool Size={PoolSize}, Connection Timeout=3s. Each phase opens {PoolSize + 2} connections one after another.");

        Console.WriteLine("\nPhase 1: BUGGY code (connections are never disposed)");
        var leaked = new List<OracleConnection>();   // keeps them reachable, like a real leak
        for (var i = 1; i <= PoolSize + 2; i++)
        {
            var started = DateTime.UtcNow;
            try
            {
                leaked.Add(await Lab.OpenTaggedAsync(cs));
                Console.WriteLine($"  open #{i}: OK ({(DateTime.UtcNow - started).TotalSeconds:F1}s)");
            }
            catch (Exception ex)
            {
                Console.WriteLine($"  open #{i}: FAILED after {(DateTime.UtcNow - started).TotalSeconds:F1}s -> {Lab.Describe(ex)}");
            }
        }
        await SessionView.PrintAsync($"while leaked (expect {PoolSize} INACTIVE, the pool is full of idle but checked-out sessions)");

        // Clean up between phases so phase 2 starts from an empty pool.
        foreach (var c in leaked)
        {
            await c.DisposeAsync();
        }
        leaked.Clear();
        OracleConnection.ClearAllPools();
        await Task.Delay(2000);

        Console.WriteLine("\nPhase 2: FIXED code (await using returns every connection to the pool)");
        for (var i = 1; i <= PoolSize + 2; i++)
        {
            var started = DateTime.UtcNow;
            try
            {
                await using var conn = await Lab.OpenTaggedAsync(cs);
                Console.WriteLine($"  open #{i}: OK ({(DateTime.UtcNow - started).TotalSeconds:F1}s)");
            }
            catch (Exception ex)
            {
                Console.WriteLine($"  open #{i}: FAILED after {(DateTime.UtcNow - started).TotalSeconds:F1}s -> {Lab.Describe(ex)}");
            }
        }
        await SessionView.PrintAsync("after fixed loop (expect 1 INACTIVE: one physical connection reused 7 times)");

        OracleConnection.ClearAllPools();
    }
}
