using System.Reflection;
using PCDiag.CLI;
using PCDiag.Interactive;

if (args.Length > 0)
{
    var arg = args[0].ToLowerInvariant();

    if (arg is "--help" or "-h" or "help")
    {
        PrintHelp();
        return 0;
    }

    if (arg is "--version" or "-v")
    {
        PrintVersion();
        return 0;
    }

    if (arg is "info")
    {
        return await InventoryCommand.RunAsync();
    }

    if (arg is "check" && args.Length >= 2)
    {
        var commandArgs = args.Skip(2).ToArray();
        return args[1].ToLowerInvariant() switch
        {
            "dns" => await DnsCommand.RunAsync(),
            "mtu" => await MtuCommand.RunAsync(commandArgs),
            "gateway" => await GatewayCommand.RunAsync(commandArgs),
            "packet-loss" => await PacketLossCommand.RunAsync(commandArgs),
            "tcp" => await TcpCommand.RunAsync(),
            "connections" => await ConnectionsCommand.RunAsync(),
            "events" => await EventsCommand.RunAsync(),
            "whea" => await WheaCommand.RunAsync(),
            "drivers" => await DriversCommand.RunAsync(),
            "drivers-latency" => await DriversLatencyCommand.RunAsync(),
            "memory" => await MemoryCommand.RunAsync(),
            "pagefile" => await PagefileCommand.RunAsync(),
            "storage" => await StorageCommand.RunAsync(),
            _ => PrintUnknownCheck(args[1])
        };
    }
}

return await InteractiveApp.RunAsync();

static void PrintHelp()
{
    var version = Assembly.GetExecutingAssembly().GetName().Version?.ToString(2) ?? "1.0";
    Console.WriteLine($"Nix's PCDiag v{version}");
    Console.WriteLine("Windows PC Diagnostic Tool");
    Console.WriteLine();
    Console.WriteLine("USAGE:");
    Console.WriteLine("  pcdiag              Launch interactive TUI");
    Console.WriteLine("  pcdiag info         Print system information");
    Console.WriteLine("  pcdiag check <run>  Run a specific diagnostic check");
    Console.WriteLine();
    Console.WriteLine("CHECKS:");
    Console.WriteLine("  dns             DNS resolution health");
    Console.WriteLine("  mtu             Interface & path MTU");
    Console.WriteLine("  gateway         Default gateway reachability");
    Console.WriteLine("  packet-loss     Packet loss & latency");
    Console.WriteLine("  tcp             TCP configuration & statistics");
    Console.WriteLine("  connections     TCP connection states");
    Console.WriteLine("  events          Windows event log analysis");
    Console.WriteLine("  whea            WHEA hardware errors");
    Console.WriteLine("  drivers         Driver & display stability");
    Console.WriteLine("  drivers-latency Interrupt & DPC activity");
    Console.WriteLine("  memory          Memory usage & pressure");
    Console.WriteLine("  pagefile        Pagefile configuration");
    Console.WriteLine("  storage         Storage & disk health");
    Console.WriteLine();
    Console.WriteLine("OPTIONS:");
    Console.WriteLine("  --help, -h      Show this help message");
    Console.WriteLine("  --version, -v   Show version information");
    Console.WriteLine();
    Console.WriteLine("EXAMPLES:");
    Console.WriteLine("  pcdiag                          Start interactive scan");
    Console.WriteLine("  pcdiag info                     Show system information");
    Console.WriteLine("  pcdiag check dns                Run DNS diagnostics");
    Console.WriteLine("  pcdiag check mtu 8.8.8.8       Run MTU check with custom target");
    Console.WriteLine("  pcdiag check packet-loss 1.1.1.1  Test packet loss to specific target");
}

static void PrintVersion()
{
    var version = Assembly.GetExecutingAssembly().GetName().Version?.ToString(2) ?? "1.0";
    Console.WriteLine($"pcdiag {version}");
}

static int PrintUnknownCheck(string name)
{
    Console.Error.WriteLine($"Unknown check: {name}");
    Console.Error.WriteLine("Run 'pcdiag --help' to see available checks.");
    return 1;
}
