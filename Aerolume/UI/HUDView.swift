import SwiftUI

struct HUDView: View {
    @ObservedObject var sim: SimController
    @State private var showMenu = false

    var body: some View {
        let t = sim.telemetry
        ZStack {
            VStack(spacing: 0) {
                TopStrip(t: t, sim: sim)
                Spacer()
                HStack(alignment: .bottom) {
                    ThrottleLever(value: $sim.throttle, spool: t.thrust)
                    Spacer()
                    AttitudeIndicator(pitch: t.pitchDeg, roll: t.rollDeg)
                        .frame(width: 118, height: 118)
                        .padding(.bottom, 6)
                    Spacer()
                    if sim.controlMode == .stick { TouchStick(sim: sim).frame(width: 170, height: 170) }
                    RightPanel(sim: sim, showMenu: $showMenu)
                }
            }
            .padding(.horizontal, 14)
            .padding(.vertical, 8)

            if let msg = sim.touchdownMessage {
                Text(msg).font(.headline.monospacedDigit()).padding(.horizontal, 16).padding(.vertical, 8)
                    .background(.ultraThinMaterial, in: Capsule()).transition(.opacity)
                    .frame(maxHeight: .infinity, alignment: .top).padding(.top, 70)
            }
            if t.crashed { CrashOverlay(reason: t.crashReason, sim: sim) }
            if showMenu { MenuSheet(sim: sim, show: $showMenu) }
        }
        .animation(.easeInOut(duration: 0.25), value: sim.touchdownMessage)
    }
}

// MARK: - Top data strip

private struct TopStrip: View {
    let t: Telemetry
    @ObservedObject var sim: SimController

    var body: some View {
        HStack(spacing: 18) {
            Readout(label: "IAS", value: "\(Int(t.iasKt.rounded()))", unit: "kt", warn: t.overspeed)
            Readout(label: "GS", value: "\(Int(t.groundSpeedKt.rounded()))", unit: "kt")
            Readout(label: "ALT", value: "\(Int((t.altitudeFt / 10).rounded()) * 10)", unit: "ft")
            Readout(label: "V/S", value: String(format: "%+d", Int((t.verticalSpeedFpm / 10).rounded()) * 10), unit: "fpm")
            Readout(label: "HDG", value: String(format: "%03d", Int(t.headingDeg.rounded()) % 360), unit: "°")
            if t.radarAltitudeFt < 2500 && !t.onGround {
                Readout(label: "RA", value: "\(Int(t.radarAltitudeFt.rounded()))", unit: "ft")
            }
            Spacer()
            HStack(spacing: 6) {
                if t.stalling { Badge(text: "STALL", color: .red) }
                if t.overspeed { Badge(text: "OVERSPEED", color: .red) }
                if sim.parkingBrake { Badge(text: "PARK BRK", color: .orange) }
                if sim.spoilers { Badge(text: "SPOILERS", color: .yellow) }
            }
        }
        .padding(.horizontal, 14).padding(.vertical, 8)
        .background(.black.opacity(0.35), in: RoundedRectangle(cornerRadius: 12))
    }
}

private struct Readout: View {
    let label: String, value: String, unit: String
    var warn = false
    var body: some View {
        VStack(alignment: .leading, spacing: 0) {
            Text(label).font(.caption2.weight(.semibold)).foregroundStyle(.secondary)
            HStack(alignment: .firstTextBaseline, spacing: 2) {
                Text(value).font(.system(size: 20, weight: .semibold, design: .monospaced)).foregroundStyle(warn ? .red : .white)
                Text(unit).font(.caption2).foregroundStyle(.secondary)
            }
        }
    }
}

private struct Badge: View {
    let text: String, color: Color
    var body: some View {
        Text(text).font(.caption.weight(.bold)).padding(.horizontal, 8).padding(.vertical, 4)
            .background(color.opacity(0.85), in: Capsule()).foregroundStyle(.black)
    }
}

// MARK: - Throttle

private struct ThrottleLever: View {
    @Binding var value: Float
    let spool: Float

