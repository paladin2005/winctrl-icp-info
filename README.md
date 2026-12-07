# ICP Info

A small Windows tray app for the **WinWing ViperAce ICP** (the WINCTRL F-16 ICP). It uses the ICP's DED screen in every aircraft, not only in the F-16:

- In any DCS aircraft it shows a controls indicator like DCS's own Ctrl+Enter box (stick, rudder, throttles, collective, toe brakes) plus some flight data (speed, altitude, heading, G and more).
- In the DCS F-16C it shows the real cockpit DED, so SimAppPro does not need to run.
- Outside DCS it shows where your own controllers are.
- If you also have a WinWing CarrierAce UFC, in the DCS F/A-18C it shows the cockpit UFC on it (scratchpad, options and comm channels), also without SimAppPro, and in the AH-64D it shows the fuel.
- If you have a WinWing CarrierAce PTO 2, in the DCS F/A-18C its lamps follow the cockpit (master caution, jettison stations, gear, flaps, hook), and in some other aircraft its gear lights too, also without SimAppPro.

![ICP Info in the F/A-18C](docs/images/dcs-fa18c.png)

No window, no installer, no service and no startup entry. You run one exe, it sits in the notification area, and everything is set in one settings file. It uses about 16 MB of RAM, about half a percent of one CPU core, and no GPU.

> ICP Info is a free community tool. It is not made by or affiliated with WinWing or Eagle Dynamics.

## Contents

