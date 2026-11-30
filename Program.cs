using OraclePoolLab;

// Many scenarios block threads on purpose; do not let thread-pool ramp-up distort the timings.
ThreadPool.SetMinThreads(64, 64);

var scenarios = new SortedDictionary<string, Scenario>
{
    ["check"] = new("Verify the connection string and print versions", Lab.CheckAsync),
    ["monitor"] = new("Show this lab's sessions on the server (V$SESSION)", () => SessionView.PrintAsync("now")),
    ["leak"] = new("Connection leak: buggy loop versus await using", LeakScenario.RunAsync),
    ["exhaust"] = new("Pool exhaustion by slow queries, without any leak", ExhaustScenario.RunAsync),
    ["clearpool"] = new("ClearPool on idle and on in-use connections", ClearPoolScenario.RunAsync),
    ["scope"] = new("Does TransactionScope keep the connection checked out?", ScopeScenario.RunAsync),
    ["warmup"] = new("Min Pool Size and warm-up: cold versus warm pool", WarmupScenario.RunAsync),
    ["deadconn"] = new("Dead pooled connection (interactive, needs a session kill)", DeadConnectionScenario.RunAsync),
};

var name = args.Length > 0 ? args[0].ToLowerInvariant() : "help";

try
{
    if (name == "all")
    {
        foreach (var step in new[] { "check", "leak", "exhaust", "clearpool", "scope", "warmup" })
        {
            Console.WriteLine($"\n=== {step}: {scenarios[step].Description} ===");
            await scenarios[step].Run();
        }
        return 0;
    }

    if (scenarios.TryGetValue(name, out var scenario))
    {
        Console.WriteLine($"=== {name}: {scenario.Description} ===");
        await scenario.Run();
        return 0;
    }
}
catch (Exception ex)
{
    Console.Error.WriteLine($"\nScenario '{name}' stopped: {Lab.Describe(ex)}");
    return 1;
}

Console.WriteLine("Usage: dotnet run -- <scenario>\n");
foreach (var (key, value) in scenarios)
{
    Console.WriteLine($"  {key,-10} {value.Description}");
}
Console.WriteLine($"  {"all",-10} check, leak, exhaust, clearpool, scope, warmup (everything except the interactive deadconn)");
return name == "help" ? 0 : 1;
