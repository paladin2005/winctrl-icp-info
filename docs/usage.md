# ICP Info: usage and settings

Shows a DCS Ctrl+Enter-like controls indicator on the DED screen of the WINCTRL ViperAce ICP (WinWing F-16 ICP): stick, rudder, throttle (up to four engines), toe brakes and, if you have one, the collective. In the DCS F-16C_50 it shows the F-16's own DED, as SimAppPro does, so SimAppPro does not need to run. SimAppPro also uses that screen in Falcon BMS.

No window: run `IcpInfo.exe` and it lives in the notification area. Portable: it installs nothing, adds no service or startup entry and never updates itself. It needs the .NET 10 runtime.

## Modes

- **Auto** (default): DCS data while you fly an aircraft in DCS, your controllers the rest of the time.
- **Controllers**: always the positions of your controllers, as Windows reports them.
- **Telemetry**: always DCS data. The stick, rudder, throttle(s), collective and brakes come from the aircraft's cockpit (what DCS really applies, curves included) and the text side shows the aircraft's name and up to four values (speed, altitude, heading, G… you choose). Without a mission it shows "WAITING FOR DCS".

In the DCS F-16C_50 the screen shows the cockpit's DED (in the auto and telemetry modes). While SimAppPro runs, ICP Info leaves the F-16's DED to it and pauses. In the aircraft of `pauseInAircraft` (none by default) ICP Info pauses in every mode.

DCS data needs the **DCS export**: tray menu > DCS telemetry > Install DCS export. It writes `Saved Games\DCS\Scripts\IcpInfo\IcpInfoExport.lua` and adds one line at the end of `Saved Games\DCS\Scripts\Export.lua` (a backup `Export.lua.bak-icpinfo-<date>` is kept first). Nothing else in `Export.lua` changes: not a space, not a line ending, not the encoding. DCS telemetry > Remove DCS export takes out exactly that line (after another backup), deletes the `IcpInfo` folder and the `--dev` dumps (`IcpInfo-cockpit-params*.txt`, `IcpInfo-ded-*.txt` in `Saved Games\DCS\Logs`), so `Export.lua` is byte for byte what it was before; a line someone changed by hand is left alone and the log says so. It works next to SimAppPro, TelemFFB, SimShaker and other export scripts and only talks to ICP Info on this PC (UDP 127.0.0.1, ports 42090 and 42091).

Cockpits known so far: F/A-18C, AH-64D (pilot and CPG seats), UH-1H, P-51D, TF-51D, P-47D and Mirage F1. Any other aircraft that publishes DCS's generic cockpit params gets the stick, rudder, throttle(s), toe brakes and, in helicopters, the collective from them (ICP Info keeps the first family of params that moves in each flight). Only when neither is available does the name get a `*` and the drawing show your controllers; the text side still shows DCS values. A small "x" in the stick box (and a tick on the rudder bar) marks where the stick and pedals are trimmed, when the aircraft publishes it. In the Bf 109 K-4, a short line inside the stick box's right edge shows the stabilizer trim (at mid-height when it is at zero). A small "B" in the lower-left corner of the stick box means the parking brake is set (AH-64D, AV-8B, CH-47F, F/A-18C, Mi-24P, Mi-8, Mirage F1, P-47D, P-51D/TF-51D).

**Discover cockpit controls (this flight)** (tray menu, once the DCS export is installed): during the next flight, move every control to both ends, one at a time. When the flight ends, `IcpInfo.log` lists which cockpit arguments followed each of your controllers; that is how a new aircraft is added.

## Use

- Right-click (or left-click) the tray icon:
  - **Auto / Controllers / Telemetry**: the mode (saved in the settings).
  - **Pause**: gives the screen back (blank) until you untick it.
  - **Open settings**: opens `IcpInfo.jsonc`.
  - **Show controllers**: writes `controllers.txt` and opens it: every connected controller with its settings line ready to copy (name, guid, USB id and the axes it already shows), its axes with their current values, and a check of your settings.
  - **Discover cockpit controls (this flight)**: see Modes.
  - **DCS telemetry**: Install DCS export (shows as "DCS export installed" once done) and Remove DCS export; see Modes.
  - **Exit**: clears the screen and closes.
- The tooltip and the first menu line show the state: showing controls, paused, paused while a listed program runs, ICP not found or settings error.
- While a program from `pauseWhileRunning` runs (Falcon BMS by default), ICP Info pauses by itself.
- Controllers and the ICP can be plugged in or switched on at any time: ICP Info looks for missing ones every 3 seconds.

## Settings

`IcpInfo.jsonc` sits next to the exe and is created on the first start. It is JSON with comments; every key is explained inside it. Changes apply as soon as the file is saved. A mistake shows on the ICP screen with its line number, and the full message is in `IcpInfo.log`.

