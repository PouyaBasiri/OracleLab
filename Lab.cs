using Oracle.ManagedDataAccess.Client;

namespace OraclePoolLab;

internal sealed record Outcome(int Id, bool Ok, string Message);

internal sealed record Scenario(string Description, Func<Task> Run);

internal static class Lab
{
    /// <summary>
    /// Opens a pooled connection and tags the session with ModuleName so it shows up in V$SESSION.
    /// ModuleName is sent to the server with the next round trip, so by default one trivial
    /// statement is executed. Pass roundTrip: false when the first command itself is what you are testing.
    /// </summary>
    public static async Task<OracleConnection> OpenTaggedAsync(string connStr, bool roundTrip = true)
    {
        var conn = new OracleConnection(connStr);
        try
        {
            await conn.OpenAsync();
            conn.ModuleName = Cs.AppModule;
            if (roundTrip)
            {
                await ScalarAsync(conn, "SELECT 1 FROM dual");
            }
            return conn;
        }
        catch
        {
            await conn.DisposeAsync();
            throw;
        }
    }

    public static async Task<string> ScalarAsync(OracleConnection conn, string sql)
    {
        await using var cmd = conn.CreateCommand();
        cmd.CommandText = sql;
        var value = await cmd.ExecuteScalarAsync();
        return Convert.ToString(value) ?? "";
    }

    public static async Task ExecAsync(OracleConnection conn, string sql)
    {
        await using var cmd = conn.CreateCommand();
        cmd.CommandText = sql;
        await cmd.ExecuteNonQueryAsync();
    }

    /// <summary>One-line description of an exception, including the Oracle error number.</summary>
    public static string Describe(Exception ex)
    {
        var firstLine = ex.Message.Split('\n')[0].Trim();
        return ex is OracleException oe
            ? $"OracleException (Number={oe.Number}): {firstLine}"
            : $"{ex.GetType().Name}: {firstLine}";
    }

    public static string Seconds(TimeSpan t) => $"{t.TotalSeconds:F1}s";

    /// <summary>Connectivity check: proves the connection string works and prints versions for the results log.</summary>
    public static async Task CheckAsync()
    {
        Console.WriteLine($"  ODP.NET assembly : {typeof(OracleConnection).Assembly.GetName().Version}");
        await using var conn = new OracleConnection(Cs.Unpooled());
        await conn.OpenAsync();
        Console.WriteLine($"  Server version   : {conn.ServerVersion}");
        Console.WriteLine($"  Current user     : {await ScalarAsync(conn, "SELECT SYS_CONTEXT('USERENV','CURRENT_USER') FROM dual")}");
        Console.WriteLine($"  Service name     : {await ScalarAsync(conn, "SELECT SYS_CONTEXT('USERENV','SERVICE_NAME') FROM dual")}");
        Console.WriteLine("  Connection OK.");
    }
}
