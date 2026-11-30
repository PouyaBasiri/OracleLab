using System.Diagnostics;
using Oracle.ManagedDataAccess.Client;

namespace OraclePoolLab;

/// <summary>
/// Scenario "warmup": cost of the first burst of requests with a cold pool versus a pool
/// that was filled at startup with Min Pool Size plus an explicit warm-up.
/// Set IDLE_WAIT_SEC (for example 300) to also measure a burst after the pool has been idle.
/// </summary>
internal static class WarmupScenario
{
    private const int Burst = 10;

    public static async Task RunAsync()
    {
        await MeasureAsync("A: Min Pool Size=0, no warm-up", Cs.Pooled("Max Pool Size=20;Min Pool Size=0"), warmupConnections: 0);
        OracleConnection.ClearAllPools();
        await Task.Delay(2000);
        await MeasureAsync("B: Min Pool Size=10 plus warm-up at startup", Cs.Pooled("Max Pool Size=20;Min Pool Size=10"), warmupConnections: 10);
        OracleConnection.ClearAllPools();
    }

    private static async Task MeasureAsync(string title, string cs, int warmupConnections)
    {
        Console.WriteLine($"\n{title}");

        if (warmupConnections > 0)
        {
            var sw = Stopwatch.StartNew();
            var opened = await Task.WhenAll(
                Enumerable.Range(0, warmupConnections)
                    .Select(_ => Task.Run(() => Lab.OpenTaggedAsync(cs, roundTrip: false))));
            foreach (var c in opened)
            {
                await c.DisposeAsync();   // returned to the pool, physical connections stay open
            }
            Console.WriteLine($"  warm-up of {warmupConnections} connections took {sw.ElapsedMilliseconds} ms (paid at startup, not by a user request)");
        }

        await BurstAsync("first burst", cs);
        await BurstAsync("second burst", cs);

        if (int.TryParse(Environment.GetEnvironmentVariable("IDLE_WAIT_SEC"), out var idle) && idle > 0)
        {
            Console.WriteLine($"  waiting {idle}s with the pool idle ...");
            await Task.Delay(TimeSpan.FromSeconds(idle));
            await BurstAsync("burst after idle", cs);
        }
    }

    private static async Task BurstAsync(string label, string cs)
    {
        var all = Stopwatch.StartNew();
        var times = await Task.WhenAll(
            Enumerable.Range(0, Burst).Select(_ => Task.Run(async () =>
            {
                var sw = Stopwatch.StartNew();
                await using var conn = await Lab.OpenTaggedAsync(cs);
                return sw.ElapsedMilliseconds;
            })));

        Console.WriteLine(
            $"  {label,-17}: {Burst} concurrent requests done in {all.ElapsedMilliseconds} ms " +
            $"(per request min/avg/max = {times.Min()}/{times.Average():F0}/{times.Max()} ms)");
    }
}
