using Oracle.ManagedDataAccess.Client;

namespace OraclePoolLab;

/// <summary>
/// Scenario "deadconn" (interactive): a connection sits idle in the pool, its session is killed on the server,
/// and the next caller receives it. Round A uses the default settings, round B uses Validate Connection=true.
/// Killing a session needs ALTER SYSTEM (DBA) rights, so YOU do that step from SQL Developer / SQL*Plus.
/// </summary>
internal static class DeadConnectionScenario
{
    public static async Task RunAsync()
    {
        Console.WriteLine("Round A: Validate Connection=false (default)");
        await RoundAsync(Cs.Pooled("Max Pool Size=5;Min Pool Size=0;Validate Connection=false"));

        Console.WriteLine("\nRound B: Validate Connection=true");
        await RoundAsync(Cs.Pooled("Max Pool Size=5;Min Pool Size=0;Validate Connection=true"));

        OracleConnection.ClearAllPools();
    }

    private static async Task RoundAsync(string cs)
    {
        string sid;
        await using (var conn = await Lab.OpenTaggedAsync(cs, roundTrip: false))
        {
            sid = await Lab.ScalarAsync(conn, "SELECT SYS_CONTEXT('USERENV','SID') FROM dual");
        }   // disposed -> goes back to the pool, the session stays open on the server

        Console.WriteLine($"  The pooled connection is session SID {sid}. From an admin session, kill it:");
        Console.WriteLine($"    SELECT sid, serial#, status FROM v$session WHERE sid = {sid};");
        Console.WriteLine($"    ALTER SYSTEM KILL SESSION '{sid},<serial#>' IMMEDIATE;");
        Console.Write("  Press Enter after the session is killed ... ");
        Console.ReadLine();

        for (var attempt = 1; attempt <= 3; attempt++)
        {
            try
            {
                await using var conn = await Lab.OpenTaggedAsync(cs, roundTrip: false);
                var current = await Lab.ScalarAsync(conn, "SELECT SYS_CONTEXT('USERENV','SID') FROM dual");
                Console.WriteLine($"  attempt {attempt}: OK on SID {current}");
            }
            catch (Exception ex)
            {
                Console.WriteLine($"  attempt {attempt}: FAILED -> {Lab.Describe(ex)}");
            }
        }
    }
}
