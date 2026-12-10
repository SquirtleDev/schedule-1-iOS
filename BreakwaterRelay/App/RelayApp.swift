import SwiftUI

@main
struct RelayApp: App {
    @Environment(\.scenePhase) private var phase
    @StateObject private var session: PlaySession

    init() {
        let arguments = ProcessInfo.processInfo.arguments
        let inside = arguments.contains("--workshop-smoke")
        let crew = arguments.contains("--crew-smoke")
        let phone = arguments.contains("--phone-smoke")
        #if targetEnvironment(simulator)
        let route = arguments.contains("--route-smoke")
        #else
        let route = false
        #endif
        _session = StateObject(wrappedValue: PlaySession(smoke: inside || crew || phone || route || arguments.contains("--scene-smoke"),
                                                       indoorSmoke: inside, crewSmoke: crew, phoneSmoke: phone, routeSmoke: route))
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
                        label("DAY \(session.campaign.day) · \(session.campaign.time) / BELLWETHER")
                            .foregroundStyle(mint)
                        Text(session.campaign.chapter).font(.system(.headline, design: .rounded))
                        Text("Bag \(session.campaign.bagTotal)/\(Pocket.bag.capacity)  ·  Heat \(session.campaign.heat)%")
                            .font(.caption).foregroundStyle(.white.opacity(0.75))
                    }
                    .padding(.horizontal, 12).padding(.vertical, 9)
                    .background(ink.opacity(0.84), in: RoundedRectangle(cornerRadius: 12))
                    .allowsHitTesting(false)
                    Spacer()
                    HStack(spacing: 7) {
                        Text("$\(session.campaign.cash)")
                            .font(.system(.subheadline, design: .monospaced).weight(.bold))
                            .foregroundStyle(gold)
                            .padding(9)
                            .background(ink.opacity(0.84), in: RoundedRectangle(cornerRadius: 10))
                            .allowsHitTesting(false)
                        hudButton("backpack", "Inventory") { session.show(.bag) }
                        hudButton(session.campaign.unread > 0 ? "phone.badge.waveform" : "phone", "Phone") { session.show(.phone) }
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
                    HStack(spacing: 4) {
                        ForEach(session.hotbar) { item in
                            Button { session.selectItem(item) } label: {
                                Image(systemName: item.icon).font(.caption).frame(width: 28, height: 29)
                                    .background(item == session.activeItem ? mint.opacity(0.55) : ink.opacity(0.87),
                                                in: RoundedRectangle(cornerRadius: 6))
                            }.buttonStyle(.plain).accessibilityLabel(item.name)
                        }
                    }
                    Spacer(minLength: 3)
                    VStack(alignment: .trailing, spacing: 8) {
                        if session.radioLine == nil || !session.captionsEnabled {
                            Text(session.driving ? (session.message.isEmpty ? "Left pad steers and accelerates. Release it to brake." : session.message) : session.currentInstruction)
                                .font(.caption.weight(.medium))
                                .lineLimit(2)
                                .padding(.horizontal, 11).padding(.vertical, 7)
                                .background(ink.opacity(0.83), in: RoundedRectangle(cornerRadius: 8))
                                .allowsHitTesting(false)
                        }
                        HStack(spacing: 7) {
                            if session.driving || session.nearVan {
                                hudButton("car.fill", session.driving ? "Park van" : "Enter van") { session.toggleVan() }
                                if !session.driving {
                                    hudButton("shippingbox", "Van cargo") { session.show(.storage(.trunk)) }
                                }
                            }
                            if !session.driving {
                            hudButton("arrow.up", "Jump") { session.jump() }
                            hudButton("arrow.down.to.line", session.crouched ? "Stand" : "Crouch") { session.crouched.toggle() }
                            hudButton(session.sprint ? "figure.walk" : "figure.run", session.sprint ? "Walk" : "Run") {
                                session.sprint.toggle()
                            }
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
                                if panel != .phone {
                                    ForEach(Array(session.choices.enumerated()), id: \.element.id) { index, choice in
                                        row(choice, selected: session.controllerConnected && index == session.selection)
                                            .id(index)
                                    }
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
            Text("A motel key. Twenty-six dollars. An offer from a stranger. Build your underground operation in Bellwether.")
                .font(.callout).foregroundStyle(.white.opacity(0.80)).padding(.bottom, 4)
        case .ending:
            Text("June pulled the annex door open at sunrise. Eight sales got you here. What you put on those shelves next is up to you.")
                .font(.callout)
        case .pause:
            Text("Manual saves and autosaves preserve your business and location.").font(.caption)
            statusLine()
        case .controls:
            Text("Drag the left pad to move and the right side to look. Tap nearby site names to interact.")
                .font(.callout)
            Text("Gamepad: sticks move and look, A interacts, B goes back, X opens the phone, Y opens the map. Left shoulder runs, right shoulder jumps, right trigger crouches.")
                .font(.caption)
            HStack {
                Text("Look speed").font(.callout)
                Slider(value: Binding(get: { session.lookSensitivity }, set: { session.setSensitivity($0) }),
                       in: 0.65...1.65).tint(mint).accessibilityLabel("Look speed")
                Text("Move speed").font(.callout)
                Slider(value: Binding(get: { session.movementSensitivity }, set: { session.setMovement($0) }),
                       in: 0.7...1.25).tint(mint).accessibilityLabel("Move speed")
            }
            HStack {
                volume("Ambience", value: Binding(get: { session.ambienceVolume }, set: { session.setVolumes(ambience: $0) }))
                volume("Effects", value: Binding(get: { session.effectsVolume }, set: { session.setVolumes(effects: $0) }))
                volume("Dialogue", value: Binding(get: { session.dialogueVolume }, set: { session.setVolumes(dialogue: $0) }))
            }
        case .log:
            Text(session.currentInstruction).font(.callout)
        case .phone:
            LazyVGrid(columns: Array(repeating: GridItem(.flexible(), spacing: 8), count: 4), spacing: 8) {
                ForEach(Array(session.choices.enumerated()), id: \.element.id) { index, option in
                    let icon = PhoneApp(rawValue: option.id)?.icon ?? (option.id == "map" ? "map" : "gearshape")
                    Button(action: option.select) {
                        VStack(spacing: 4) {
                            Image(systemName: icon).font(.title3)
                            Text(option.title).font(.caption.weight(.semibold))
                            if !option.detail.isEmpty { Text(option.detail).font(.caption2).foregroundStyle(gold) }
                        }
                        .frame(maxWidth: .infinity, minHeight: 51)
                        .background(mint.opacity(session.controllerConnected && index == session.selection ? 0.28 : 0.09),
                                    in: RoundedRectangle(cornerRadius: 9))
                    }
                    .buttonStyle(.plain).accessibilityIdentifier(option.id).id(index)
                }
            }
        case let .app(app):
            switch app {
            case .inbox:
                if session.campaign.messages.isEmpty { Text("No conversations yet.").font(.callout) }
            case .orders:
                if session.campaign.sortedOrders.isEmpty { Text("No open offers. Take a walk or wait at your room.").font(.callout) }
            case .contacts:
                Text("Trade and deliver on time to improve relationships.").font(.callout)
                if let line = session.radioLine { Text(line.text).font(.caption) }
            case .bank:
                Text("Cash $\(session.campaign.cash) · Bank $\(session.campaign.bank)").font(.headline)
            case .business:
                Text("Revenue $\(session.campaign.revenue) · Expenses $\(session.campaign.expenses) · Profit $\(session.campaign.revenue - session.campaign.expenses)")
                    .font(.callout)
                Text("Inventory value $\(session.campaign.inventoryValue) · \(session.campaign.sales) sales · Heat \(session.campaign.heat)%")
                    .font(.callout)
            case .crew:
                Text(session.campaign.employee ? (session.campaign.workerPaid ? "June is on shift." : "June is waiting for payroll.") : "June can run the station once you’ve made two sales.")
                    .font(.callout)
                Text("Current assignment · \(session.campaign.assignment?.name ?? "None")").font(.caption)
            case .properties:
                Text("Lease a space, then use its floor plan to position stations, furniture, and lockers.")
                    .font(.callout)
            case .stock:
                Text("All products and materials in Bellwether are fictional.").font(.caption)
            }
            statusLine()
        case let .conversation(customer):
            Text(customer.quote).font(.callout)
            if let order = session.campaign.orders[customer] {
                Text("\(order.quantity) × \(customer.recipe.name) · $\(order.payout) · \(customer.home.name)")
                    .foregroundStyle(mint).font(.caption.weight(.bold))
                if let deadline = order.deadline {
                    Text("\(max(0, deadline - session.campaign.minute)) game minutes left.").font(.caption)
                }
            }
            ForEach(session.campaign.messages[customer, default: []].suffix(3)) { entry in
                Text(entry.text).font(.caption).foregroundStyle(.white.opacity(0.82))
            }
            statusLine()
        case .bag:
            Text("Bag \(session.campaign.bagTotal)/\(Pocket.bag.capacity) · \(session.activeItem?.name ?? "No item") selected")
                .font(.callout)
        case let .storage(pocket):
            Text("\(session.campaign.count(in: pocket))/\(session.campaign.capacity(of: pocket)) stored")
                .font(.caption.monospaced()).foregroundStyle(mint)
            statusLine()
        case let .layout(property):
            PropertyGrid(property: property, session: session)
            statusLine()
        case .site(.workshop):
            Text("Station condition \(session.campaign.condition)% · \(session.campaign.batches.count)/\(session.campaign.productionSlots) active")
                .font(.caption.monospaced()).foregroundStyle(mint)
            Text(session.currentInstruction).font(.callout)
            statusLine()
        case .site(.supply), .trade:
            Text("Cash $\(session.campaign.cash) · Bag \(session.campaign.bagTotal)/\(Pocket.bag.capacity)")
                .font(.caption.monospaced()).foregroundStyle(mint)
            statusLine()
        case .site(.park):
            Text("The foundry stopped running years ago. The neighborhood kept its fountain.").font(.callout)
            statusLine()
        case .site(.service):
            Text("Blank sleeves at Lou’s counter. Cash only.").font(.callout)
            statusLine()
        case .site(.precinct):
            Text("Public risk assessment · \(session.campaign.heat)% heat. The game clock reduces heat between sales.")
                .font(.callout)
        case let .site(site):
            if let customer = Customer.allCases.first(where: { $0.home == site && session.campaign.orders[$0] != nil }) {
                Text(customer.quote).font(.callout)
            } else {
                Text("No delivery is due here. Check your phone for active orders.").font(.callout)
            }
            statusLine()
        case .map:
            DistrictMap(session: session).frame(height: 173)
            Text("Green marks your next customer. White marks your position.")
                .font(.caption).foregroundStyle(.white.opacity(0.76))
        case .reset:
            Text("Your current journey will be replaced.").font(.callout)
        }
    }

    private func volume(_ title: String, value: Binding<Double>) -> some View {
        VStack(alignment: .leading, spacing: 2) {
            Text(title).font(.caption)
            Slider(value: value, in: 0...1).tint(mint).accessibilityLabel(title + " volume")
        }
    }

    @ViewBuilder private func statusLine() -> some View {
        if !session.message.isEmpty { Text(session.message).font(.caption).foregroundStyle(gold) }
    }

    private func label(_ value: String) -> some View {
        Text(value).font(.system(.caption2, design: .monospaced).weight(.semibold)).tracking(1.1)
    }

    private func title(for panel: Panel) -> String {
        switch panel {
        case .title: "Nightshift Market"
        case .pause: "Paused"
        case .log: "Objectives"
        case .map: "Town map"
        case .controls: "Settings"
        case .site(.workshop): session.interior?.name ?? Site.workshop.name
        case let .site(site): site.name
        case .trade: "Sell spare stock"
        case .ending: "The keys to Bellwether"
        case .reset: "Start over?"
        case .phone: "Bellwether phone"
        case let .app(app): app.title
        case let .conversation(customer): customer.name
        case .bag: "Inventory"
        case let .storage(pocket): pocket.name
        case let .layout(property): property.name
        }
    }

    private func kicker(for panel: Panel) -> String {
        switch panel {
        case .title: "BELLWETHER, USA"
        case .ending: "STORY COMPLETE"
        case let .site(site): site.resident.uppercased()
        default: "NIGHTSHIFT MARKET"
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
        .accessibilityIdentifier("movement-pad")
    }
}

private struct DistrictMap: View {
    let session: PlaySession

    var body: some View {
        GeometryReader { scene in
            let w = scene.size.width
            let h = scene.size.height
            let position = session.insideWorkshop ? Site.workshop.location : (session.x, session.z)
            let player = CGPoint(x: w * mapX(position.0), y: h * mapZ(position.1))
            ZStack {
                RoundedRectangle(cornerRadius: 9).fill(Color(red: 0.06, green: 0.12, blue: 0.16))
                Rectangle().fill(.white.opacity(0.08)).frame(width: w * 0.14, height: h * 0.92)
                Rectangle().fill(.white.opacity(0.08)).frame(width: w * 0.92, height: h * 0.13)
                if let destination = session.campaign.nextOrder?.customer.home.location {
                    Path { path in
                        path.move(to: player)
                        path.addLine(to: CGPoint(x: w * mapX(destination.0), y: h * mapZ(destination.1)))
                    }
                    .stroke(mint.opacity(0.62), style: StrokeStyle(lineWidth: 1.4, dash: [4, 4]))
                    .allowsHitTesting(false)
                }
                ForEach(Site.allCases, id: \.self) { site in
                    let (x, z) = site.location
                    let isTarget = session.campaign.nextOrder?.customer.home == site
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
                    .position(player)
            }
        }
        .accessibilityLabel("Map of the harbor district")
    }

    private func mapX(_ x: Float) -> CGFloat { CGFloat((x + 30) / 60) }
    private func mapZ(_ z: Float) -> CGFloat { CGFloat((z + 35) / 65) }
}


private struct PropertyGrid: View {
    let property: Property
    @ObservedObject var session: PlaySession

    var body: some View {
        VStack(alignment: .leading, spacing: 7) {
            HStack {
                ForEach(Fixture.Kind.allCases, id: \.self) { kind in
                    Button("\(kind.rawValue.capitalized) $\(kind.price)") { session.chooseKind(kind) }
                        .buttonStyle(.bordered)
                        .tint(session.layoutKind == kind && session.layoutFixture == nil ? mint : .white.opacity(0.6))
                }
            }
            Text("Tap an empty tile to place a fixture. Tap a fixture, then an empty tile to move it.")
                .font(.caption)
            LazyVGrid(columns: Array(repeating: GridItem(.fixed(42)), count: property.grid), spacing: 4) {
                ForEach(0..<(property.grid * property.grid), id: \.self) { tile in
                    let x = tile % property.grid
                    let y = tile / property.grid
                    let fixture = session.campaign.properties[property]?.first { $0.x == x && $0.y == y }
                    Button {
                        if let fixture { session.chooseFixture(fixture.id) }
                        else { session.chooseTile(property, x: x, y: y) }
                    } label: {
                        Image(systemName: fixture == nil ? "plus" : (fixture?.kind == .chair ? "chair" : "shippingbox"))
                            .font(.caption).rotationEffect(.degrees(Double(fixture?.turns ?? 0) * 90))
                            .frame(width: 39, height: 29)
                            .background(fixture != nil && fixture?.id == session.layoutFixture ? mint.opacity(0.55) : mint.opacity(0.14),
                                        in: RoundedRectangle(cornerRadius: 4))
                    }
                    .buttonStyle(.plain)
                    .accessibilityLabel(fixture?.kind.rawValue ?? "Empty tile \(x + 1), \(y + 1)")
                    .accessibilityIdentifier("tile-\(tile)")
                }
            }
        }
    }
}