    var body: some View {
        GeometryReader { geo in
            let h = geo.size.height
            ZStack(alignment: .bottom) {
                RoundedRectangle(cornerRadius: 14).fill(.black.opacity(0.35))
                RoundedRectangle(cornerRadius: 14).fill(Color.cyan.opacity(0.25)).frame(height: h * CGFloat(spool))
                RoundedRectangle(cornerRadius: 8).fill(.white).frame(width: 54, height: 22)
                    .offset(y: -CGFloat(value) * (h - 22))
                VStack {
                    Text("\(Int(value * 100))%").font(.caption.monospacedDigit().weight(.bold))
                    Spacer()
                    Text("THR").font(.caption2.weight(.bold)).foregroundStyle(.secondary)
                }.padding(.vertical, 8)
            }
            .contentShape(Rectangle())
            .gesture(DragGesture(minimumDistance: 0).onChanged { g in
                value = clampf(Float(1 - (g.location.y - 11) / (h - 22)), 0, 1)
            })
        }
        .frame(width: 64, height: 230)
    }
}

// MARK: - Attitude indicator

private struct AttitudeIndicator: View {
    let pitch: Float, roll: Float
    var body: some View {
        Canvas { ctx, size in
            let r = min(size.width, size.height) / 2
            let c = CGPoint(x: size.width / 2, y: size.height / 2)
            ctx.clip(to: Path(ellipseIn: CGRect(x: 0, y: 0, width: size.width, height: size.height)))
            var horizon = ctx
            horizon.translateBy(x: c.x, y: c.y)
            horizon.rotate(by: .degrees(Double(-roll)))
            let pxPerDeg = r / 25
            horizon.translateBy(x: 0, y: CGFloat(pitch) * pxPerDeg)
            horizon.fill(Path(CGRect(x: -3 * r, y: -3 * r, width: 6 * r, height: 3 * r)), with: .color(Color(red: 0.2, green: 0.5, blue: 0.85)))
            horizon.fill(Path(CGRect(x: -3 * r, y: 0, width: 6 * r, height: 3 * r)), with: .color(Color(red: 0.5, green: 0.33, blue: 0.18)))
            horizon.stroke(Path { p in p.move(to: CGPoint(x: -3 * r, y: 0)); p.addLine(to: CGPoint(x: 3 * r, y: 0)) }, with: .color(.white), lineWidth: 1.5)
            for d in stride(from: -20, through: 20, by: 5) where d != 0 {
                let y = -CGFloat(d) * pxPerDeg, w: CGFloat = d % 10 == 0 ? r * 0.45 : r * 0.22
                horizon.stroke(Path { p in p.move(to: CGPoint(x: -w / 2, y: y)); p.addLine(to: CGPoint(x: w / 2, y: y)) }, with: .color(.white), lineWidth: 1)
            }
            // Aircraft symbol
            let sym = Path { p in
                p.move(to: CGPoint(x: c.x - r * 0.55, y: c.y)); p.addLine(to: CGPoint(x: c.x - r * 0.18, y: c.y))
                p.addLine(to: CGPoint(x: c.x - r * 0.1, y: c.y + r * 0.08))
                p.move(to: CGPoint(x: c.x + r * 0.55, y: c.y)); p.addLine(to: CGPoint(x: c.x + r * 0.18, y: c.y))
                p.addLine(to: CGPoint(x: c.x + r * 0.1, y: c.y + r * 0.08))
            }
            ctx.stroke(sym, with: .color(.yellow), lineWidth: 3)
            ctx.fill(Path(ellipseIn: CGRect(x: c.x - 3, y: c.y - 3, width: 6, height: 6)), with: .color(.yellow))
        }
        .overlay(Circle().stroke(.white.opacity(0.6), lineWidth: 2))
        .shadow(radius: 4)
    }
}

// MARK: - Touch stick

private struct TouchStick: View {
    @ObservedObject var sim: SimController
    @State private var knob = CGSize.zero

    var body: some View {
        GeometryReader { geo in
            let r = min(geo.size.width, geo.size.height) / 2
            ZStack {
                Circle().fill(.black.opacity(0.3)).overlay(Circle().stroke(.white.opacity(0.4)))
                Circle().fill(.white.opacity(0.85)).frame(width: r * 0.6, height: r * 0.6).offset(knob)
            }
            .contentShape(Circle())
            .gesture(DragGesture(minimumDistance: 0)
                .onChanged { g in
                    var d = CGSize(width: g.location.x - r, height: g.location.y - r)
                    let len = (d.width * d.width + d.height * d.height).squareRoot()
                    if len > r * 0.8 { d.width *= r * 0.8 / len; d.height *= r * 0.8 / len }
                    knob = d
                    // Down on the stick = pull = nose up.
                    sim.setStick(pitch: Float(d.height / (r * 0.8)), roll: Float(d.width / (r * 0.8)))
                }
                .onEnded { _ in knob = .zero; sim.setStick(pitch: 0, roll: 0) })
        }
    }
}

// MARK: - Right-hand controls