- [What it shows](#what-it-shows)
- [Requirements](#requirements)
- [Getting started](#getting-started)
- [The tray menu](#the-tray-menu)
- [Modes](#modes)
- [DCS telemetry](#dcs-telemetry)
- [The F-16C DED](#the-f-16c-ded)
- [The UFC](#the-ufc)
- [The PTO 2 lamps](#the-pto-2-lamps)
- [Aircraft](#aircraft)
  - [Aircraft not tested yet](#aircraft-not-tested-yet) (how you can help)
- [Settings](#settings)
- [Command line](#command-line)
- [Files it writes](#files-it-writes)
- [Troubleshooting](#troubleshooting)
- [Building from source](#building-from-source)
- [How it works](#how-it-works)
- [License and credits](#license-and-credits)

## What it shows

### Your controllers

![Controllers mode](docs/images/controllers.png)

From left to right:

| Part | What it is |
|---|---|
| Throttle bar | Your throttle. With two to four engines the bar is split in lanes, left to right. The small notches are your hardware detents (set in the settings). |
| Collective bar | The thin bar, only if you set a collective axis. |
| Stick box | A cross where your stick is. The dotted lines are the centre. |
| Rudder bar | Under the stick box. |
| Toe brakes | One box with two lanes, left and right brake. |
| Text | `PIT` and `ROL` (stick, -1 to +1), `RUD` (rudder), `THR` (throttle in percent; `71/66` when two levers are apart, `68-72` with three or four), `BRK` (left and right brake in percent). |

This mode shows the raw position Windows reports, before any DCS curve or dead zone.

### DCS telemetry

While you fly, the same drawing shows what DCS applies in the cockpit: the stick, rudder, throttles, collective and brakes of the aircraft itself, curves and trim included. The text side shows the aircraft's name and up to four values that you choose.

| | |
|---|---|
| ![AH-64D](docs/images/dcs-ah64d.png) | **AH-64D in a hover.** Collective bar, two engine levers, left toe brake pressed. The small "x" in the stick box is where the stick is trimmed, and the tick on the rudder bar is the pedal trim. The "B" in the lower left corner means the parking brake is set. |
| ![F-4E](docs/images/dcs-f4e.png) | **F-4E.** The cross is the cockpit stick, which follows your input with some lag, as in DCS's own box. The small square is your own stick. The throttle notch is the military gate, where the afterburner starts. |
| ![Bf 109 K-4](docs/images/dcs-bf109k4.png) | **Bf 109 K-4.** Speed in km/h and altitude in meters, as in the real aircraft. The short line on the right edge of the stick box is the stabilizer trim: at mid height when it is at zero, short travel up, long travel down, like DCS's "trim stab" scale. |

In jets with an afterburner the throttle notch is where the afterburner starts, as DCS's Ctrl+Enter box shows it (see the F/A-18C picture at the top).

### The F-16C DED

| | |
|---|---|
| ![CNI page](docs/images/f16-ded-cni.png) | ![COM1 page](docs/images/f16-ded-com1.png) |
| ![LIST page](docs/images/f16-ded-list.png) | ![CRUS TOS page](docs/images/f16-ded-crus.png) |

In the DCS F-16C the screen shows the cockpit DED itself, with highlighted (inverse) fields and the data entry asterisks, as SimAppPro does. More in [The F-16C DED](#the-f-16c-ded).

### Messages

| | |
|---|---|
| ![Waiting for DCS](docs/images/message-waiting-for-dcs.png) | **Waiting for DCS.** No mission is running. Without controllers set up, it also reminds you that they are optional for DCS. |
| ![No axes set up](docs/images/message-no-axes.png) | **No axes set up yet.** The controllers mode needs at least one axis in the settings. |
| ![Settings error](docs/images/message-settings-error.png) | **Settings error.** Shows the line and the problem. Fix the file and save; it reloads by itself. |

These pictures are made with the app's own drawing code, so they are the same pixels the ICP gets.

## Requirements

- Windows 10 or 11, 64-bit.
- A WinWing ViperAce ICP (USB id `4098:BF06`). Another ICP revision may work if it uses the same protocol, see the `icpUsb` setting.
- Optional: a WinWing CarrierAce UFC (the UFC + HUD set, USB id `4098:BEDE`) for the UFC pages, and a WinWing CarrierAce PTO 2 (USB id `4098:BF05`) for its lamps. ICP Info works with any of these devices, alone or together.
- The [.NET 10 Runtime](https://dotnet.microsoft.com/download/dotnet/10.0) (x64). The plain ".NET Runtime" is enough; the Desktop Runtime also works.
- For telemetry: DCS World. For the controllers mode: any DirectInput game controllers.

## Getting started

1. Download the zip from the [Releases](https://github.com/paladin2005/winctrl-icp-info/releases) page (or build it, see [Building from source](#building-from-source)) and unzip it in any folder you like, for example `C:\Tools\ICP Info`. The folder must be writable, because the settings file goes next to the exe. Windows SmartScreen may warn the first time, because the exe is not signed.
2. Run `IcpInfo.exe`. An icon appears in the notification area (it may be hidden under the arrow). ICP Info finds the ICP by itself and creates `IcpInfo.jsonc` next to the exe.
3. For DCS: tray icon > **DCS telemetry** > **Install DCS export**, then start a mission. That is all: in an aircraft the ICP shows the cockpit, and in the F-16C it shows the DED.
4. Optional, for the controllers mode (or to fill in what an aircraft does not publish): tray icon > **Show controllers**. It opens a text file with one line per connected controller, ready to copy. Then **Open settings**, paste the lines in `controllers`, and say which axis shows what. See [Controllers](#controllers).

To start it with Windows, put a shortcut to `IcpInfo.exe` in your Startup folder (`Win+R`, `shell:startup`). ICP Info never does this by itself.

## The tray menu

Right-click (or left-click) the tray icon:

| Item | What it does |
|---|---|
| `ICP Info 0.1.0-beta: ...` | The version and the current state, for example `Controllers`, `Telemetry: FA-18C`, `DED: F-16C`, `Paused`, `ICP not found`. The icon's tooltip shows the state too. |
| `UFC: ...` | Only when a UFC is connected: the aircraft while it shows its page (`FA-18C`, `AH-64D`), `No page in the ...` in an aircraft without one, `Waiting for DCS`, `Paused` or `Left to SimAppPro`. |
| `PTO2: ...` | The same for the PTO 2 lamps, only when a PTO 2 is connected: the aircraft while it drives the lamps, `No lamps in the ...` in an aircraft without them, `Waiting for DCS`, `Paused` or `Left to SimAppPro`. |
| **Auto (DCS data when flying)** | Mode: DCS data while you fly, your controllers the rest of the time. The default. |
| **Controllers** | Mode: always your controllers. |
| **Telemetry (DCS data)** | Mode: always DCS data, "WAITING FOR DCS" without a mission. |
| **Pause** | Blanks the screen and leaves it alone until you untick it. |
| **Open settings** | Opens `IcpInfo.jsonc` in your editor for `.jsonc` files, or in Notepad. |
| **Show controllers** | Writes `controllers.txt` and opens it: every connected controller with its settings line, its axes with their current values, and a check of your settings. |
| **DCS telemetry** > **Install DCS export** | Installs the DCS export (see [DCS telemetry](#dcs-telemetry)). Shows as "DCS export installed" once done. |
| **DCS telemetry** > **Remove DCS export** | Removes it again, leaving `Export.lua` as it was before. |
| **Exit** | Blanks the screen and closes ICP Info. |

The mode you pick is saved in the settings file. Controllers and the ICP can be plugged in or switched on at any time: ICP Info looks for missing ones every 3 seconds.

## Modes

- **Auto** (default): DCS data while you fly an aircraft in DCS, your controllers the rest of the time. Without any controller set up, it just waits for DCS.
- **Controllers**: always your controllers, even in DCS.
- **Telemetry**: always DCS data. Without a mission the screen says "WAITING FOR DCS".

ICP Info also pauses by itself (blank screen):

- while a program from `pauseWhileRunning` runs (Falcon BMS by default, where SimAppPro drives the DED),
- in the DCS F-16C while SimAppPro runs, so the two never fight over the screen (the same for the UFC in the F/A-18C),
- in the DCS aircraft listed in `pauseInAircraft` (none by default).

## DCS telemetry

DCS data needs a small export script. **DCS telemetry > Install DCS export** does two things:

1. It writes `Saved Games\DCS\Scripts\IcpInfo\IcpInfoExport.lua`.
2. It adds this one line at the end of `Saved Games\DCS\Scripts\Export.lua` (creating the file if there is none):

   ```lua
   pcall(function() local IcpInfoLfs = require('lfs'); dofile(IcpInfoLfs.writedir() .. 'Scripts/IcpInfo/IcpInfoExport.lua'); end)
   ```

Nothing else in `Export.lua` changes: not a space, not a line ending, not the encoding. This matters, because some tools (SimAppPro is one) add their own line again, duplicated, as soon as its bytes change. A backup `Export.lua.bak-icpinfo-<date>` is made before every change.

**Remove DCS export** takes out exactly the bytes Install added, so `Export.lua` is back byte for byte. It also deletes the `IcpInfo` folder and the diagnostic dumps described in [Files it writes](#files-it-writes). If someone edited our line by hand, it is left alone and the log says so.

Notes:

- The export works next to other export scripts (tested with SimAppPro, TelemFFB and SimShaker). It keeps their `LuaExportStart`, `LuaExportAfterNextFrame` and `LuaExportStop` running.
- DCS loads export scripts when a mission starts. After installing, start a new mission (no need to restart DCS).
- When you update ICP Info, it updates `IcpInfoExport.lua` by itself at the next start.
- It only talks to ICP Info on your own PC: UDP on 127.0.0.1, ports 42090 and 42091. Nothing goes to the network.
- It only reads your own aircraft. It has been tested in single player; a multiplayer server can limit what export scripts may read.

### The telemetry text

The first line is the aircraft's name. A `*` after it means ICP Info does not know that cockpit yet, so the drawing shows your controllers instead (the text is still DCS data). Then up to four values from this list:

| Key | Shows | Key | Shows |
|---|---|---|---|
| `ias` | Indicated airspeed | `hdg` | Magnetic heading |
| `tas` | True airspeed | `g` | G load |
| `gs` | Ground speed | `aoa` | Angle of attack, degrees |
| `mach` | Mach number | `fuel` | Fuel |
| `alt` | Altitude above sea level | `rpm` | Engine RPM, percent (both engines when there are two) |
| `agl` | Height above the ground | `gear` | Landing gear |
| `ralt` | Radar altimeter | `flaps` | Flaps, percent |
| `vs` | Vertical speed | `time` | Mission time |

The default is `ias`, `alt`, `hdg` and `g`. The text is refreshed 4 times per second by default, because the DED leaves a slight ghost when text changes fast.

## The F-16C DED

In the DCS F-16C the ICP shows the cockpit DED, in the auto and telemetry modes. It is read from DCS with the DCS export, so install that first.

- **With SimAppPro closed**, ICP Info draws the DED. SimAppPro is then only needed for firmware updates of your WinWing devices. The ICP's button backlight does not need SimAppPro.
- **With SimAppPro running**, ICP Info pauses in the F-16C and leaves the DED to SimAppPro. When the mission ends, ICP Info takes the screen back.

ICP Info places every DED field with the layout from the F-16C module's own page scripts, read from your DCS installation. So when a DCS update moves a field, the ICP follows without an ICP Info update. The pages tested in flight so far are CNI, COM1, COM2, IFF, CRUS, LIST, MISC and HMCS. If a page looks wrong, please report it (see [Troubleshooting](#troubleshooting)).

Falcon BMS: SimAppPro still draws the DED there, and ICP Info pauses while `Falcon BMS.exe` runs. Drawing the BMS DED is planned.

## The UFC

With a WinWing CarrierAce UFC connected, its displays show a page for the aircraft you fly. Everything comes from DCS with the DCS export, like the F-16C DED, so install that first. The UFC works in every mode, because it has nothing else to show.

### F/A-18C

The cockpit UFC itself: the scratchpad (two letters and seven digits), the five option windows with their selection colons, and the COMM 1 and COMM 2 channels.

### AH-64D

The Apache has no UFC, and in it you hardly look at one, so ICP Info keeps it quiet: option 1 shows the internal fuel in pounds, and everything else stays blank. A first page like the one of [Universal UFC](https://github.com/llamaXc/winwing-ufc-addon) (by Wostg and ANDR0ID), with radar altitude, heading, speed and more, was too busy in flight. This page is new.

### A-10A, A-10C, A-10C II, AV-8B, CH-47F, F-15C

Option 1 shows the fuel in pounds (in the A-10C, A-10C II, AV-8B and CH-47F only the internal fuel), everything else stays blank. The MiG-29A, MiG-29G and MiG-29S (Flaming Cliffs) show their total fuel the same way, in kilograms (flown in the MiG-29A), and so do the Su-25 and Su-25T, the Su-27 and J-11A, and the Su-33.

### F-16C

Option 1 shows the fuel totalizer of the cockpit's fuel quantity indicator, in pounds, external tanks included: the same number as in the cockpit. While the speedbrake is open, the scratchpad shows `SB` and how far it is open in percent (for example `SB 45`), so an open speedbrake is hard to miss; closed, the scratchpad stays blank.

### Bf 109 K-4

Option 1 shows the fuel in litres, read from the cockpit's own fuel gauge (0 to 400 litres), so it is what the needle shows.

### F-5E, F-5E FC

Option 1 shows the fuel in pounds: the sum of the two needles of the cockpit's fuel quantity indicator (left and right, 0 to 2,500 lb each). Flown: it matches the cockpit.

### F-86F FC

Option 1 shows the fuel in pounds, read from the cockpit's own fuel gauge (0 to 3,200 lb), so it is what the needle shows. Flown: it matches the cockpit.

### F4U-1D Corsair

Option 1 shows the fuel in US gallons, read from the cockpit's main tank gauge (0 to 230 gallons), so it is what the needle shows. Flown: it matches the cockpit.

### Fw 190 A-8, Fw 190 D-9

Option 1 shows the total fuel in kilograms, as DCS publishes it (the cockpit gauge shows one tank at a time). Flown: it matches DCS's fuel.

### Ka-50, Ka-50 III

Option 1 shows the internal fuel in kilograms, like the cockpit. Flown in the Ka-50 III.

### Mi-24P, Mi-8MTV2

Option 1 shows the total fuel in kilograms, as DCS publishes it (the cockpit gauges have a tank selector). Flown in both: it matches DCS's fuel.

### MiG-15bis FC

Option 1 shows the fuel in litres, read from the cockpit's own fuel gauge, so it is what the needle shows. Flown: it matches the cockpit.

### MiG-21bis

Option 1 shows the fuel in litres, read from the cockpit's own fuel gauge (0 to 6,000 litres), so it is what the needle shows. Flown: it matches the cockpit.

### Mirage F1 (CE, EE, BE)

Option 1 shows the cockpit's fuel remaining counter: the same number as in the cockpit. Flown: it matches the cockpit.

### Mosquito FB Mk VI

Option 1 shows the fuel in imperial gallons: the sum of its six tank gauges, each on its own scale. Flown: it matches the cockpit.

### OH-58D Kiowa Warrior

Option 1 shows the total fuel in pounds, as DCS publishes it. Flown.

### P-47D (all variants)

Option 1 shows the fuel in US gallons: the main and auxiliary tank gauges added up. Flown: it matches the cockpit.

### P-51D, TF-51D

Option 1 shows the fuel in US gallons: its tank gauges added up (left and right wing, plus the fuselage tank in the P-51D; the TF-51D has none). Flown in the P-51D.

### SA342 Gazelle (all variants)

Option 1 shows the fuel in litres, read from the cockpit's fuel gauge (0 to 500 litres), so it is what the needle shows. Flown: it matches the cockpit.

### Spitfire LF Mk IX (and CW)

Option 1 shows the total fuel in pounds, as DCS publishes it (the cockpit's fuel gauge only reads while its button is pressed). Flown.

### UH-1H

Option 1 shows the fuel in pounds, read from the cockpit's fuel gauge (0 to 1,580 lb), so it is what the needle shows. Flown: it matches the cockpit.

### F-4E

Option 1 shows the counter of the cockpit's fuel quantity indicator, in pounds: the same number as in the cockpit. Flown: it matches the cockpit.

### Fuel

The option window has four characters and cannot draw a dot, so from 10,000 up the fuel shows in thousands, rounded down: 11,087 lb is `11K`. Below 10,000 it shows the whole number.

### Everywhere

- **With SimAppPro closed**, ICP Info drives the UFC. The UFC's buttons still go straight to DCS as before.
- **With SimAppPro running**, ICP Info does not touch the UFC at all and leaves it to SimAppPro.
- In other aircraft and outside DCS the scratchpad shows `rEAdY`: ICP Info has the UFC and waits. When you pause ICP Info and when you exit it, the UFC is blank.

The UFC has segment displays, not a screen, so it shows only what its segments can draw, the same characters as SimAppPro. Only the UFC + HUD set (USB id `4098:BEDE`) has been tried. Other UFC models are not supported yet.

I have flown the F/A-18C page with my UFC + HUD and it matches the cockpit. It is still new: if something looks different from the cockpit, please report it (see [Troubleshooting](#troubleshooting)).

## The PTO 2 lamps

With a WinWing CarrierAce PTO 2 connected, in the DCS F/A-18C its lamps follow the cockpit lamps, the same ones SimAppPro drives:

| PTO 2 lamp | Follows |
|---|---|
| CAUTION | The master caution light |
| CTR, LI, LO, RI, RO | The jettison station select lights |
| NOSE, LEFT, RIGHT | The landing gear lights |
| FLAPS, HALF, FULL | The flaps lights |
| HOOK | The hook light |
| Gear handle | The light in the landing gear handle |
| JETT | On while the instrument panel lights are on (the INST PNL knob), as SimAppPro does |

Other aircraft use the PTO 2 lamps that mean the same thing in their cockpit:

| Aircraft | PTO 2 lamps |
|---|---|
| F-16C | CAUTION (master caution), gear handle (its warning light), NOSE, LEFT and RIGHT (the three green gear lights) and HOOK. No FLAPS: it has no flap lever, and DCS's flaps value is always on in the F-16C |
| A-10C, A-10C II | CAUTION (master caution), gear handle (its warning light), NOSE, LEFT and RIGHT (the three green gear lights), FLAPS (flaps out of the up position) |
| AV-8B | CAUTION (master caution), gear handle, NOSE (nose gear) and LEFT and RIGHT (the outrigger wheels), FLAPS (flaps out of the up position). The main gear has no lamp on the PTO 2. |
| AH-64D (pilot and CP/G, each seat its own lamps) | CAUTION (master caution) and LO, LI, RI, RO (the jettison select lights of the four wing pylons), both flown. The gear is fixed, so no gear lamps. |
| Bf 109 K-4 | CAUTION (its fuel reserve warning lamp, the only warning lamp it has), FLAPS (flaps out of the up position), gear handle (red while the gear moves), LEFT and RIGHT (its two green gear lamps), NOSE (the tail wheel down). |
| CH-47F | CAUTION (master caution, from either pilot's lamp, in any seat). No flaps, fixed gear. |
| F-5E, F-5E FC | CAUTION (master caution), gear handle (its warning light), NOSE, LEFT and RIGHT (the three green gear lights), FLAPS (the flap indicator out of the up position), HOOK (the hook light). Flown: all of them follow the cockpit. |
| F-86F FC | CAUTION (the FWD and AFT fire warning lights: it has no master caution), gear handle (its gear unsafe light), NOSE, LEFT and RIGHT (gear down), FLAPS (flaps out of the up position). No hook. Flown: all of them follow the cockpit. |
| F4U-1D Corsair | gear handle (red while the gear moves), NOSE (the tail wheel), LEFT and RIGHT (the module's gear leg positions, down), FLAPS (flaps out of the up position), HOOK (the hook handle down). No master caution or warning lamp, so no CAUTION. Flown: all of them follow the cockpit. |
| Fw 190 A-8, Fw 190 D-9 | CAUTION (the two fuel low warning lamps: no master caution), gear handle (red while the gear moves), LEFT and RIGHT (the green gear down lamps), NOSE (the tail wheel down), FLAPS (the takeoff or landing flaps lamp). Flown in both: all of them follow the cockpit. |
| Ka-50, Ka-50 III | CAUTION (master caution), gear handle (the EXTEND GEAR warning light, and red while the gear moves), NOSE, LEFT and RIGHT (the three green gear down lamps). No flaps, no hook. Flown in the Ka-50 III: all of them follow the cockpit (the Ka-50 has the same lamps). |
| Mi-24P (pilot and operator, each seat its own gear lamps) | CAUTION (the FIRE warning light: no master caution), gear handle (red while the gear moves), NOSE, LEFT and RIGHT (the green gear down lamps). No flaps, no hook. Flown: all of them follow the cockpit. |
| Mi-8MTV2 | CAUTION (the FIRE warning light: no master caution). Fixed gear, no flaps, no hook. Flown. |
| MiG-15bis FC | CAUTION (the fire warning light: no master caution), gear handle (the EXTEND GEARS warning light, and red while the gear moves), LEFT, NOSE and RIGHT (the gear extended lamps), FLAPS (the flaps extended lamp). No hook. Flown: all of them follow the cockpit. |
| MiG-21bis | CAUTION (the SORC central warning light), gear handle (the CHECK GEAR light, and red while the gear moves), NOSE, LEFT and RIGHT (the green gear down lamps), FLAPS (the flaps light, or the flaps out of the up position). No hook. Flown: all of them follow the cockpit. |
| Mirage F1 (CE, EE, BE) | CAUTION (the two PANNE master failure lights), gear handle (the U/C TRAIN warning light, and red while the gear moves), LEFT, NOSE and RIGHT (the green gear down lights), FLAPS (flaps out of the up position). No hook in the module. Flown: all of them follow the cockpit. |
| Mosquito FB Mk VI | CAUTION (the two fuel pressure warning lights: no master caution), gear handle (red while the gear moves), LEFT and RIGHT (the green undercarriage down lights), NOSE (the tail wheel down), FLAPS (the flaps gauge out of the up position). No hook. Flown: all of them follow the cockpit. |
| OH-58D Kiowa Warrior | None: no gear, flaps or hook, and its warnings and cautions only show on its multi-function display, drawn by the module's own code, which DCS does not publish. |
| P-47D (D-30, D-30 bl1, D-40) | CAUTION (the fuel level warning and the turbo overspeed lights: no master caution), gear handle (red while the gear moves), NOSE, LEFT and RIGHT (its one green light: all the gear down and locked), FLAPS (flaps out of the up position). No hook. Flown: all of them follow the cockpit. |
| P-51D, TF-51D | gear handle (red while the gear moves), NOSE, LEFT and RIGHT (its one green light: all the gear down and locked), FLAPS (flaps out of the up position). No warning lamps, so no CAUTION. No hook. Flown in the P-51D: all of them follow the cockpit. |
| SA342 Gazelle (M, L, Minigun) | CAUTION (the red ALARME warning light). Skids, no flaps, no hook. Flown. |
| Spitfire LF Mk IX (and CW) | CAUTION (the fuel pressure warning light: no master caution), gear handle (red while the gear moves), NOSE, LEFT and RIGHT (its green gear DOWN light; the tail wheel is fixed), FLAPS (flaps down). No hook. Flown: all of them follow the cockpit. |
| UH-1H | CAUTION (master caution). Skids, no flaps, no hook. Flown. |
| F-4E | CAUTION (master caution), gear handle (its red light, and red while the gear moves), NOSE, LEFT and RIGHT (the gear windows show the wheel), FLAPS (the flaps window out of UP), HOOK (the HOOK DOWN light). Flown: all of them follow the cockpit. |
| MiG-29A, MiG-29G, MiG-29S (Flaming Cliffs) | The same as the A-10A. No hook. Flown in the MiG-29A. |
| Su-25, Su-25T (Flaming Cliffs) | The same as the A-10A. No hook. Flown. |
| Su-27, J-11A (Flaming Cliffs) | The same as the A-10A. No hook. Flown in the Su-27. |
| Su-33 (Flaming Cliffs) | The same as the A-10A, plus HOOK (the hook out of its stowed position). Flown. |
| F-15C (Flaming Cliffs) | The same as the A-10A. No HOOK: DCS has no command to lower the F-15C's hook. |
| A-10A (Flaming Cliffs) | CAUTION (master caution), FLAPS (flaps out of the up position), gear handle (red while the gear moves), NOSE, LEFT and RIGHT (gear down). Flown: flaps and gear follow the cockpit; the master caution did not light with an engine shut down, so it is not confirmed. |
| JF-17, Mirage 2000C | Gear handle only, as SimAppPro reads it (not checked: I don't fly these) |

SimAppPro lights only the gear handle in these aircraft. The master caution, the green gear lights and the F-16C hook are an ICP Info extra. I have flown the F-16C, the A-10C II and the AV-8B with them: the master caution (blinking too), the gear handle, the green gear lights and the F-16C hook follow the cockpit. If one looks wrong, please report it.

It reads the cockpit lamps with the DCS export, so install that first. Like the UFC, it works in every mode, leaves the PTO 2 alone while SimAppPro runs, and turns the lamps off in other aircraft, when you pause ICP Info and when you exit it.

ICP Info only switches the lamps on and off. It never changes the PTO 2's brightness settings (the panel backlight and the lamp brightness you set in SimAppPro, which the PTO 2 keeps), and it saves nothing in the panel.

I have flown it in the F/A-18C with my PTO 2 and every lamp follows the cockpit. The original PTO (the first version) is not supported: I don't have one.

## Aircraft

Some aircraft have their own profile in ICP Info (which cockpit animation drives the stick, the throttles and so on). Most others publish DCS's generic cockpit values, which ICP Info reads by itself. These aircraft have been flown with ICP Info:

| Aircraft | Source | Extras drawn |
|---|---|---|
| F/A-18C | Own profile | Afterburner notch, parking brake "B" |
| F-16C | DED | The cockpit DED instead of the controls drawing |
| F-4E (pilot seat) | Own profile | Afterburner notch at the military gate, your stick as a second marker |
| F-5E | Own profile | Afterburner notch |
| MiG-15bis FC | Own profile | Toe brakes from the cockpit's brake pressure gauges |
| F-86F FC | Own profile | |
| Mosquito FB Mk VI | Own profile | WEP mark on the throttle (75%, as DCS's own box), toe brakes from the cockpit's brake pressure gauges |
| OH-58D Kiowa Warrior | Own profile | Collective, trim "x"; no brakes drawn (skids) |
| SA342 Gazelle | Own profile | Collective, trim "x"; no brakes drawn (skids) |
| Spitfire LF Mk IX (and CW) | Own profile | One throttle lane, toe brakes from the cockpit's brake pressure gauges (its brake is a lever on the stick) |
| MiG-21bis | Own profile | Throttle from your own controller (the module does not publish its throttle lever), its one brake lever in both brake lanes |
| Mirage F1 (EE, CE, BE) | Own profile | Afterburner notch, parking brake "B", trim "x" |
| A-10A, F-15C | Generic values | Toe brakes from your own pedals (these aircraft do not publish them) |
| MiG-29A, MiG-29G, MiG-29S | Generic values | Afterburner notch; no brakes drawn (`BRK -- --`): they brake with a lever on the stick, and DCS does not publish it |
| Su-27, J-11A | Generic values | Afterburner notch at 75%, toe brakes from your own pedals (these aircraft do not publish them) |
| Su-33 | Own profile | Generic values, its full throttle (0.92 in DCS) drawn as 100%, afterburner notch, toe brakes from your own pedals |
| Su-25, Su-25T | Own profiles | Generic values, but the rudder from DCS's rudder position in percent (its normalized rudder value stays at 0); no brakes drawn, as the MiG-29 (a lever on the stick) |
| AH-64D (pilot and CP/G) | Own profile | Collective, parking brake "B", trim "x" |
| UH-1H | Own profile | Collective; no brakes drawn (skids) |
| Mi-24P | Generic values | Collective, parking brake "B", trim "x" |
| Mi-8MTV2 | Generic values | Collective, parking brake "B" |
| CH-47F | Generic values | |
| P-51D, TF-51D, P-47D | Own profiles | Parking brake "B" |
| Fw 190 A-8, Fw 190 D-9 | Generic values | |
| Bf 109 K-4 | Generic values | Stabilizer trim |

Some modules publish their generic values with the stick reversed. The ones in the table (Fw 190, Mi-24P, Mi-8MTV2, CH-47F, Bf 109 K-4) are already known. For other modules ICP Info learns it during a flight by comparing DCS with your own controllers, and remembers it for the next flights in `IcpInfo.learned.json`.

The trim "x" and the pedal trim tick come from DCS's force feedback centre, so they show in every aircraft that publishes it, sometimes even where DCS's own box does not draw them (the Mi-24P, for example).

### Aircraft not tested yet

I have tested ICP Info with many modules, and it works well in them, but not with all of them. I also don't own every DCS module: for example the F-14, the Mirage 2000C and the AJS-37 Viggen, and most of the newest ones like the MiG-29A, the C-130J, the F-100 and the La-7. I don't know how ICP Info behaves in those.

Most modules publish DCS's generic cockpit values, so there is a good chance they just work. If a module looks wrong (a cross that does not move or moves the wrong way, no throttle, wrong brakes, a `*` after the name), this is how you can help me add it. It takes a few minutes:

1. Set up your controllers in the settings first (see [Controllers](#controllers)). Discover compares the cockpit with your own controllers, so it needs them.
2. Exit ICP Info from the tray menu and start it again with `IcpInfo.exe --dev` (from a command prompt in its folder, or with a shortcut that has `--dev` at the end of its target).
3. Tray icon > **Discover cockpit controls (this flight)**.
4. Start a mission in that aircraft. In the cockpit, move each control slowly to both ends, one at a time: stick left and right, stick forward and back, rudder, each throttle, the collective, each toe brake. If the aircraft has them, also move the trim and set and release the parking brake.
5. End the mission. Discover switches itself off and writes what it found in the log.
6. Open an [issue](https://github.com/paladin2005/winctrl-icp-info/issues) with the aircraft's name and attach `IcpInfo.log` (next to the exe) and the `IcpInfo-*.txt` files from `Saved Games\DCS\Logs`.

With those files I can see which cockpit animations and values follow each of your controls and add a profile for that aircraft. When you are done, start ICP Info again without `--dev`, so it writes no diagnostic files.

## Settings

`IcpInfo.jsonc` sits next to the exe. It is JSON with comments, and every key is explained inside it. Changes apply as soon as you save the file. A mistake shows on the ICP with its line number (and in `IcpInfo.log`) until you fix it and save again.

| Key | Default | Meaning |
|---|---|---|
| `mode` | `"auto"` | `auto`, `controllers` or `telemetry`, see [Modes](#modes). The tray menu changes it too. |
| `refreshRate` | `20` | Most screen updates per second, 1 to 30. The screen is only sent when something changed. One update takes about 28 ms on the USB cable. |
| `icpUsb` | `"4098:BF06"` | The ICP's USB id. Change it only if ICP Info does not find your ICP: **Show controllers** lists the ICP with its id. Saving a new id takes effect at once. |
| `ufcUsb` | `"4098:BEDE"` | The UFC's USB id, the same way. Without a UFC there is nothing to change. |
| `pto2Usb` | `"4098:BF05"` | The PTO 2's USB id, the same way. Only the PTO 2 is supported, not the original PTO. |
| `pauseWhileRunning` | `[ "Falcon BMS.exe" ]` | While one of these programs runs, the screen is left alone. |
| `pauseInAircraft` | `[ ]` | DCS aircraft names (as DCS names them, for example `"F-14B"`) in which the screen stays blank. The F-16C needs no entry. |
| `controllers` | `[ ]` | Your controllers and their axes, see below. |
| `throttleDetents` | `[ ]` | Notches on the throttle bar in the controllers drawing, in percent, for example `[ 75 ]`. |
| `telemetry.lines` | `[ "ias", "alt", "hdg", "g" ]` | Up to 4 values for the text side, see [The telemetry text](#the-telemetry-text). |
| `telemetry.textRate` | `4` | Text updates per second, 1 to 20. Slower is easier to read on the DED. |
| `telemetry.units` | all `"auto"` | `speed`: `kt`, `kmh`, `mph`. `altitude`: `ft`, `m`. `verticalSpeed`: `fpm`, `mps`. `fuel`: `lb`, `kg`. `auto` uses the aircraft's own units: km/h and meters in Soviet and Russian aircraft and the German WWII fighters, mph in the P-51, P-47, Spitfire and Mosquito, knots and feet in the rest. |

### Controllers

Each controller is one entry with its own axes:

```jsonc
"controllers": [
  { "name": "VPforce Rhino FFB Joystick", "guid": "2C384580-DFC6-11F1-8001-444553540000", "usb": "FFFF:2055",
    "axes": { "roll": "JOY_X", "pitch": "JOY_Y" } },
  { "name": "S-TECS MODERN THROTTLE STANDARD", "guid": "FA34DCB0-E006-11F1-8008-444553540000", "usb": "231D:012D",
    "axes": { "throttle": "JOY_Y", "throttle2": "JOY_X" } },
  { "name": "WINCTRL Orion Combat Rudder Pedals Metal", "guid": "FA34DCB0-E006-11F1-8007-444553540000", "usb": "4098:BEF0",
    "axes": { "rudder": "JOY_RZ", "brakeLeft": "JOY_RY", "brakeRight": "JOY_RX" } }
],
```

- `name` is only for you to read. It is never shown on the ICP.
- `guid` is the controller's DirectInput instance id, the same one DCS uses in its input file names. **Show controllers** gives you the whole line, so you never type it.
- `usb` is the controller's USB id. Windows sometimes gives a controller a new guid (another USB port or hub, a Windows reinstall). Then ICP Info uses the only connected controller with the same USB id, and **Show controllers** tells you the new guid to write.
- `axes` says what each axis shows, as `"indicator": "axis"`:
  - Indicators: `roll`, `pitch`, `rudder`, `throttle`, `throttle2`, `throttle3`, `throttle4`, `collective`, `brakeLeft`, `brakeRight`.
  - Axes, with DCS names: `JOY_X`, `JOY_Y`, `JOY_Z`, `JOY_RX`, `JOY_RY`, `JOY_RZ`, `JOY_SLIDER1`, `JOY_SLIDER2`.
  - A minus in front inverts an axis: `"throttle": "-JOY_Z"`.
  - Each indicator can be on one axis only. An indicator without an axis stays empty. Without `collective` there is no collective bar.
  - `throttle2` to `throttle4` are more engines. They share the throttle bar, left to right.

To find which axis a control is: hold it at one end, choose **Show controllers** again, and see which value under "Axes now" went to 0% or 100%.

Controllers are optional for DCS. In an aircraft the drawing comes from DCS, and your controllers only fill in what the aircraft does not publish (the toe brakes of the Flaming Cliffs aircraft, for example), teach ICP Info the reversed axes of some modules, and draw the F-4E's second marker.

## Command line

Without arguments `IcpInfo.exe` runs in the tray. The options are mostly for testing:

| Command | What it does |
|---|---|
| `IcpInfo.exe --dev` | The tray app with developer tools: a **Discover cockpit controls (this flight)** item in the menu, extra lines in the log, and diagnostic dumps in `Saved Games\DCS\Logs`. Without `--dev` none of this is written. |
| `IcpInfo.exe --list` | The **Show controllers** report, to the console. |
| `IcpInfo.exe --install-dcs` | The same as **Install DCS export**. |
| `IcpInfo.exe --remove-dcs` | The same as **Remove DCS export**. |
| `IcpInfo.exe --test 60` | Draws for 60 seconds without the tray icon, with the log in the console. Ctrl+C stops it. Add `--dev` for the diagnostics, and `--discover` to discover cockpit controls during it. |
| `IcpInfo.exe --snapshot frame.pbm` | One frame of your controllers, as a PBM image. |
| `IcpInfo.exe --samples <folder>` | The frames of the pictures in this page, as PBM images (`tools/render-samples.py` turns them into PNG). |

**Discover cockpit controls** is how a new aircraft gets a profile: start ICP Info with `--dev`, tick the item, fly, and move every control to both ends, one at a time. When the flight ends, `IcpInfo.log` lists which cockpit animations followed each of your controllers, and the ones that moved without following any.

## Files it writes

Next to `IcpInfo.exe`:

| File | What it is |
|---|---|
| `IcpInfo.jsonc` | Your settings. |
| `IcpInfo.log` | The log. It starts new at every start and stops growing at 256 KB. |
| `IcpInfo.learned.json` | The reversed axes learned per aircraft. Managed by ICP Info. |
| `controllers.txt` | The last **Show controllers** report. |

In `Saved Games\DCS`, only after **Install DCS export**:

| File | What it is |
|---|---|
| `Scripts\IcpInfo\IcpInfoExport.lua` | The export script. |
| One line in `Scripts\Export.lua` | Loads the export script. |
| `Scripts\Export.lua.bak-icpinfo-<date>` | Backups made before each change to `Export.lua`. |
| `Logs\IcpInfo-cockpit-params-<aircraft>.txt`, `Logs\IcpInfo-ded-<aircraft>.txt`, `Logs\IcpInfo-ufc-<aircraft>.txt` | Diagnostic dumps, only with `--dev`. |

ICP Info writes nothing else: no registry keys, no services, no scheduled tasks, no startup entries, no updates.

## Troubleshooting

**The tray says "ICP not found".** Check that the ICP is plugged in. If it is, open **Show controllers**: the ICP is listed there with its USB id. If that id is not `4098:BF06`, write it in `icpUsb` and save.

**The screen is blank in the F-16C.** SimAppPro is running, so ICP Info leaves the DED to it. Close SimAppPro (also from its tray icon) and ICP Info takes over within a few seconds.

**"WAITING FOR THE DED" in the F-16C, or `rEAdY` on the UFC in the F/A-18C.** The export script DCS loaded is older than ICP Info. Restart the mission. If the UFC stays blank, check the tray menu: without a `UFC: ...` line ICP Info did not find it (see `ufcUsb`), and `Left to SimAppPro` means SimAppPro is running. The UFC's display brightness is the one saved in the UFC by SimAppPro: if it was set to zero there, the segments stay dark.

**The PTO 2 lamps stay dark in the F/A-18C (or in the other aircraft above).** Restart the mission first (an older export script does not send the lamps). Then check the tray menu: without a `PTO2: ...` line ICP Info did not find it (see `pto2Usb`), and `Left to SimAppPro` means SimAppPro is running. The lamp brightness is the one saved in the PTO 2 by SimAppPro: if it was set to zero there, no lamp lights.

**Nothing from DCS.** Check that **DCS telemetry** shows "DCS export installed", then start a new mission. The ports 42090 and 42091 on 127.0.0.1 must be free.

**An axis moves the wrong way.** In the controllers mode, put a minus in front of the axis in the settings. In telemetry, fly a little: ICP Info learns reversed generic values by itself after some stick movement (your controllers must be set up for that).

**Slight ghosting on the DED.** That is the display itself. A lower `telemetry.textRate` makes the text easier to read.

**Reporting a problem.** Please open an [issue](https://github.com/paladin2005/winctrl-icp-info/issues) and attach `IcpInfo.log` (next to the exe; its first line is the version). For an aircraft that looks wrong, or one that is not in the tested list, follow the steps in [Aircraft not tested yet](#aircraft-not-tested-yet).

## Building from source

You need the [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0). No Visual Studio needed.

```
dotnet build IcpInfo.slnx
tests/IcpInfo.Tests/bin/Debug/net10.0-windows/win-x64/IcpInfo.Tests.exe
dotnet publish src/IcpInfo -c Release -o dist
```

`dist\IcpInfo.exe` is a single file of about 1.3 MB. From the source you can also run `dotnet run --project src/IcpInfo -- --test 60`.

The app icon comes from `tools/make-icon.py` and the pictures in this page from `tools/render-samples.py` (both Python with Pillow).

## How it works

- **The ICP.** The DED is a 200 x 65 monochrome bitmap. ICP Info finds the ICP through Windows Raw Input and writes HID output reports straight to it: a full frame is 28 reports and takes about 28 ms. Frames are drawn in a 1,625 byte buffer and only sent when something changed. The protocol and the DED font come from DedSharp.
- **Controllers.** DirectInput, polled at the refresh rate, with the same axis names DCS uses.
- **DCS.** The export script sends a small text packet every 50 ms to ICP Info on 127.0.0.1. ICP Info tells the script which cockpit animations and cockpit values to read for the current aircraft, so the aircraft profiles live in the app and fixing one never needs a DCS file changed.
- **The F-16C DED.** The script reads the DED text from DCS (`list_indication`) and places every field with the layout it builds from the F-16C module's own DED page scripts in your DCS folder.
- **The PTO 2 lamps.** ICP Info tells the script which cockpit lamp animations to read and turns each into an on or off for its PTO 2 lamp, writing only the lamps that changed. Like the UFC writes, these change only what the lamps show, nothing is saved in the panel.
- **The UFC.** In the F/A-18C the script reads the UFC's fields from DCS (`list_indication`, field by field); in the AH-64D ICP Info shows the fuel from the flight values. ICP Info turns each character into the segments of its window and writes only the parts of the display that changed, in small HID reports. The writes only change what the display shows: nothing is saved in the UFC. The segment map comes from dcs-signal-converter.
- **No UI framework.** Plain Win32 through P/Invoke for the tray icon and menu, which keeps the app small and light.

## License and credits

ICP Info is free software under the [MIT License](LICENSE): use it, change it and share it as you like.

- The ICP display protocol and the DED font come from [DedSharp](https://github.com/broosa/DedSharp) by Byron Roosa (MIT).
- The first AH-64D UFC page followed the idea of [Universal UFC](https://github.com/llamaXc/winwing-ufc-addon) by Wostg and ANDR0ID.
- The UFC and PTO 2 protocols and the UFC segment map come from [dcs-signal-converter](https://github.com/cbass2404/dcs-signal-converter) by Cory Bass (MIT).
- Controller input uses [Vortice.Windows](https://github.com/amerkoleci/Vortice.Windows) by Amer Koleci (MIT).

Their license texts are in [THIRD-PARTY-NOTICES.md](THIRD-PARTY-NOTICES.md).

WinWing, WINCTRL and ViperAce are trademarks of their owners. DCS World is a trademark of Eagle Dynamics. Falcon BMS is made by Benchmark Sims. ICP Info is not affiliated with any of them.
