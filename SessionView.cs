using Oracle.ManagedDataAccess.Client;

namespace OraclePoolLab;

/// <summary>The "database side" of the story: what V$SESSION says about this lab's sessions.</summary>
internal static class SessionView
{
    public static async Task PrintAsync(string label)
    {
        Console.WriteLine($"  [server view: {label}]");
        try
        {
            // Separate non-pooled connection, so looking never changes the pool being tested.
            await using var conn = new OracleConnection(Cs.Unpooled());
            await conn.OpenAsync();
            await using var cmd = conn.CreateCommand();
            cmd.CommandText =
                "SELECT status, COUNT(*) AS sessions, NVL(MAX(last_call_et), 0) AS max_last_call_sec " +
                "FROM v$session " +
                $"WHERE module = '{Cs.AppModule}' " +
                "GROUP BY status ORDER BY status";
            await using var reader = await cmd.ExecuteReaderAsync();

            var any = false;
            while (await reader.ReadAsync())
            {
                any = true;
                var status = reader.GetString(0);
                var sessions = Convert.ToInt32(reader.GetValue(1));
                var seconds = Convert.ToInt64(reader.GetValue(2));
                Console.WriteLine($"    {status,-9} sessions={sessions}  max last_call_et={seconds}s");
            }

            if (!any)
            {
                Console.WriteLine("    (no sessions with this module)");
            }
        }
        catch (OracleException ex) when (ex.Number == 942)
        {
            Console.WriteLine("    cannot read V$SESSION (ORA-00942). Ask a DBA to run, as SYS:");
            Console.WriteLine("      GRANT SELECT ON v_$session TO <your_user>;");
        }
        catch (Exception ex)
        {
            Console.WriteLine($"    server view failed: {Lab.Describe(ex)}");
        }
    }
}
