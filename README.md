<a id="netpeek"></a>

<p align="center">
  <a href="https://github.com/seiya058904/netpeek/releases/latest">
    <img src="docs/readme-cover.svg" width="1200" alt="NetPeek — Your connections, at a glance. The mint owl at daybreak." />
  </a>
</p>

<p align="center">
  <strong>See which Windows apps own your network connections.</strong><br />
  Follow an IP across processes, inspect both endpoints and copy a timestamped record.
</p>

<p align="center">
  <a href="https://github.com/seiya058904/netpeek/releases/tag/v0.4.0"><img alt="Release v0.4.0" src="https://img.shields.io/badge/release-v0.4.0-08785D?style=flat-square" /></a>
  <img alt="Windows x64" src="https://img.shields.io/badge/Windows-x64-204A40?style=flat-square" />
  <img alt="Native WPF" src="https://img.shields.io/badge/native-WPF-2A6456?style=flat-square" />
  <a href="LICENSE"><img alt="AGPL 3.0 or later" src="https://img.shields.io/badge/license-AGPL--3.0--or--later-486A60?style=flat-square" /></a>
</p>

<p align="center">
  <a href="https://github.com/seiya058904/netpeek/releases/latest"><strong>Download&nbsp;for&nbsp;Windows&nbsp;→</strong></a><br />
  <a href="#preview">Preview</a>
  &nbsp;·&nbsp; <a href="#get-started">Quick&nbsp;start</a>
  &nbsp;·&nbsp; <a href="#what-the-data-means">Reading&nbsp;the&nbsp;data</a>
  &nbsp;·&nbsp; <a href="#development">Development</a>
</p>

<p align="center"><sub>Standard user privileges · No capture driver · No telemetry · Simplified Chinese interface</sub></p>

<a id="preview"></a>

## A closer look

[![NetPeek filtering ten test applications with real loopback connections](docs/screenshots/0.4.0/overview.png)](docs/screenshots/0.4.0/overview.png)

**Start with the machine.** Choose one of the four counts to isolate established TCP connections, listeners, local UDP bindings or other TCP states. Select it again to clear the state and time filters. Search text stays in place.

**Narrow it down.** The mint sidebar switches between all observations, the current snapshot and recent history. Each app shows a PID or process count and a summary of the matching endpoints. Expand it to see individual processes and addresses.

**Follow an endpoint** with the arrow beside Copy or a right-click. Find the same IP or port across applications. Use `Alt+Left` to return to the previous query. Double-click a row to read both ends of the connection and its observation time.

[![Expanded Windows PowerShell loopback endpoints](docs/screenshots/0.4.0/detail.png)](docs/screenshots/0.4.0/detail.png)

<details>
<summary><strong>Watch the 12-second walkthrough</strong> · overview, UDP filter, detail, pause and query correction</summary>

![Five real WPF states in a timed loop](docs/netpeek-preview.gif)

</details>

[Compact window](docs/screenshots/0.4.0/compact.png) · [Query correction](docs/screenshots/0.4.0/empty.png) · [Before the redesign](docs/screenshots/0.4.0/baseline.png)

These are captures of the running WPF client area from the release EXE loaded in a test host. The Lab applications and Windows PowerShell process owned real loopback sockets. Only controlled rows are shown. The top counts and 60-second graph include the whole machine. The animation steps through still captures with edited timing. [Capture conditions and limits](docs/VALIDATION_0.4.0.md)

<a id="get-started"></a>
<a name="三步开始"></a>

## 📦 Get started

