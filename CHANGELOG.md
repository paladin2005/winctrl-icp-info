# Changelog

## 0.3.0-beta (2026-12-09)

New:

- **DCS on more than one screen** (setting `dcsDisplays`, off by default). ICP Info writes its own DCS monitor setup, "ICP Info", from the settings, and keeps the DCS window covering your game screen and cockpit screens (for example WinWing MFD screens). DCS saves a smaller window after a session with those screens off or in VR; ICP Info puts it back as soon as DCS closes, so SimAppPro's MFD setup is not needed anymore. One setup serves every aircraft: several display names can share a screen, so a centre MFD shows the F/A-18C AMPCD and the F-16C EHSI without changes between flights.
- Tray menu: a `DCS displays: ...` line, and a **DCS displays** submenu with **Fix now** and **Show displays** (your screens and a `dcsDisplays` block to copy). `--displays` prints the same report.
- **The map** (setting `dcsMap`, off by default). On a spare cockpit screen, for example a centre MFD, ICP Info draws a moving map in the aircraft that show nothing there: topographic or satellite, north up or heading up, with your aircraft as its own silhouette, a speed line and a trail, flight data in a corner, the airfields with their runway direction and beacon like on the F10 map, beacons, range rings, the nearest airfield, and your route where DCS gives it. A switch or three buttons choose the view (topographic, off, satellite) and two more the zoom. The map pictures come from OpenTopoMap and EOxCloudless and are kept on disk.
- `--screen-test` draws rulers on the cockpit screens to find the part you can see through the bezel.

Fixes:

- The `fuel` line of the telemetry text was wrong in the aircraft whose DCS fuel value is a share of the tank (it showed `1` in the A-10C). It now uses the same fuel reading as the UFC page of each aircraft, also without a UFC connected.

## 0.2.0-beta (2026-12-07)

New:

- **WinWing CarrierAce UFC** (the UFC + HUD set). In the DCS F/A-18C it shows the cockpit UFC: scratchpad, option windows and comm channels, without SimAppPro. In the F-16C it shows the fuel totalizer, and `SB` with the opening in percent while the speedbrake is open. In about 30 other modules it shows the fuel in option 1. While ICP Info waits, the scratchpad shows `rEAdY`.
- **WinWing CarrierAce PTO 2 lamps.** In the DCS F/A-18C they follow the cockpit like with SimAppPro (master caution, jettison stations, gear, flaps, hook, gear handle). In about 30 other modules they follow one rule: master caution (or the nearest warning light), flaps, gear handle, gear down lights and hook, with what each cockpit has.
- New settings `ufcUsb` and `pto2Usb`, and `UFC: ...` and `PTO2: ...` lines in the tray menu.
- New controls profiles for the ICP drawing: MiG-15bis FC, F-86F FC, MiG-21bis, Mosquito FB Mk VI, OH-58D Kiowa Warrior, SA342 Gazelle, Spitfire LF Mk IX, Su-25, Su-25T and Su-33.
- Afterburner notches for the MiG-29s, Su-27, J-11A and Su-33, and the Mosquito's WEP mark.
- Aircraft whose brake DCS does not publish (the MiG-29s and Su-25s brake with a lever on the stick) or that have skids (OH-58D, SA342, UH-1H) show no brakes instead of your own pedals.

Fixes:

- CH-47F: the stick's pitch and roll were reversed when no controllers were set up in the settings.

## 0.1.0-beta (2026-12-04)

First public beta: the controls indicator on the DED in any DCS aircraft, the cockpit DED in the DCS F-16C without SimAppPro, and your own controllers outside DCS.
