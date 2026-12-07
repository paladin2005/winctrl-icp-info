# Changelog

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