1. **Download** the Windows x64 portable ZIP from [GitHub Releases](https://github.com/seiya058904/netpeek/releases/latest).
2. **Extract the whole folder** and open **NetPeek.exe**. No installer or administrator privileges are needed.
3. **Explore an app**, expand its processes and endpoints, then search by name, PID, IP, port or protocol and copy the address you need.

### Choose your download · v0.4.0

| Asset | What is inside |
| --- | --- |
| **[Windows x64 portable ZIP](https://github.com/seiya058904/netpeek/releases/download/v0.4.0/NetPeek_0.4.0_windows_x64.zip)** | The app, corresponding source code and licenses |
| [Source ZIP](https://github.com/seiya058904/netpeek/releases/download/v0.4.0/NetPeek_0.4.0_source.zip) | Corresponding source, build scripts, tests and documentation |
| [SHA256SUMS.txt](https://github.com/seiya058904/netpeek/releases/download/v0.4.0/SHA256SUMS.txt) | Checksums for the release downloads |

| Before you open it | Requirement or status |
| --- | --- |
| **System** | Windows 10/11 x64. This release was tested on Windows 11. |
| **Runtime** | .NET Framework 4.8 or a later Framework version must already be installed. It is not bundled or downloaded automatically. |
| **Interface** | Simplified Chinese |
| **Package** | Portable, unsigned executable |

<details>
<summary><strong>Everyday controls and keyboard shortcuts</strong></summary>

- **Search and filter:** Find a name, path, PID, IP, port or protocol. Use `pid:1234`, `port:443`, `ip:127.0.0.1` or `path:C:\Tools\Example.exe` for an exact match. IP addresses use their numeric scope when applicable, such as `ip:fe80::1%12`. IP and port searches include both available sides. An empty result offers a one-click reset to all apps.
- **Copy:** Connections copy the remote address. Listeners and UDP rows copy the local endpoint. IPv6 uses `[address%scope]:port`, and Copy path preserves the full executable path.
- **Pause:** Freeze the display while sampling continues in the background. Resume to show the latest complete snapshot.
- **Tray:** The tray action hides the window. Double-click the tray icon or launch NetPeek again to restore it. Each Windows user session has one UI instance.
- **Exit:** Closing the window, Alt+F4 and Exit NetPeek all quit the application completely.

| Shortcut | Action |
| --- | --- |
| `Ctrl+F` / `Ctrl+P` | Search / pause or resume the display |
| `F5` / `Esc` | Request a sample / clear filters or close the focused detail window |
| `Tab` / `Shift+Tab` | Move through controls |
| `Space` / `Enter` | Expand or collapse the focused entry |
| `Ctrl+C` | Copy the selected endpoint. Text fields keep normal copy behavior |
| `Shift+F10` | Open the selected endpoint menu |
| `Enter` in search | Locate the first matching endpoint |
| `Enter` in a data cell | Open the full observation |
| `Alt+Left` | Return from an IP, port or application lookup |

</details>

<a id="what-the-data-means"></a>
<a name="这些数据意味着什么"></a>

## 🧭 What the data can tell you

**An established TCP connection does not prove data is moving.** A listener is waiting for connections. The Windows UDP tables expose local bindings only, so remote endpoints are explicitly unknown. NetPeek is a connection viewer. It does not measure bandwidth, filter traffic or identify websites.

| What you can observe | What to keep in mind |
| --- | --- |
| Endpoints, PIDs and states in the Windows connection tables | The four tables and process information are not one atomic snapshot. Short-lived connections can be missed. |
| Process start times verified before and after reading the tables | Rows with unverified process identity preserve UI interaction only, not trusted history. |
| Current endpoints and observations from the previous 60 seconds | History is capped at 12,000 entries. Last observed is not the exact time a connection closed. |
| The scope of the visible address | Proxies, VPNs and Fake-IP may expose only a proxy, tunnel or mapped endpoint. NetPeek cannot reconstruct the real website behind it. |

After each sampling round completes, NetPeek waits **1.5 seconds** before the next round. The 60-second line shows total endpoint counts with an automatic vertical scale. It leaves gaps for failed samples and intervals over six seconds. Narrow or short windows prioritize the list. Current endpoints are marked as belonging to the current snapshot; the footer shows the exact sampling time. History rows show when they were last observed. A view that has not updated for more than **6 seconds** is marked stale.

<a name="本地运行普通权限"></a>

## 🔒 Local by design

One native WPF process reads the Windows connection tables directly. Ordinary use needs no Npcap, browser wrapper, background HTTP server or account. There is no telemetry or automatic updating. NetPeek does not initiate network requests or load application icons from network locations.

Normal use writes no connection logs. An unhandled exception overwrites `%LOCALAPPDATA%\NetPeek\last-error.txt`. Explicit diagnostic reports can contain local paths and endpoints, so review them before sharing.

<a id="development"></a>
<a name="开发与验证"></a>

## 🛠️ Build and verify

**C# / WPF · .NET Framework 4.8 · Windows IP Helper API**

[Version 0.4.0 validation](docs/VALIDATION_0.4.0.md) includes live capture and allocation measurements, independent process launches, WPF interactions, and coverage limits. [Design notes](DESIGN.md) explain the counts, history graph and responsive layout.

Build from the repository root using the system-installed .NET Framework `csc.exe`. No additional SDK, NuGet, npm or Python is required. Run these commands from Windows PowerShell 5.1 or PowerShell 7.

```powershell
.\build.ps1
.\tests\run-core-tests.ps1
.\tests\run-viewmodel-tests.ps1 -Executable .\dist\NetPeek\NetPeek.exe
```

<details>
<summary><strong>Full checks, diagnostics and packaging commands</strong></summary>

```powershell
.\tests\run-core-tests.ps1 -Executable .\dist\NetPeek\NetPeek.exe
.\tests\run-icon-cache-tests.ps1 -Executable .\dist\NetPeek\NetPeek.exe
.\tests\Test-ShellIcon.ps1 -Executable .\dist\NetPeek\NetPeek.exe
.\tests\run-layout-tests.ps1 -Executable .\dist\NetPeek\NetPeek.exe
.\tests\run-controller-state-tests.ps1 -Executable .\dist\NetPeek\NetPeek.exe
.\tests\IntegrationTests.ps1
.\tests\run-filter-performance.ps1 -OutputPath .\artifacts\filter-performance.json
.\build.ps1 -Package -SkipBuild
```

`-SkipBuild` reuses the tested EXE. `-Executable` loads the application code from the specified EXE. Build output goes to the Git-ignored `dist/` directory. Official distribution packages live in GitHub Releases.

Explicit socket checks may trigger a Windows Firewall prompt. Normal NetPeek use does not require an inbound firewall exception.

```powershell
.\tests\IntegrationTests.ps1 -LiveSockets -StressConnections 256 -ExternalHost github.com
.\scripts\Measure-NetPeek.ps1
```

The explicit clipboard workflow opens owned loopback sockets, runs the actual application entry point, invokes its rendered controls and compares the Windows clipboard with expected values. It preserves clipboard formats in memory and restores them before the window closes. A newer external clipboard is left untouched. Avoid copying unrelated content while running this check.

```powershell
.\tests\run-wpf-harness.ps1 -Executable .\dist\NetPeek\NetPeek.exe -Mode clipboard -OutputDirectory .\artifacts\clipboard-check
```

The same harness supports `gui`, `dpi`, `benchmark`, `preview` and `search` modes. Pass the PID from the explicit loopback fixture in `tests/Start-EndpointLoad.ps1` for GUI, DPI, search and benchmark tests. The harness uses the product DPI manifest and its timings include test-host overhead. The [validation record](docs/VALIDATION_0.4.0.md) covers the independent process measurements. To reproduce the preview, run the following command with a fresh output directory. It starts ten named Lab applications and Windows PowerShell with loopback sockets and stops them after capture. Review the output locally before sharing.

```powershell
.\tests\Invoke-Preview.ps1 -Executable .\dist\NetPeek\NetPeek.exe -OutputDirectory .\artifacts\preview -FullMinute
```

For larger benchmarks, pass the fixture's `ExpectedEndpoints` as `-FixtureEndpointCount`. Use `tests/Compare-Pipeline.ps1` with two built EXEs to compare live capture, the history publication path and view-model replay. It runs against open local connection tables and writes aggregate timing, allocation and GC counts.

Diagnostic commands write reports only when an output path is explicitly supplied.

```powershell
.\dist\NetPeek\NetPeek.exe --snapshot C:\Temp\netpeek_snapshot.json
.\dist\NetPeek\NetPeek.exe --smoke-test C:\Temp\netpeek_smoke.json
```

A complete snapshot may contain zero endpoints. Smoke acceptance checks the current run's identity, time, valid snapshot and final state. An incomplete run can leave a report file behind. Explicit fault-injection checks cover a UI exception after report creation, persistent sampling failure and a complete zero-endpoint snapshot.

If local execution policy blocks a script, `powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\build.ps1` applies to that PowerShell process only.

</details>

### Release records

| Record | What you will find |
| --- | --- |
| [Changelog](docs/CHANGELOG.md) | Changes between versions |
| [v0.4.0 validation and performance](docs/VALIDATION_0.4.0.md) | Mint owl, endpoint lookups, Shell icons, WPF and standalone benchmarks |
| [v0.3.1 validation and performance](docs/VALIDATION_0.3.1.md) | Final EXE checks, paired Windows measurements and coverage limits |
| [v0.3.0 validation and performance](docs/VALIDATION_0.3.0.md) | Final EXE checks, regression investigation, clipboard results and limits |
| [v0.2.0 validation and performance](docs/VALIDATION_0.2.0.md) | Historical release evidence and its original limitations |
| [v0.1.1 validation and performance](docs/VALIDATION_0.1.1.md) | Historical release evidence and its original limitations |
| [v0.1.0 archive](docs/VALIDATION.md) | Earlier validation evidence |
| [Upstream audit](docs/UPSTREAM_AUDIT.md) | Review of the original project's behavior and implementation |

The detailed engineering and acceptance records are currently in Simplified Chinese.

<a name="致谢与许可证"></a>

## 🌱 Credits and license

NetPeek grew from the product ideas and source audit of [aiXis Studio / Snitch](https://github.com/aixisstudio/Snitch). Its Windows collector and desktop interface were independently rewritten. It uses its own name, assembly, session identifiers and data directory, and does not connect to Snitch's update channel.

Licensed under **[AGPL-3.0-or-later](LICENSE)**, with upstream and PCYBOX Orbis attribution preserved in the [third-party notices](THIRD_PARTY_NOTICES.md). The portable package includes the complete corresponding source. Keep the source and licenses with any redistribution.

---

<p align="center">
  <img src="assets/NetPeek.svg" width="36" height="36" alt="" /><br />
  <em>A little clarity for your connections.</em><br />
  <a href="https://github.com/seiya058904/netpeek/releases/latest"><strong>Take a peek →</strong></a>
  &nbsp;·&nbsp; <a href="#netpeek">Back to top ↑</a>
</p>
