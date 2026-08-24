# Nix's PCDiag

Windows PC Diagnostic Tool — a terminal-based diagnostic utility that inspects your system's health across network, hardware, storage, memory, and gaming configuration.

## Requirements

- Windows 10 or later (x64)
- .NET 8.0 Runtime ([download](https://dotnet.microsoft.com/download/dotnet/8.0))
- No installation required — single executable

## Quick Start

Download `pcdiag.exe` and run it:

```
pcdiag
```

This launches the interactive TUI. Press **ENTER** to start a scan, **ESC** to exit.

## Scan Modes

### Interactive TUI

Run `pcdiag` with no arguments to open the interactive terminal UI. The scan runs automatically and presents:

- Results table with status, severity, and fix availability
- Risk score (0–100)
- Correlation insights (cross-check patterns)
- Menu to view details, apply fixes, or re-run

### CLI — System Information

```
pcdiag info
```

Prints read-only system inventory: OS, CPU, RAM, GPU, storage, network adapters, BIOS, and Windows version.

### CLI — Individual Checks

Run any of the 17 diagnostic checks directly:

```
pcdiag check dns
pcdiag check mtu
pcdiag check gateway
pcdiag check packet-loss
pcdiag check tcp
pcdiag check connections
pcdiag check events
pcdiag check whea
pcdiag check drivers
pcdiag check drivers-latency
pcdiag check memory
pcdiag check pagefile
pcdiag check storage
```

Some checks accept custom targets:

```
pcdiag check mtu 8.8.8.8
pcdiag check packet-loss 1.1.1.1 1.0.0.1
```

## Diagnostics

PCDiag runs 17 checks across 5 categories:

| Category | Checks |
|----------|--------|
| **Network** | DNS resolution, MTU/path analysis, gateway reachability, packet loss, TCP connection states, TCP configuration |
| **Hardware** | WHEA hardware errors, driver/display stability, interrupt/DPC activity |
| **Performance** | Memory pressure, pagefile configuration, storage/disk health |
| **Windows** | Event log pattern analysis |
| **Gaming** | Power plan, graphics settings, background processes, thermal throttling |

Each check reports:
- **Status**: PASSED, FINDING, ERROR, UNAVAILABLE
- **Severity**: HEALTHY, INFO, SUSPICIOUS, WARNING, CRITICAL
- **Confidence**: 0.0–1.0 reflecting measurement certainty
- **Evidence**: raw data collected during the check
- **Recommendations**: actionable steps with admin requirements noted

## Fixes

When a check detects a fixable problem, PCDiag offers an automatic fix. Fixes are **never applied without explicit confirmation**.

Available fixes:

| Fix | What it does | Admin required |
|-----|-------------|----------------|
| DNS cache flush | Clears resolver cache | No |
| DHCP release/renew | Refreshes IP lease | Yes |
| Network adapter restart | Reinitializes adapter | Yes |
| Winsock reset | Rebuilds Winsock catalog | Yes |
| TCP/IP stack reset | Resets TCP/IP to defaults | Yes |
| MTU reset | Restores interface MTU to 1500 | Yes |
| TCP autotuning restore | Restores receive window to normal | Yes |

## Reports

When viewing a specific check's details, PCDiag saves a plain-text report to:

```
~/Documents/pcdiag-reports/
```

Reports include full evidence, recommendations, limitations, and related correlation findings.

## Cancellation

- **TUI**: Press **Ctrl+C** during a scan to cancel gracefully
- **CLI**: Press **Ctrl+C** to terminate

## How It Works

PCDiag is **read-only by default**. It never modifies system settings during scans. The only system changes occur through explicitly confirmed fixes.

Diagnostic data is collected from:
- Windows Management Instrumentation (WMI)
- Windows Event Log
- Performance counters
- Registry (read-only)
- ICMP probes (network measurements)

## Known Limitations

- **Windows only** — does not run on Linux or macOS
- **Requires .NET 8.0 Runtime** — not self-contained
- **Point-in-time snapshots** — single measurements cannot detect intermittent issues
- **No GPU temperature** — cannot reliably read GPU temp via standard WMI
- **Event log patterns** — cannot determine root cause from event logs alone
- **Network measurements** — ICMP probes may be blocked by some networks

## License

See repository for license details.
