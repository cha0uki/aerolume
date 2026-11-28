# Aerolume

**Licence: GPL-3.0-or-later** (see `LICENSE` and `CREDITS.md`). The 737 displays are ported from xpopengc (GPL).

An original flight simulator for iOS, built from scratch in **C# on .NET for iOS** with its **own Metal renderer**.

## What's in it

**Aircraft: the AL-220, an original twin-jet design**
- Lofted fuselage, cambered swept wings with winglets, nacelles and landing gear.
- A procedural livery with windows and doors.

**Flight model**
- 6-degrees-of-freedom physics.
- Two control laws: Direct (with light auto-trim) and Assisted (fly-by-wire attitude hold).
- Spring-damper gear with tyre friction.
- Touchdown rating and crash detection.

**737 flight deck**
- Live PFD, navigation display, upper EICAS and standby instrument, all ported from xpopengc:
  - The PFD shows the FMA, flight director, and EFIS baro and minimums.
  - The ND has APP, VOR, MAP and PLAN modes and 5–640 nm ranges, plus WPT, STA and ARPT overlays.
  - It draws the magenta route, with the active waypoint, ETA and distance.
- FMS with fictional fixes and a VOR around Aerolume Intl:
  - Four routes, selected from MENU → Flight plan.
  - DIRECT TO, waypoint sequencing with turn anticipation, and LNAV.
- Autopilot and autothrottle:
  - CMD A and CMD B, plus CWS.
  - Lateral: HDG SEL, with HDG HOLD as the default when engaging.
  - Vertical: LVL CHG, V/S, ALT HOLD and ALT ACQ.
  - Thrust: A/T ARM, SPEED and N1.
- An imported flight deck becomes clickable. Its controls are located on the panel textures:
  - **Tap:** press buttons and flip switches.
  - **Turn knobs:** tap the left or right half, or drag.
  - **Levers:** drag the thrust levers; tap the flap lever, speedbrake and gear lever.
- **Fully working controls:** MCP, EFIS, gear, autobrake (RTO and 1–MAX), flaps, speedbrake, parking brake, stab trim and exterior lights.
- **Other overhead switches:** they keep their position and say they're not simulated yet.

**World**
- Procedural terrain with mountains, plus a town and forests.
- Airport with runway 36/18 and geometric markings: piano keys, numbers, touchdown zone and aiming points.
- Taxiways, apron, terminal, tower and hangars.
- Full airport lighting: edge, threshold and end lights, approach lights, a working PAPI, taxiway lights and apron floods.

**Renderer**
- Procedural sky with sun and stars, plus distance and height fog.
- A sun shadow map.
- Up to 8 **real spot lights**: landing, taxi and apron floodlights actually light the ground and the aircraft.
- Additive light glows and ACES tone mapping.
- Day, dusk and night.

**Controls**
- Tilt (calibrated) or virtual joystick.
- Info bar along the bottom.
- Throttle and trim levers.
- Gear, spoilers, flaps, brakes and parking brake.
- Four cameras (chase, cockpit, orbit, tower) with drag and pinch.

## Layout
- `src/Aerolume.Core`: platform-independent simulation, world layout, mesh and texture generation.
- `src/Aerolume.iOS`: app, Metal renderer, UIKit HUD, tilt input.
- `tests/Aerolume.Core.Tests`: headless physics and mesh checks.

## Building (no local Xcode needed)
Each push to `main` runs GitHub Actions:
1. Core tests run on Linux.
2. Shaders are compiled with Xcode's Metal compiler.
3. An **unsigned IPA** is built: the `Aerolume-unsigned-ipa` artifact. Install it with Sideloadly.
4. The app runs in an iPhone simulator, and the screenshots are uploaded as the `simulator-screenshots` artifact.

Coordinates: x = east, y = up, z = south. The body frame has −z as the nose.
