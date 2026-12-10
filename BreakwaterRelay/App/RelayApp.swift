import SwiftUI

@main
struct RelayApp: App {
    @Environment(\.scenePhase) private var phase
    @StateObject private var session: PlaySession

    init() {
        let arguments = ProcessInfo.processInfo.arguments
        let inside = arguments.contains("--workshop-smoke")
        let crew = arguments.contains("--crew-smoke")
        _session = StateObject(wrappedValue: PlaySession(smoke: inside || crew || arguments.contains("--scene-smoke"),
                                                       indoorSmoke: inside, crewSmoke: crew))
    }

    var body: some Scene {
        WindowGroup {
            HarborScreen(session: session)
                .preferredColorScheme(.dark)
                .statusBarHidden(true)
                .onAppear { session.setApplicationActive(phase == .active) }
                .onChange(of: phase) { value in
                    session.setApplicationActive(value == .active)
                    if value != .active {
                        session.motion = .zero
                        session.save()
                    }
                }
        }
    }
}

private let mint = Color(red: 0.54, green: 0.96, blue: 0.80)
private let gold = Color(red: 1.0, green: 0.76, blue: 0.43)
private let ink = Color(red: 0.055, green: 0.095, blue: 0.132)

struct HarborScreen: View {
    @ObservedObject var session: PlaySession
    @State private var dragOffset: CGSize = .zero

    var body: some View {
        ZStack {
            HarborView(session: session)
                .ignoresSafeArea()
                .accessibilityHidden(true)
            if let panel = session.panel {
                menu(for: panel)
            } else {
                playHUD
            }
        }
        .background(ink.ignoresSafeArea())
    }

    private var playHUD: some View {
        ZStack {
            GeometryReader { geometry in
                Rectangle().fill(.clear).contentShape(Rectangle())
                    .gesture(
                        DragGesture(minimumDistance: 0)
                            .onChanged { value in
                                let x = value.translation.width - dragOffset.width
                                let y = value.translation.height - dragOffset.height
                                dragOffset = value.translation
                                session.turn(x: Float(x) * 0.008, y: Float(y) * 0.008)
                            }
                            .onEnded { _ in dragOffset = .zero }
                    )
                    .accessibilityHidden(true)
                    .frame(width: geometry.size.width / 2)
                    .frame(maxWidth: .infinity, alignment: .trailing)
            }
            Circle().fill(.white.opacity(0.68)).frame(width: 4, height: 4)
                .allowsHitTesting(false)
                .accessibilityHidden(true)
            VStack {
                HStack(alignment: .top) {
                    VStack(alignment: .leading, spacing: 4) {
                        label("SHIFT \(session.campaign.day)  /  HARBOR DISTRICT")
                            .foregroundStyle(mint)
                        Text(session.campaign.contract?.title ?? "The harbor is open")
                            .font(.system(.headline, design: .rounded))
                        if let contract = session.campaign.contract {
                            Text("\(session.campaign.products[contract.product, default: 0])/\(contract.quantity) \(contract.product.name)  ·  \(contract.site.name)")
                                .font(.caption).foregroundStyle(.white.opacity(0.75))
                        }
                    }
                    .padding(.horizontal, 12).padding(.vertical, 9)
                    .background(ink.opacity(0.84), in: RoundedRectangle(cornerRadius: 12))
                    .allowsHitTesting(false)
                    Spacer()
                    HStack(spacing: 7) {
                        Text("\(session.campaign.cash) CR")
                            .font(.system(.subheadline, design: .monospaced).weight(.bold))
                            .foregroundStyle(gold)
                            .padding(9)
                            .background(ink.opacity(0.84), in: RoundedRectangle(cornerRadius: 10))
                            .allowsHitTesting(false)
                        hudButton("map", "District map") { session.show(.map) }
                        hudButton("list.bullet.rectangle", "Logbook") { session.show(.log) }
                        hudButton("pause.fill", "Pause") { session.show(.pause) }
                    }
                }
                Spacer()
                if session.captionsEnabled, let line = session.radioLine {
                    VStack(alignment: .leading, spacing: 4) {
                        Label(line.speaker, systemImage: "waveform").font(.caption.weight(.bold)).foregroundStyle(gold)
                        Text(line.text).font(.caption.weight(.medium)).lineLimit(3)
                    }
                    .padding(.horizontal, 12).padding(.vertical, 8)
                    .frame(maxWidth: 400, alignment: .leading)
                    .background(ink.opacity(0.92), in: RoundedRectangle(cornerRadius: 10))
                    .allowsHitTesting(false)
                }
                HStack(alignment: .bottom, spacing: 14) {
                    MovePad { session.motion = $0 }
                    Spacer()
                    VStack(alignment: .trailing, spacing: 8) {
                        if session.radioLine == nil || !session.captionsEnabled {
                            Text(session.campaign.stage == 0 ? session.currentInstruction : session.message)
                                .font(.caption.weight(.medium))
                                .lineLimit(2)
                                .padding(.horizontal, 11).padding(.vertical, 7)
                                .background(ink.opacity(0.83), in: RoundedRectangle(cornerRadius: 8))
                                .allowsHitTesting(false)
                        }
                        HStack(spacing: 7) {
                            hudButton(session.sprint ? "figure.walk" : "figure.run", session.sprint ? "Walk" : "Run") {
                                session.sprint.toggle()
                            }
                            if let nearby = session.nearby {
                                Button {
                                    session.interact()
                                } label: {
                                    Label(nearby.name, systemImage: session.controllerConnected ? "a.circle.fill" : "hand.tap.fill")
                                        .font(.subheadline.bold())
                                        .padding(.horizontal, 16).padding(.vertical, 12)
                                        .foregroundStyle(ink)
                                        .background(mint, in: Capsule())
                                }
                                .buttonStyle(.plain)
                                .accessibilityIdentifier("interact")
                            }
                        }
                    }
                    .frame(maxWidth: 255, alignment: .trailing)
                }
            }
            .padding(.horizontal, 7).padding(.top, 5).padding(.bottom, 10)
        }
    }

