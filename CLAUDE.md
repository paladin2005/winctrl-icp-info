# ICP Info

Tray-only Windows tool that draws on the DED screen of the user's WINCTRL ViperAce ICP (WinWing F-16 ICP, USB 4098:BF06) what SimAppPro does not show there: SimAppPro only drives the DED in the DCS F-16C_50 and in Falcon BMS. Started 2026-12-03.

## Language

- **The whole project is in English:** code, identifiers, documentation, commit messages, file and folder names, the configuration file and its keys, logs.
- **Only Claude's replies to the user are in Spanish**, short notes between tool calls included. The user writes in Spanish.

## Working rules

- Don't ask permission for read operations (Read, Grep, Glob, ls, cat, find); explore freely while planning.
- Create, modify and delete files in this project without asking for confirmation.
- **The project is private:** never push it, or any part of it, to a public repository or site. It has no remote.
- **Verify against the code, not against this file.** If a claim here contradicts the source, the source wins; then fix this file.
- Record new or changed design decisions in "Design decisions" and new facts about the hardware, SimAppPro or the simulators in "Verified facts". Usage and settings for the user are in `README.md`; keep it in step.
- Facts about DCS input (diff files, `JOY_*` axis names, device ids, the user's bindings) are already in My Controllers: `C:\Workspace\My Controllers\docs\simulators.md` (section 8) and `docs\bindings.md`. Read them there (read-only) instead of finding them out again.

## Before writing code

- Inspect the repository structure and find an existing module with similar functionality; follow its patterns.
- References (read-only): FpsTray (`C:\Workspace\FpsTray`), another tray-only tool of the user; My Controllers (`src/MyControllers/Devices/DirectInputService.cs`), the proven DirectInput reading of the same controllers.

## Code style

- Never add comments when editing code.
- Always `async/await` for async work: no `.ContinueWith()`, `.Result` or `.Wait()`.
- Indent: 2 spaces everywhere (`.editorconfig`).
- C#: primary constructors, file-scoped namespaces, private fields `_camelCase`, `DateTimeOffset` UTC for all dates, single-statement `if`/`for` on one line (`if (!valid) return;`).
- C#: flat namespaces: subfolders are for organization only (everything is `IcpInfo`).
- One app project (`src/IcpInfo`) plus one test project. No Core/UI/Infrastructure split, no interface per class without a reason, no DI container, no MediatR, no AutoMapper.
- **Light on purpose (the user's main requirement):** no WinForms, WPF or any UI framework; Windows APIs through `[LibraryImport]` in `Native/`. No new NuGet package in the app without the user's OK (today only `Vortice.DirectInput`).
- Keep it Native AOT friendly where it costs nothing: no reflection, `System.Text.Json` only through its source generator, `[UnmanagedCallersOnly]` function pointers for Win32 callbacks.

## Git commits

- **Never commit or push unless the user explicitly asks for it in their message.** An earlier plan or a "should I commit?" offer is not a request.
- Format: `type(scope): brief description`
- Types: `feat`, `fix`, `refactor`, `style`, `docs`, `chore`, `test`, `ci`
- Scope: the primary module affected (e.g. `icp`, `input`, `render`, `config`, `tray`, `build`).
- Description in English, lowercase, no trailing period. A single subject line; a short body only when the why is not obvious from the diff.
- **No attribution of any kind:** no `Co-Authored-By`, no "Generated with Claude Code", no mention of Claude, AI or agents, in commits or pull requests.

## Commands

```bash
dotnet build IcpInfo.slnx
tests/IcpInfo.Tests/bin/Debug/net10.0-windows/win-x64/IcpInfo.Tests.exe   # xUnit v3 on Microsoft.Testing.Platform
dotnet publish src/IcpInfo -c Release -o dist                             # dist/IcpInfo.exe, single file, about 1.2 MB
dotnet run --project src/IcpInfo -- --list                                # the Show controllers report, to the console
dotnet run --project src/IcpInfo -- --test 60                             # draws for 60 s without the tray, Ctrl+C stops it
dotnet run --project src/IcpInfo -- --snapshot frame.pbm                  # one frame as a PBM image, to check a layout without the ICP
```

- Without arguments the exe runs in the tray. The user's copy is `dist\IcpInfo.exe` with `dist\IcpInfo.jsonc` (their settings: never overwrite it; republish only replaces the exe). When a settings format change needs their file rewritten, compare the whole file with the version Claude last wrote and carry over every value the user changed (on 2026-12-03 a migration lost their `throttleDetents: [ 75 ]` because only the controller lines were checked).
- The exe is `WinExe` (no console window). `ParentConsole.Attach()` attaches to the console of whoever started it, so `dotnet run` shows the log and Ctrl+C reaches it (without that, Ctrl+C only came back when the test ended).
- Close IcpInfo (tray > Exit) before publishing to `dist`, or the exe cannot be replaced. `taskkill` without `/F` does not close it (the tray window is hidden); to close it from a script, post `WM_CLOSE` (0x10) to the top-level window of class `IcpInfoTray`.
- No Visual Studio on this machine: everything builds with the `dotnet` CLI (.NET SDK 10).
- Native AOT needs the MSVC linker (Visual Studio Build Tools, "Desktop development with C++"), which is not installed.
- Resolve file paths from `AppContext.BaseDirectory`, never from the working directory.

## Design decisions (from the user, keep them unless the user changes them)

- **No interface:** run the exe, it goes straight to a notification-area icon whose menu closes it. Everything else lives in one configuration file next to the exe. Portable: nothing installed, no service, no auto-start, no auto-update.
- **Minimal RAM, no GPU:** frames are drawn in a 1,625-byte buffer in memory and sent only when something changed, at most at the configured rate.
- **C#** (.NET 10, framework-dependent single-file exe, as FpsTray).
- **Phase 1 = a DCS Ctrl+Enter-like controls indicator**, nothing read from DCS: throttle bar on the left, stick box with a cross, rudder bar under it, two toe-brake bars, values as text on the right (PIT, ROL, RUD, THR, BRK). Layout approved by the user on 2026-12-03 from a mockup.
- **Collective:** an optional second bar, 50% thinner, next to the throttle, only when the configuration names one (not everybody has a collective).
- **Throttle detents:** small notches on the throttle bar at percentages set in the configuration.
- **Controllers by DirectInput instance GUID, rescued by USB id** (user's decision 2026-12-03): `controllers` is a list; each entry has `name` (only for reading, never shown on the ICP), `guid`, `usb` and its own `axes` (`"indicator": "axis"`, a leading minus inverts). The user found a first version with named controllers referenced from a separate `axes` section hard to follow, so the axes live inside each controller. If the GUID is not connected, the only connected controller with the same USB id is used (only when exactly one unmatched entry wants that USB id and exactly one free controller has it: `ControllerMatcher`), because GUIDs change with the USB port or hub and after a Windows reinstall (all 11 on 2026-11-14, the Rotor TCS on 2026-11-15). Axes use DCS names (`JOY_X` … `JOY_RZ`, `JOY_SLIDER1`, `JOY_SLIDER2`). An indicator may be on one axis only.
- **The user finds what to write through Show controllers** (tray menu, `controllers.txt`; `--list` prints the same): each connected controller with its settings line ready to copy (with the axes it already shows), its axes now, and a check of the settings (connected, not connected, rescued by USB id with the new GUID to write). A learn wizard on the ICP was offered and not chosen. The default `IcpInfo.jsonc` has no controllers; with no axes the ICP says "NO AXES SET UP YET".
- **Up to four engines** (user's design 2026-12-03): `throttle`, `throttle2`…`throttle4` share the throttle box, split by 1-pixel dividers, left to right, so no new rectangle takes horizontal space; the box is 12 px wide with one lane, 13 with two, 15 with three or four (equal lanes). A divider is lit where both neighbouring lanes are empty and dark where either is filled, so two bars at the same level never merge. THR text: one value while the levers are within 1%, `72/68` with two apart, `68-72` with three or four. The user's S-TECS: `throttle` = `JOY_Y` (left lever, DCS F/A-18 Thrust Left), `throttle2` = `JOY_X` (right lever, the F-16's thrust).
- **Input through DirectInput** (`Vortice.DirectInput`, like My Controllers), polled on the drawing thread at the refresh rate: same axis names and values DCS sees, works in the background without a window.
- **Settings file `IcpInfo.jsonc`** next to the exe, JSON with comments, created from `Assets/IcpInfo.default.jsonc` on first start and reloaded within a second of being saved; an error shows on the ICP screen with its line number. `.jsonc` because VS Code (the user's `.json` editor) flags comments in `.json` as errors; with no `.jsonc` association, "Open settings" falls back to Notepad.
- **Tray menu:** status line, Pause (manual, blanks the screen), Open settings, Show controllers (`controllers.txt`), Exit (blanks the screen). Single instance (`Local\IcpInfo` mutex).
- **SimAppPro owns the screen in the DCS F-16C_50 and in BMS.** Phase 1: pause from the tray menu and automatic pause while a listed process runs (`Falcon BMS.exe`). Phase 2 (reading DCS) will pause by itself in the F-16C_50.
- Phases: 0 = hardware test (protocol, refresh rate, ghosting, coexistence with SimAppPro); 1 = tray app + configuration + controls indicator; 2 = read DCS (aircraft name, per-aircraft layouts, then cockpit data).

## Verified facts

- **The DED is a 200x65 monochrome bitmap.** SimAppPro renders its fonts on the PC (`resources\app.asar.unpacked\config\ICP\ICP_font_*.png`) and sends pixels; its `mainsrc/ICP_LCD/F16_ICP.js` only draws when `NowAircraft == "F-16C_50"` and clears the screen at mission end (checked in SimAppPro 1.17.13).
- **Protocol** (from DedSharp, see below): HID output report of 64 bytes `[0xF0, opType, sequence, length, payload ≤ 60]`. Init once: opType `0x02`, payload `{0}`. A frame is two commands sent as consecutive payload bytes (opType 0, sequence +1 per report, wrapping): each command is `productId u32 (0xBF06), command u32, timestamp u32 (0xFFFF), one zero byte, data length u32, data`. `0x102` writes display memory (4 zero bytes + 65 rows of 25 bytes, least significant bit = leftmost pixel); `0x103` refreshes (data `{0}`). 1,664 bytes, 28 reports per frame. DedSharp refreshes at 10 Hz.
- **The ICP has a single HID collection** (usage `0001:0004`, the joystick itself) with 64-byte input and output reports; `GetRawInputDeviceList` finds it, no SetupAPI needed. Writes need no exclusive access.
- **A full frame takes 28 ms to write** (28 reports, about 1 ms each, measured 2026-12-03 with SimAppPro closed), so about 35 frames per second is the ceiling.
- **The user's axes in DCS** (F-16C_50 and helicopter diffs, 2026-12-03): stick = `VPforce Rhino FFB Joystick` (FFFF:2055) `JOY_X` roll / `JOY_Y` pitch; throttle = `S-TECS MODERN THROTTLE STANDARD` (231D:012D) `JOY_X`; pedals = `WINCTRL Orion Combat Rudder Pedals Metal` (4098:BEF0) `JOY_RZ` rudder, `JOY_RY` left brake, `JOY_RX` right brake; collective = `VPC Rotor TCS` `JOY_RZ`.
- **DCS's `invert` on Thrust (and Collective) does not mean the same here:** DCS's thrust axis is full power at the axis minimum, so a throttle whose raw value grows forward is "inverted" in DCS. The S-TECS reads 0 at idle (DirectInput), so the indicator uses it without inverting.
- **DirectInput needs a moment after `Acquire`:** reading at once gives every axis at 50%; real values come after a few hundred ms.
- **Phase 0 passed on 2026-12-03:** the user saw the indicator on the ICP, smooth at 20 Hz, with slight ghosting they find acceptable. Coexistence with SimAppPro running is not tested yet.
- **Footprint (2026-12-03, tray mode, idle controls):** 15.8 MB private working set (what Task Manager shows), 18.8 MB private bytes, 13 threads, about 0.5% of one core polling at 20 Hz, no GPU.
- Settings errors: `UseSystemResourceKeys` must stay off, or `JsonException` messages become resource keys (`UnmappedJsonProperty, …`); `SettingsFile.Describe` turns an unknown key into `unknown setting <name>`.

## Third party

- **DedSharp** (github.com/broosa/DedSharp, MIT, Byron Roosa 2025): the ICP protocol and `Assets/ded_font.bmp` (72 glyphs of 8x13; code 1 = up/down arrow, code 2 = asterisk, `^` = degree) come from it. Its license text is in `THIRD-PARTY-NOTICES.md`; keep it there.
- Gafware WCICP and llamaXc winwing-f16-ded drive the ICP through WinWing's own DLLs and an Electron bridge: not used.
