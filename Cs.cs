namespace OraclePoolLab;

/// <summary>
/// Builds connection strings. The base string comes from the ORACLE_CONNSTR environment variable
/// and must NOT contain pool keywords: every scenario appends its own, because each distinct
/// connection string gets its own pool.
/// </summary>
internal static class Cs
{
    /// <summary>Value written to V$SESSION.MODULE so the lab's sessions can be found on the server.</summary>
    public const string AppModule = "OraclePoolLab";

    private const string DefaultConnectionString =
        "Data Source=(DESCRIPTION = (ADDRESS_LIST =(ADDRESS = (PROTOCOL = TCP)(HOST = localhost)(PORT = 1521))) (CONNECT_DATA = (SERVICE_NAME = oracle.test.org)));User Id=password;Password=password;";

    private static string Base()
    {
        var fromEnv = Environment.GetEnvironmentVariable("ORACLE_CONNSTR");
        var cs = string.IsNullOrWhiteSpace(fromEnv) ? DefaultConnectionString : fromEnv;
        return cs.Trim().TrimEnd(';');
    }

    /// <summary>Pooled connection string with the given pool keywords appended.</summary>
    public static string Pooled(string poolKeywords) => $"{Base()};{poolKeywords}";

    /// <summary>Non-pooled string, used by the monitoring connection so it never takes a slot in the pool under test.</summary>
    public static string Unpooled() => $"{Base()};Pooling=false";
}