    private func hudButton(_ icon: String, _ title: String, action: @escaping () -> Void) -> some View {
        Button(action: action) {
            Image(systemName: icon)
                .font(.system(size: 15, weight: .semibold))
                .frame(width: 37, height: 37)
                .background(ink.opacity(0.84), in: RoundedRectangle(cornerRadius: 10))
        }
        .buttonStyle(.plain)
        .accessibilityLabel(title)
    }

    private func menu(for panel: Panel) -> some View {
        ZStack {
            LinearGradient(colors: [ink.opacity(0.97), ink.opacity(0.64), .black.opacity(0.35)],
                           startPoint: .leading, endPoint: .trailing)
                .ignoresSafeArea()
            GeometryReader { geometry in
                let titleLayout = panel == .title || panel == .ending
                let width = titleLayout ? min(480, geometry.size.width * 0.77) : min(650, geometry.size.width - 14)
                VStack(alignment: .leading, spacing: 10) {
                    HStack(alignment: .top) {
                        VStack(alignment: .leading, spacing: 3) {
                            label(kicker(for: panel)).foregroundStyle(mint)
                            Text(title(for: panel))
                                .font(titleLayout ? .system(size: 43, weight: .black, design: .rounded)
                                                  : .system(size: 29, weight: .bold, design: .rounded))
                                .lineLimit(1)
                                .minimumScaleFactor(0.65)
                        }
                        Spacer()
                        if panel != .title {
                            hudButton("xmark", "Close") { session.back() }
                        }
                    }
                    ScrollViewReader { proxy in
                        ScrollView {
                            VStack(alignment: .leading, spacing: 8) {
                                panelDetails(panel)
                                ForEach(Array(session.choices.enumerated()), id: \.element.id) { index, choice in
                                    row(choice, selected: session.controllerConnected && index == session.selection)
                                        .id(index)
                                }
                            }
                            .frame(maxWidth: .infinity, alignment: .leading)
                        }
                        .onChange(of: session.selection) { index in
                            if session.controllerConnected { proxy.scrollTo(index, anchor: .center) }
                        }
                    }
                    if session.controllerConnected {
                        label("D-PAD  SELECT     A  CONFIRM     B  BACK").foregroundStyle(.white.opacity(0.73))
                    }
                }
                .padding(titleLayout ? 14 : 12)
                .frame(width: width, height: geometry.size.height - 8, alignment: .topLeading)
                .background(ink.opacity(titleLayout ? 0.18 : 0.93), in: RoundedRectangle(cornerRadius: 15))
                .overlay {
                    if !titleLayout { RoundedRectangle(cornerRadius: 15).stroke(mint.opacity(0.18)) }
                }
                .frame(maxWidth: .infinity, maxHeight: .infinity, alignment: titleLayout ? .leading : .center)
            }
        }
    }

