# NetPeek visual system

NetPeek helps people answer three questions in order. Which apps have endpoints? Which process owns each one? What did Windows actually report?

## Window

The pale mint sidebar holds the time range and utility actions. The main column starts with machine totals, followed by the query, its result count and the applications. White rounded rows open in place. Each row shows the executable icon or an initial, the PID or matching process count, a text summary and the total. Stable placement matters when reading a changing list.

We compared several live WPF layouts, including a dark counter strip and a vertical dial. The dial gave too much space to the machine total. The released layout returns to the original light hierarchy. Time and state are now actionable. Choosing a time in the sidebar updates the selector and keeps the query and state. Choosing a top count selects the current snapshot and that state. Repeating the action clears both selectors.

## Scale and meaning

- The top numbers cover the machine at the displayed sample time. Every application summary covers matching endpoints only. Old observations appear once as history. They do not inflate the current TCP and UDP totals.
- The line shows full-machine endpoint totals over 60 seconds, retaining up to 128 sampling attempts. Time runs left to right. The vertical range follows the measured extremes with a minimum span of ten endpoints. Gaps mark partial captures and intervals over six seconds. The last complete view stays visible during failures.
- A record opens with Enter or a double-click. Its text preserves the observation time and both endpoint roles. The menu can find the same IP or port across applications. Alt+Left restores one prior query. Sharing an address alone does not establish a peer relationship.

## Fit and access

The default is 1180 × 800 DIPs. The 720 × 480 minimum shrinks to the monitor work area when needed. Below 900 DIPs wide or 550 high, the sidebar gives way to compact header actions. The time selector remains available. The trend requires 690 DIPs of height. Below 700 DIPs wide, the toolbar wraps. The endpoint grid can release its first three frozen columns to keep all actions reachable. The port stays visible when an IPv6 address is shortened.

Segoe UI and Microsoft YaHei UI carry interface text. Addresses use Cascadia Mono with a Consolas fallback. Native chrome retains the Windows system menu and snap behavior. Focus outlines, text labels and selectable details supplement color. Copy feedback follows the system animation setting. There is no continuous animation loop.

## Mark

The owl’s brow and large eyes carry the silhouette at 16 pixels. A pale face, dark pupils and amber beak keep their contrast on light and dark surfaces. The [SVG](assets/NetPeek.svg) is the source of the 15 ICO frames. Run `powershell.exe -NoProfile -Sta -File scripts/New-AppIcon.ps1`, rebuild, then run `tests/Test-ShellIcon.ps1` against the EXE. The window, sidebar and tray use the embedded ICO. The [cover](docs/readme-cover.svg) repeats the same paths.

See the [release checks and live captures](docs/VALIDATION_0.4.0.md).