| Key | Meaning |
|---|---|
| `mode` | `auto`, `controllers` or `telemetry` (see Modes). |
| `pauseInAircraft` | DCS aircraft names in which the screen stays blank. The F-16C_50 needs no entry. |
| `refreshRate` | Most screen updates per second (1-30, default 20). The screen only changes when a control moves. |
| `icpUsb` | The ICP's USB id, default `4098:BF06` (WinWing ViperAce ICP). If ICP Info does not find yours, Show controllers lists it with its id: write it here and save, no restart needed. |
| `pauseWhileRunning` | Program names (`Falcon BMS.exe`) during which the screen is left to SimAppPro. |
| `controllers` | A list with one entry per controller: `{ "name": "…", "guid": "…", "usb": "FFFF:2055", "axes": { "roll": "JOY_X", "pitch": "JOY_Y" } }`. Copy the line from Show controllers and fill in `axes`. `name` is only for you. `guid` is the DirectInput id (the one in DCS file names); when Windows gives the controller a new one (another USB port or hub, a reinstall), the only connected controller with the same `usb` id is used instead, and Show controllers tells you the new guid. |
| `axes` (inside a controller) | `"indicator": "axis"`. Indicators: `roll`, `pitch`, `rudder`, `throttle`, `brakeLeft`, `brakeRight`, `collective`, and `throttle2` to `throttle4` for more engines. Axes use DCS names (`JOY_X` … `JOY_RZ`, `JOY_SLIDER1`, `JOY_SLIDER2`); a minus in front inverts one (`"-JOY_X"`). Each indicator on one axis only. An indicator no axis shows stays empty; without `collective` there is no collective bar. |
| `throttleDetents` | Notches on the throttle bar, in percent of its travel. |
| `telemetry.lines` | Up to 4 of: `ias`, `tas`, `gs`, `mach`, `alt` (above sea level), `agl`, `ralt` (radar altimeter), `vs`, `hdg` (magnetic), `g`, `aoa`, `fuel`, `rpm`, `gear`, `flaps`, `time`. Default `ias`, `alt`, `hdg`, `g`. |
| `telemetry.textRate` | Text updates per second (1-20, default 4): slower is easier to read on the ICP. |
| `telemetry.units` | `speed` (`kt`, `kmh`, `mph`), `altitude` (`ft`, `m`), `verticalSpeed` (`fpm`, `mps`), `fuel` (`lb`, `kg`); `auto` uses the aircraft's own (km/h and meters in Soviet/Russian aircraft and the German WWII fighters, mph in the P-51, P-47, Spitfire and Mosquito, knots and feet elsewhere). |

**Throttle notches:** your `throttleDetents` show in the controllers drawing (they are where your hardware detents are). In telemetry the notch is the aircraft's afterburner position instead, as DCS's Ctrl+Enter shows it (Mirage F1, F/A-18C, F-5E and any module that publishes it).

**Several engines:** `throttle`, `throttle2`, `throttle3` and `throttle4` share the throttle bar, split by thin lines, left to right (the bar is 1 to 3 pixels wider). The THR text shows one value while the levers are together, both values when two are apart (`72/68`), and the range with three or four (`68-72`).

To find which axis a control is: hold it at one end, choose Show controllers again and see which value under "Axes now" went to 0% or 100%. Controllers are optional for DCS: in an aircraft the drawing comes from DCS, and your controllers only fill in what an aircraft does not publish (the toe brakes of the Flaming Cliffs aircraft, for example). With no axes set up, the controllers mode says so on the ICP, and the auto mode waits for DCS.

The indicator shows the controller's own position, as Windows reports it: DCS curves, dead zones and saturation are not applied.

## Command line (for testing)

```
IcpInfo.exe --dev                  the tray app with developer tools: Discover cockpit controls in the menu, Check lines
                                   in the log, cockpit params and DED dumps in Saved Games\DCS\Logs (off without --dev)
IcpInfo.exe --list                 the Show controllers report, to the console
IcpInfo.exe --install-dcs          the same as the menu's Install DCS export
IcpInfo.exe --remove-dcs           the same as the menu's Remove DCS export
IcpInfo.exe --test 60              draws for 60 seconds without the tray icon (Ctrl+C stops it); add --discover to discover during it
IcpInfo.exe --snapshot frame.pbm   one frame from the current positions, as a PBM image
```

From the source: `dotnet run --project src/IcpInfo -- --test 60`.

## Build

```
dotnet build IcpInfo.slnx
tests/IcpInfo.Tests/bin/Debug/net10.0-windows/win-x64/IcpInfo.Tests.exe
dotnet publish src/IcpInfo -c Release -o dist
```

`dist\IcpInfo.exe` is a single file of about 1.2 MB. The icon comes from `tools/make-icon.py` (Python with Pillow).

## Credits

The ICP display protocol and the DED font come from [DedSharp](https://github.com/broosa/DedSharp) (MIT); see `THIRD-PARTY-NOTICES.md`.