private struct RightPanel: View {
    @ObservedObject var sim: SimController
    @Binding var showMenu: Bool
    @State private var braking = false

    var body: some View {
        VStack(spacing: 8) {
            HStack(spacing: 8) {
                PanelButton(title: "CAM", subtitle: sim.cameraMode.rawValue) { sim.cameraMode = sim.cameraMode.next }
                PanelButton(title: "MENU", subtitle: "") { showMenu = true }
            }
            HStack(spacing: 8) {
                PanelButton(title: "FLAPS −", subtitle: sim.flapLabel) { sim.flaps(-1) }
                PanelButton(title: "FLAPS +", subtitle: sim.flapLabel) { sim.flaps(1) }
            }
            HStack(spacing: 8) {
                PanelButton(title: "GEAR", subtitle: sim.gearDown ? "DOWN" : "UP", active: sim.gearDown) { sim.toggleGear() }
                PanelButton(title: "SPLR", subtitle: sim.spoilers ? "ARMED" : "RET", active: sim.spoilers) { sim.toggleSpoilers() }
            }
            HStack(spacing: 8) {
                PanelButton(title: "LIGHTS", subtitle: sim.landingLights ? "ON" : "OFF", active: sim.landingLights) { sim.landingLights.toggle() }
                PanelButton(title: "P.BRK", subtitle: sim.parkingBrake ? "SET" : "OFF", active: sim.parkingBrake) { sim.toggleParkingBrake() }
            }
            Text("BRAKES")
                .font(.caption.weight(.bold))
                .frame(width: 168, height: 44)
                .background(braking ? Color.orange : Color.black.opacity(0.35), in: RoundedRectangle(cornerRadius: 10))
                .gesture(DragGesture(minimumDistance: 0)
                    .onChanged { _ in if !braking { braking = true; sim.setBrakes(true) } }
                    .onEnded { _ in braking = false; sim.setBrakes(false) })
        }
    }
}

private struct PanelButton: View {
    let title: String, subtitle: String
    var active = false
    let action: () -> Void
    var body: some View {
        Button(action: action) {
            VStack(spacing: 1) {
                Text(title).font(.caption.weight(.bold))
                if !subtitle.isEmpty { Text(subtitle).font(.caption2.monospacedDigit()).foregroundStyle(active ? .green : .secondary) }
            }
            .frame(width: 80, height: 44)
            .background(.black.opacity(0.35), in: RoundedRectangle(cornerRadius: 10))
        }
        .buttonStyle(.plain)
    }
}

// MARK: - Overlays

private struct CrashOverlay: View {
    let reason: String
    @ObservedObject var sim: SimController
    var body: some View {
        VStack(spacing: 14) {
            Text("CRASHED").font(.largeTitle.weight(.heavy)).foregroundStyle(.red)
            Text(reason).font(.headline)
            HStack {
                Button("Restart on runway") { sim.resetOnRunway() }.buttonStyle(.borderedProminent)
                Button("Restart on approach") { sim.resetOnApproach() }.buttonStyle(.bordered)
            }
        }
        .padding(28)
        .background(.ultraThinMaterial, in: RoundedRectangle(cornerRadius: 20))
    }
}

private struct MenuSheet: View {
    @ObservedObject var sim: SimController
    @Binding var show: Bool
    var body: some View {
        ZStack {
            Color.black.opacity(0.4).ignoresSafeArea().onTapGesture { show = false }
            VStack(alignment: .leading, spacing: 14) {
                Text("Aerolume").font(.title2.weight(.bold))
                HStack {
                    Button("Start on runway 36") { sim.resetOnRunway(); show = false }.buttonStyle(.borderedProminent)
                    Button("4 nm final, runway 36") { sim.resetOnApproach(); show = false }.buttonStyle(.bordered)
                }
                Picker("Controls", selection: $sim.controlMode) {
                    ForEach(ControlMode.allCases, id: \.self) { Text($0.rawValue).tag($0) }
                }.pickerStyle(.segmented)
                Toggle("Invert pitch", isOn: $sim.invertPitch)
                Button("Re-centre tilt (hold the phone how you like, then tap)") { sim.recalibrate?() }
                Text("Fly-by-wire: tilt sets a pitch/roll rate; centred holds attitude. On the ground, tilt left/right steers.")
                    .font(.footnote).foregroundStyle(.secondary)
                Button("Close") { show = false }.frame(maxWidth: .infinity, alignment: .trailing)
            }
            .padding(24)
            .frame(maxWidth: 520)
            .background(.regularMaterial, in: RoundedRectangle(cornerRadius: 20))
        }
    }
}
