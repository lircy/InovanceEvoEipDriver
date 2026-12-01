# InovanceEvoEipDriver

A .NET Framework communication driver for Inovance EVO series PLCs (iFA Evolution) over EtherNet/IP (CIP), shipped with a console demo and a WinForms demo.

- Target framework: .NET Framework 4.0 (buildable with VS2017+)
- Namespace: `INOVANCE_EVO_EIP`
- Default port: TCP 44818

## Solution Layout

```
InovanceEvoEipDriver.sln                  Solution file
├─ Lib\                                   Prebuilt assemblies
│  ├─ InovanceEvoEipDriver.dll            Driver library (namespace: INOVANCE_EVO_EIP)
│  └─ Net4x.Extensions.Logging.Abstractions.dll   ILogger abstraction dependency
├─ TestInovanceEvoEipDriver.Console\      Console demo
└─ TestInovanceEvoEipDriver.GUI\          WinForms demo
```

## Key Features

- **Offline symbol tree**: built from the iFA Evolution `Symbolconfiguration` XML export. EVO provides no online symbol-upload service, so the export file is the symbol-tree source. A dialect fingerprint gate rejects foreign exports (e.g. CODESYS files with the 3S namespace) at the first element instead of half-parsing them.
- **Complete type resolution**: mutually dependent struct/array types are resolved in multiple passes to a fixed point; parameterized `STRING[n]` / `WSTRING(n)` length suffixes are handled; non-zero array lower bounds (e.g. `ARRAY[10..25, ...]`) are preserved through element-index synthesis, so synthesized paths address the same elements the PLC does.
- **Lazy tree expansion**: `Browse` expands one level at a time; struct and array element subtrees are built on demand, keeping initial load fast even for large projects.
- **Batched read/write**: automatic payload grouping per request; variables are addressed by full symbolic path (the device resolves array indices).
- **Per-instance error ledger**: read/write failures return `false` with `LastErrorCode` / `LastErrorText` instead of throwing; state is per connection instance.
- **Robustness**: request-response fully serialized under a lock (one driver instance is safe to share across threads), remote-close detection, built-in auto-reconnect skeleton (disabled by default, set `Reconnect.Enabled = true`).
- **Logging via ILogger injection**: assign the public `Logger` property — it takes effect immediately; when unset, logging is silently discarded (NullLogger).
- **IDisposable**: `Dispose()` is an alias of `Disconnect()` — releases the link, keeps the symbol tree, and the instance can be reconnected.

## Quick Start

### Using the Driver

```csharp
using INOVANCE_EVO_EIP;

var driver = new InovanceEvoEipDriver();
driver.Logger = new MyLogger();            // optional: inject Microsoft.Extensions.Logging.ILogger

// Offline symbol tree (required: EVO has no online symbol service)
bool ok = driver.LoadSymbolsFromFile(@"plc.PLC1.Application.xml");

ok = driver.Connect("192.168.0.1", 44818); // true = success

// Browse the tree: null = top level; pass a node's SymbolPath to expand it
List<SymbolNode> groups = driver.Browse(null);
List<SymbolNode> leaves = driver.LoadAllSymbolicInfo();   // all leaf symbols

// Batch read
var names = new List<string> { "Application.GVL_Example.Start", "Application.GVL_Example.Speed" };
List<PValue> values;
ok = driver.Read(names, out values);       // values[i].ToString() shows the value

// Write
ok = driver.Write("Application.GVL_Example.Start", PValue.Create(VarType.BOOL, true));
ok = driver.Write("Application.GVL_Example.Speed", PValue.Create(VarType.REAL, 12.5));

driver.Disconnect();                       // idempotent; Dispose() is equivalent
```

## API Reference

### InovanceEvoEipDriver — Methods

| Member | Description |
|---|---|
| `bool Connect(string host, int port = 44818)` | Establish TCP + CIP connection; `true` on success |
| `void Disconnect()` | Disconnect and release the link (idempotent; `Dispose()` is equivalent) |
| `bool LoadSymbolsFromFile(string path)` | Load the symbol tree from the iFA Evolution `Symbolconfiguration` XML export |
| `bool LoadSymbolsFromPLC()` | Not supported by EVO firmware — always returns `false`; use the offline export |
| `List<SymbolNode> Browse(string symbolPath)` | Expand one level of the tree (`null` = top level; lazy loading) |
| `List<SymbolNode> LoadAllSymbolicInfo()` | Fully expand and return all symbols |
| `bool Read(List<string> names, out List<PValue> values)` | Batch read |
| `bool Write(string name, PValue value)` | Single write (`PValue.Create(VarType.X, val)`) |
| `bool Write(List<string> names, List<PValue> values)` | Batch write |
| `bool WriteByText(string name, string text)` | Write by text, auto-parsed to the symbol type |

### InovanceEvoEipDriver — Properties

| Member | Description |
|---|---|
| `bool IsConnected` | Connection state |
| `DeviceInfo DeviceInformation` | Device info (available after Connect) |
| `int LastErrorCode` / `string LastErrorText` | Per-instance result of the last operation |
| `ILogger Logger` | Optional logging injection (NullLogger when unset) |
| `LogLevel MinimumLogLevel` | Minimum log level forwarded to `Logger` |
| `ReconnectOptions Reconnect` | Auto-reconnect config: `Enabled` / `MaxRetries` / `InitialDelayMs` / `MaxDelayMs` / `Multiplier` (disabled by default) |
| `int ReconnectAttempts` | Reconnect attempt counter |
| Events `ConnectionLost` / `Reconnecting` / `Reconnected` | Reconnect notifications (background thread; UI must marshal) |

### SymbolNode (tree node / symbol)

| Member | Description |
|---|---|
| `string Name` / `string SymbolPath` | Node name / full symbol path |
| `VarType Datatype` | Data type |
| `bool IsContainer` | `true` for groups / structs / arrays that can be expanded further |
| `AccessRight Access` | Access right (read / write / none) |

### Building

Open `InovanceEvoEipDriver.sln` in Visual Studio 2017+ and build; or from the command line:

```
MSBuild InovanceEvoEipDriver.sln /p:Configuration=Debug
```

Both demo projects reference the prebuilt assemblies in `Lib\`.

### Test Demos

**Console** (`TestInovanceEvoEipDriver.Console.exe`):

```
TestInovanceEvoEipDriver.Console.exe <host> <symbolXml> [port=44818]
```

Loads the offline symbol XML, connects to the PLC, prints the top-level symbol groups, sample-reads up to 8 readable leaf variables, then disconnects. Read-only demo — write examples are shown as comments at the end of `Program.cs`. The symbol XML argument is required.

**GUI** (`TestInovanceEvoEipDriver.GUI.exe`): enter host/port in the connection area -> "加载工程" loads the symbol XML -> "连接" connects -> pick variables in the tree (lazy expansion) -> single-point read / write / write-by-text; "抽样冒烟" runs a sampled batch-read comparison on a background thread. Driver-internal logs are written to the log area through the injected ILogger.

## Notes

- The online-tree button ("在线取树") is not supported by EVO firmware — `LoadSymbolsFromPLC()` returns `false`; always load the offline export.
- Write-only variables on the device (e.g. certain GVL entries) return a non-zero CIP status when read: the driver reports `false` plus the device error code. This is expected device behavior, not a driver defect.
- The driver exposes a native API and is not bound to any unified driver contract layer.
- Struct access needs member definitions in the XML export: if the exported type carries no members, `Read` / `Write` return `false` with an explicit reason naming the symbol — no empty struct is fabricated and no silent success is reported.