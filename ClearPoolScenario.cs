using Oracle.ManagedDataAccess.Client;

namespace OraclePoolLab;

/// <summary>
/// Scenario "clearpool": what ClearPool does to idle connections and to connections that are in use.
/// Part 2 checks the claim "in-use connections are discarded instead of returned" for ODP.NET.
/// </summary>
internal static class ClearPoolScenario
{
    public static async Task RunAsync()
    {
        var cs = Cs.Pooled("Max Pool Size=10;Min Pool Size=0");

        Console.WriteLine("Part 1: ClearPool closes IDLE pooled connections");
        var conns = new List<OracleConnection>();
        for (var i = 0; i < 3; i++)
        {
            conns.Add(await Lab.OpenTaggedAsync(cs));
        }
        foreach (var c in conns)
        {
            await c.DisposeAsync();
        }
        await SessionView.PrintAsync("3 connections disposed -> parked in the pool (expect 3 INACTIVE)");

        ClearThisPool(cs);
        await Task.Delay(2000);
        await SessionView.PrintAsync("after ClearPool (expect no sessions)");

        Console.WriteLine("\nPart 2: ClearPool while a connection is IN USE");
        var busy = await Lab.OpenTaggedAsync(cs);
        ClearThisPool(cs);
        await SessionView.PrintAsync("ClearPool called, connection still checked out (expect 1 INACTIVE)");
        await busy.DisposeAsync();
        await Task.Delay(2000);
        await SessionView.PrintAsync("after Dispose of that connection (no sessions = it was discarded; 1 session = it went back to the pool)");

        OracleConnection.ClearAllPools();
    }

    private static void ClearThisPool(string cs)
    {
        // ClearPool takes a connection object and uses its connection string to find the pool.
        using var probe = new OracleConnection(cs);
        OracleConnection.ClearPool(probe);
    }
}
