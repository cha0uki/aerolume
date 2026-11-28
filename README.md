# Aerolume

An original iOS flight simulator (SwiftUI + SceneKit), built from scratch.

**Milestone 1:** an original twinjet (AL-220) at a procedural airport with runway 36/18. It includes:
- **Flight model:** 6-degrees-of-freedom physics, fly-by-wire controls, spring-damper landing gear, and crash and landing detection.
- **Controls:** tilt or touch stick.
- **Cameras:** chase, cockpit, orbit and tower.
- **Lighting:** landing lights that actually light the ground.

## Building without a Mac with Xcode
Every push to `main` runs GitHub Actions on a macOS machine. It:
1. runs the headless flight-model checks (`Tools/FlightTest`),
2. generates the Xcode project from `project.yml` (XcodeGen),
3. builds an **unsigned** `Aerolume-unsigned.ipa`.

To install it: open the run on the Actions tab and download the `Aerolume-unsigned-ipa` artifact (a `.zip` containing the `.ipa`). Then install it with Sideloadly, which signs it with your Apple ID.

## Local checks on any Mac (Command Line Tools only)
```bash
cd Tools/FlightTest && swiftc -O ../../Aerolume/Sim/*.swift main.swift -o flighttest && ./flighttest
cd Tools/Snapshot && swiftc -O ../../Aerolume/Sim/*.swift ../../Aerolume/Scene/*.swift main.swift -o snapshot && ./snapshot /tmp
```

## Layout
- `Aerolume/Sim`: flight model, atmosphere, terrain (pure Swift + simd)
- `Aerolume/Scene`: SceneKit world, aircraft model, cameras and render loop
- `Aerolume/Input`: tilt steering (CoreMotion)
- `Aerolume/UI`: SwiftUI app, HUD and controls

Coordinates: x = east, y = up, z = south; the body frame has −z as the nose.