    private func row(_ choice: Choice, selected: Bool) -> some View {
        Button(action: choice.select) {
            HStack(spacing: 9) {
                Image(systemName: selected ? "arrowtriangle.right.fill" : "chevron.right")
                    .font(.caption2.bold()).foregroundStyle(mint)
                VStack(alignment: .leading, spacing: 3) {
                    Text(choice.title).font(.subheadline.weight(.semibold))
                    if !choice.detail.isEmpty {
                        Text(choice.detail).font(.caption).foregroundStyle(.white.opacity(0.72))
                    }
                }
                Spacer()
            }
            .padding(9)
            .frame(maxWidth: .infinity, alignment: .leading)
            .background(mint.opacity(selected ? 0.20 : 0.08), in: RoundedRectangle(cornerRadius: 8))
            .overlay(RoundedRectangle(cornerRadius: 8).stroke(mint.opacity(selected ? 0.85 : 0.14)))
        }
        .buttonStyle(.plain)
        .disabled(!choice.enabled)
        .opacity(choice.enabled ? 1 : 0.53)
        .accessibilityIdentifier(choice.id)
    }

    @ViewBuilder private func panelDetails(_ panel: Panel) -> some View {
        switch panel {
        case .title:
            Text("The coast went dark in one night. Take the workshop keys, keep your neighbors supplied through the next storm, and bring the ferry home.")
                .font(.callout).foregroundStyle(.white.opacity(0.80))
                .padding(.bottom, 4)
        case .ending:
            Text("The outer channel is lit. The ferry crews can see the coast, the clinic is open, and the neighborhood has a name for the signal: yours.")
                .font(.callout)
            Text("Shift \(session.campaign.day)  ·  \(session.campaign.reputation) reputation  ·  \(session.campaign.cash) credits")
                .font(.caption.monospaced()).foregroundStyle(mint)
        case .pause:
            Text("Your route and workshop are saved as you play.").font(.caption)
        case .controls:
            Text("Touch  ·  Drag the lower-left pad to move. Drag the right side to look. Tap a site name when you’re close.")
                .font(.callout)
            Text("Controller  ·  Left stick moves, right stick looks, and left shoulder runs. A interacts, B goes back, X opens the log, and Y opens the map. The D-pad selects actions.")
                .font(.callout)
            HStack {
                Text("Look speed").font(.callout)
                Slider(value: Binding(get: { session.lookSensitivity }, set: { session.setSensitivity($0) }),
                       in: 0.65...1.65)
                    .tint(mint)
                    .accessibilityLabel("Look speed")
            }
            Text(session.controllerConnected ? "Controller connected." : "Pair a supported controller in iPhone Settings.")
                .font(.caption).foregroundStyle(mint)
        case .log:
            if let contract = session.campaign.contract {
                label(contract.chapter.uppercased()).foregroundStyle(gold)
                Text(contract.title).font(.headline)
                Text(contract.description).font(.callout)
                Text("Destination: \(contract.site.name)  ·  Cargo: \(contract.quantity) × \(contract.product.name)")
                    .font(.caption).foregroundStyle(mint)
                Text(session.currentInstruction).font(.caption).foregroundStyle(.white.opacity(0.83))
            } else {
                Text("The main campaign is complete. Visit contacts for extra orders each shift.")
                    .font(.callout)
            }
            Divider().overlay(mint.opacity(0.3))
            label("CARGO  \(session.campaign.cargoCount)/\(Campaign.carryLimit)")
            let cargo = Supply.allCases.map { "\($0.name) \(session.campaign.supplies[$0, default: 0])" }
                + Product.allCases.map { "\($0.name) \(session.campaign.products[$0, default: 0])" }
            Text(cargo.joined(separator: "  ·  ")).font(.callout)
            Text("Workbench \(session.campaign.work)/\(session.campaign.capacity) used  ·  \(session.campaign.reputation) reputation")
                .font(.caption).foregroundStyle(mint)
        case .site(.workshop):
            Text("Shift \(session.campaign.day)  ·  \(session.campaign.capacity - session.campaign.work) builds left  ·  \(session.campaign.cash) CR")
                .font(.caption.monospaced()).foregroundStyle(mint)
            if !session.message.isEmpty { Text(session.message).font(.caption) }
        case .site(.supply), .trade:
            if panel != .trade, let contract = session.campaign.contract, contract.site == .supply {
                Text(contract.description).font(.callout)
                Text("Requested: \(contract.quantity) × \(contract.product.name)")
                    .font(.caption).foregroundStyle(mint)
            }
            Text("\(session.campaign.cash) CR  ·  Bag \(session.campaign.cargoCount)/\(Campaign.carryLimit)")
                .font(.caption.monospaced()).foregroundStyle(mint)
            if !session.message.isEmpty { Text(session.message).font(.caption) }
        case let .site(site):
            if let contract = session.campaign.contract, contract.site == site {
                Text(contract.description).font(.callout)
                Text("Requested: \(contract.quantity) × \(contract.product.name)")
                    .font(.caption).foregroundStyle(mint)
            } else if session.choices.isEmpty {
                Text("No shipment is due here this shift. Check the logbook for your next stop.").font(.callout)
            }
            if !session.message.isEmpty { Text(session.message).font(.caption) }
        case .map:
            DistrictMap(session: session).frame(height: 173)
            Text("The green marker shows your story destination. You are the white marker.")
                .font(.caption).foregroundStyle(.white.opacity(0.76))
        case .reset:
            Text("Your current journey will be replaced.").font(.callout)
        }
    }

