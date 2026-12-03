# ICP Info

Shows a DCS Ctrl+Enter-like controls indicator on the DED screen of the WINCTRL ViperAce ICP (WinWing F-16 ICP): stick, rudder, throttle (up to four engines), toe brakes and, if you have one, the collective. SimAppPro only uses that screen in the DCS F-16C_50 and in Falcon BMS; ICP Info uses it the rest of the time.

No window: run `IcpInfo.exe` and it lives in the notification area. Portable: it installs nothing, adds no service or startup entry and never updates itself. It needs the .NET 10 runtime.

## Use

- Right-click (or left-click) the tray icon:
  - **Pause**: gives the screen back (blank) until you untick it. Use it before flying the DCS F-16C_50, where SimAppPro draws the DED.
  - **Open settings**: opens `IcpInfo.jsonc`.
  - **Show controllers**: writes `controllers.txt` and opens it: every connected controller with its settings line ready to copy (name, guid, USB id and the axes it already shows), its axes with their current values, and a check of your settings.
  - **Exit**: clears the screen and closes.
- The tooltip and the first menu line show the state: showing controls, paused, paused while a listed program runs, ICP not found or settings error.
- While a program from `pauseWhileRunning` runs (Falcon BMS by default), ICP Info pauses by itself.
- Controllers and the ICP can be plugged in or switched on at any time: ICP Info looks for missing ones every 3 seconds.

## Settings

`IcpInfo.jsonc` sits next to the exe and is created on the first start. It is JSON with comments; every key is explained inside it. Changes apply as soon as the file is saved. A mistake shows on the ICP screen with its line number, and the full message is in `IcpInfo.log`.

| Key | Meaning |
|---|---|
| `refreshRate` | Most screen updates per second (1-30, default 20). The screen only changes when a control moves. |
| `pauseWhileRunning` | Program names (`Falcon BMS.exe`) during which the screen is left to SimAppPro. |
| `controllers` | A list with one entry per controller: `{ "name": "…", "guid": "…", "usb": "FFFF:2055", "axes": { "roll": "JOY_X", "pitch": "JOY_Y" } }`. Copy the line from Show controllers and fill in `axes`. `name` is only for you. `guid` is the DirectInput id (the one in DCS file names); when Windows gives the controller a new one (another USB port or hub, a reinstall), the only connected controller with the same `usb` id is used instead, and Show controllers tells you the new guid. |
| `axes` (inside a controller) | `"indicator": "axis"`. Indicators: `roll`, `pitch`, `rudder`, `throttle`, `brakeLeft`, `brakeRight`, `collective`, and `throttle2` to `throttle4` for more engines. Axes use DCS names (`JOY_X` … `JOY_RZ`, `JOY_SLIDER1`, `JOY_SLIDER2`); a minus in front inverts one (`"-JOY_X"`). Each indicator on one axis only. An indicator no axis shows stays empty; without `collective` there is no collective bar. |
| `throttleDetents` | Notches on the throttle bar, in percent of its travel. |

**Several engines:** `throttle`, `throttle2`, `throttle3` and `throttle4` share the throttle bar, split by thin lines, left to right (the bar is 1 to 3 pixels wider). The THR text shows one value while the levers are together, both values when two are apart (`72/68`), and the range with three or four (`68-72`).

To find which axis a control is: hold it at one end, choose Show controllers again and see which value under "Axes now" went to 0% or 100%. With no axes set up, the ICP screen says so.

The indicator shows the controller's own position, as Windows reports it: DCS curves, dead zones and saturation are not applied.

## Command line (for testing)

```
IcpInfo.exe --list                 the Show controllers report, to the console
IcpInfo.exe --test 60              draws for 60 seconds without the tray icon (Ctrl+C stops it)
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