    private func label(_ value: String) -> some View {
        Text(value).font(.system(.caption2, design: .monospaced).weight(.semibold)).tracking(1.1)
    }

    private func title(for panel: Panel) -> String {
        switch panel {
        case .title: "Breakwater Relay"
        case .pause: "Shift paused"
        case .log: "Logbook"
        case .map: "District map"
        case .controls: "Settings"
        case .site(.workshop): "Relay Workshop"
        case let .site(site): site.name
        case .trade: "Trade surplus"
        case .ending: "The channel is open"
        case .reset: "Start over?"
        }
    }

    private func kicker(for panel: Panel) -> String {
        switch panel {
        case .title: "HARBOR OPERATIONS"
        case .ending: "CAMPAIGN COMPLETE"
        case let .site(site): site.resident.uppercased()
        default: "BREAKWATER RELAY"
        }
    }
}

private struct MovePad: View {
    let change: (CGVector) -> Void
    @State private var offset = CGSize.zero

    var body: some View {
        ZStack {
            Circle().fill(ink.opacity(0.66)).overlay(Circle().stroke(.white.opacity(0.24)))
            Image(systemName: "arrow.up.and.down.and.arrow.left.and.right")
                .font(.caption2).foregroundStyle(.white.opacity(0.5))
            Circle().fill(mint.opacity(0.64))
                .frame(width: 24, height: 24)
                .offset(offset)
        }
        .frame(width: 80, height: 80)
        .contentShape(Circle())
        .gesture(DragGesture(minimumDistance: 0)
            .onChanged { value in
                let x = value.location.x - 40
                let y = value.location.y - 40
                let scale = max(29, hypot(x, y))
                offset = CGSize(width: x / scale * 29, height: y / scale * 29)
                change(CGVector(dx: x / scale, dy: -y / scale))
            }
            .onEnded { _ in offset = .zero; change(.zero) }
        )
        .onDisappear { change(.zero) }
        .accessibilityLabel("Movement pad")
        .accessibilityHint("Drag to walk")
    }
}

private struct DistrictMap: View {
    let session: PlaySession

    var body: some View {
        GeometryReader { scene in
            let w = scene.size.width
            let h = scene.size.height
            ZStack {
                RoundedRectangle(cornerRadius: 9).fill(Color(red: 0.06, green: 0.12, blue: 0.16))
                Rectangle().fill(.white.opacity(0.08)).frame(width: w * 0.14, height: h * 0.92)
                Rectangle().fill(.white.opacity(0.08)).frame(width: w * 0.92, height: h * 0.13)
                ForEach(Site.allCases, id: \.self) { site in
                    let (x, z) = site.location
                    let isTarget = session.campaign.contract?.site == site
                    VStack(spacing: 3) {
                        Circle().fill(isTarget ? mint : gold).frame(width: 7, height: 7)
                        Text(site.name).font(.system(size: 9, weight: .semibold))
                            .lineLimit(1)
                            .foregroundStyle(.white.opacity(0.88))
                    }
                    .position(x: w * mapX(x), y: h * mapZ(z))
                }
                Circle().strokeBorder(ink, lineWidth: 2)
                    .background(Circle().fill(.white))
                    .frame(width: 11, height: 11)
                    .position(x: w * mapX(session.insideWorkshop ? Site.workshop.location.0 : session.x),
                              y: h * mapZ(session.insideWorkshop ? Site.workshop.location.1 : session.z))
            }
        }
        .accessibilityLabel("Map of the harbor district")
    }

    private func mapX(_ x: Float) -> CGFloat { CGFloat((x + 30) / 60) }
    private func mapZ(_ z: Float) -> CGFloat { CGFloat((z + 35) / 65) }
}
