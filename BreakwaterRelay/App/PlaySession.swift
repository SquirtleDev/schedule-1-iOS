import Combine
import CoreGraphics
import Foundation

enum PhoneApp: String, CaseIterable {
    case inbox, orders, contacts, bank, business, crew, properties, stock
    var title: String {
        switch self {
        case .inbox: "Messages"
        case .orders: "Orders"
        case .contacts: "Contacts"
        case .bank: "Bank"
        case .business: "Business"
        case .crew: "Crew"
        case .properties: "Properties"
        case .stock: "Product guide"
        }
    }
    var icon: String {
        switch self {
        case .inbox: "bubble.left.and.bubble.right"
        case .orders: "tray"
        case .contacts: "person.crop.rectangle"
        case .bank: "building.columns"
        case .business: "chart.bar"
        case .crew: "person.2"
        case .properties: "house"
        case .stock: "shippingbox"
        }
    }
}

enum Panel: Equatable {
    case title, pause, log, map, controls, site(Site), trade, ending, reset
    case phone, app(PhoneApp), conversation(Customer), bag, storage(Pocket), layout(Property)
}

struct Choice: Identifiable {
    let id: String
    let title: String
    let detail: String
    var enabled = true
    let select: () -> Void
}

struct RadioLine: Equatable {
    let speaker: String
    let text: String
}

enum RenderPreset: Int, CaseIterable {
    case battery, balanced, detail
    var name: String { ["Battery", "Balanced", "Detail"][rawValue] }
}

final class PlaySession: ObservableObject {
    @Published private(set) var campaign: Campaign
    @Published private(set) var panel: Panel?
    @Published private(set) var nearby: Site?
    @Published private(set) var selection = 0
    @Published private(set) var message = ""
    @Published private(set) var controllerConnected = false
    @Published private(set) var soundEnabled: Bool
    @Published private(set) var voicesEnabled: Bool
    @Published private(set) var captionsEnabled: Bool
    @Published private(set) var invertLook: Bool
    @Published private(set) var renderPreset: RenderPreset
    @Published private(set) var wideView: Bool
    @Published private(set) var radioLine: RadioLine?
    @Published private(set) var movementSensitivity: Double
    @Published private(set) var ambienceVolume: Double
    @Published private(set) var effectsVolume: Double
    @Published private(set) var dialogueVolume: Double
    @Published private(set) var activeItem: Item?
    @Published private(set) var layoutKind = Fixture.Kind.station
    @Published private(set) var layoutFixture: Int?
    @Published private(set) var jumpHeight: Float = 0
    @Published private(set) var nearVan = false
    @Published private(set) var driving = false
    @Published private(set) var interior: Property?
    @Published var crouched = false
    @Published var sprint = false
    @Published private(set) var lookSensitivity: Double {
        didSet { defaults.set(lookSensitivity, forKey: "relay-look-sensitivity") }
    }

    var motion = CGVector.zero
    var x: Float = -13
    var z: Float = 12.4
    var yaw: Float = 0
    var pitch: Float = -0.06
    var vehicle = VanPose()
    var vanSpeed: Float = 0
    var canStand: ((Float, Float) -> Bool)?

    private let defaults: UserDefaults
    private let store: SaveStore
    private let sound = HarborSound()
    private var applicationActive = false
    private var previousPanel: Panel?
    private var hasSave: Bool
    private var runStarted: Bool
    private let smoke: Bool
    private var radioTimeout: Task<Void, Never>?
    private var elapsed: Float = 0
    private var jumpTime: Float?
    private var ticks = 0
    private var stepDistance: Float = 0

    init(defaults: UserDefaults = .standard, smoke: Bool = false, indoorSmoke: Bool = false,
         crewSmoke: Bool = false, phoneSmoke: Bool = false, routeSmoke: Bool = false) {
        self.defaults = defaults
        self.smoke = smoke
        let gameFiles = FileManager.default.urls(for: .applicationSupportDirectory, in: .userDomainMask)[0]
        store = SaveStore(directory: gameFiles.appendingPathComponent("NightshiftMarket", isDirectory: true))
        let saved = smoke ? nil : store.load()
        hasSave = saved != nil
        runStarted = saved != nil
        campaign = saved?.snapshot.campaign ?? Campaign()
        soundEnabled = defaults.object(forKey: "relay-sound") as? Bool ?? true
        voicesEnabled = defaults.object(forKey: "relay-voices") as? Bool ?? true
        captionsEnabled = defaults.object(forKey: "relay-captions") as? Bool ?? true
        invertLook = defaults.bool(forKey: "relay-invert-look")
        renderPreset = RenderPreset(rawValue: defaults.object(forKey: "relay-render") as? Int ?? 1) ?? .balanced
        wideView = defaults.bool(forKey: "relay-wide-fov")
        lookSensitivity = max(0.65, min(1.65, defaults.object(forKey: "relay-look-sensitivity") as? Double ?? 1))
        movementSensitivity = max(0.7, min(1.25, defaults.object(forKey: "market-movement") as? Double ?? 1))
        ambienceVolume = defaults.object(forKey: "market-ambience") as? Double ?? 0.65
        effectsVolume = defaults.object(forKey: "market-effects") as? Double ?? 0.8
        dialogueVolume = defaults.object(forKey: "market-dialogue") as? Double ?? 0.92
        activeItem = defaults.string(forKey: "market-active-item").flatMap(Item.init(rawValue:))
        if let saved {
            x = saved.snapshot.x; z = saved.snapshot.z; yaw = saved.snapshot.yaw
            interior = saved.snapshot.interior ?? (x > 45 ? .room : nil)
            vehicle = saved.snapshot.vehicle ?? VanPose()
            if saved.recovered { message = "Restored the last good backup." }
        }
        if routeSmoke {
            campaign.perform(.accept(.val))
            campaign.perform(.start(.glimmer))
            campaign.perform(.wait(10))
            if let batch = campaign.batches.first { campaign.perform(.pack(batch.id)) }
        } else if smoke {
            x = indoorSmoke ? 60 : (crewSmoke ? 10.6 : 0)
            z = indoorSmoke ? 5 : (crewSmoke ? 8.65 : 24)
            yaw = crewSmoke ? -.pi / 2 : 0
            interior = indoorSmoke ? .room : nil
        }
        panel = smoke ? (phoneSmoke ? .phone : nil) : .title
        updateNearby()
        applyVolumes()
    }

    var hasJourney: Bool { hasSave }
    var insideWorkshop: Bool { x > 45 }
    var currentInstruction: String { campaign.objective }
    var hotbar: [Item] { Array(Item.allCases.filter { campaign.amount($0) > 0 }.prefix(4)) }

    func selectItem(_ item: Item) {
        activeItem = item
        defaults.set(item.rawValue, forKey: "market-active-item")
    }

    func show(_ panel: Panel?) {
        if case .controls? = panel { previousPanel = self.panel }
        self.panel = panel
        selection = 0
        motion = .zero
    }

    func navigate(_ difference: Int) {
        let count = choices.count
        if count > 0 { selection = (selection + difference + count) % count }
    }

    func activateSelection() {
        let options = choices
        guard options.indices.contains(selection), options[selection].enabled else { return }
        options[selection].select()
    }

    func setControllerConnected(_ connected: Bool) {
        if controllerConnected != connected { controllerConnected = connected }
    }

    func setSensitivity(_ value: Double) { lookSensitivity = max(0.65, min(1.65, value)) }
    func setMovement(_ value: Double) {
        movementSensitivity = max(0.7, min(1.25, value))
        defaults.set(movementSensitivity, forKey: "market-movement")
    }

    func setVolumes(ambience: Double? = nil, effects: Double? = nil, dialogue: Double? = nil) {
        if let ambience { ambienceVolume = ambience; defaults.set(ambience, forKey: "market-ambience") }
        if let effects { effectsVolume = effects; defaults.set(effects, forKey: "market-effects") }
        if let dialogue { dialogueVolume = dialogue; defaults.set(dialogue, forKey: "market-dialogue") }
        applyVolumes()
    }

    private func applyVolumes() {
        sound.setAmbienceVolume(Float(ambienceVolume))
        sound.effectsVolume = Float(effectsVolume)
        sound.dialogueVolume = Float(dialogueVolume)
    }

    func footstep(distance: Float) {
        guard applicationActive && soundEnabled && !smoke && jumpHeight < 0.03 else { return }
        stepDistance += distance
        if stepDistance >= (crouched ? 1.05 : 1.35) {
            stepDistance = 0
            sound.footstep(quiet: crouched)
        }
    }

    func setApplicationActive(_ active: Bool) {
        applicationActive = active
        sound.setActive(active && soundEnabled && !smoke)
        if !active { sound.stopSpeech() }
    }

    func updateFrame(_ dt: Float) {
        if let time = jumpTime {
            let next = time + dt
            jumpHeight = max(0, 3.65 * next - 5.7 * next * next)
            jumpTime = next >= 0.64 ? nil : next
        }
        guard applicationActive && panel == nil && !smoke else { return }
        elapsed += dt
        guard elapsed >= 4 else { return }
        elapsed -= 4
        campaign.perform(.wait(1))
        ticks += 1
        if ticks.isMultiple(of: 15) { save() }
    }

    func jump() {
        if panel == nil && jumpTime == nil && !crouched && !driving { jumpTime = 0 }
    }

    func interact() {
        if panel != nil {
            activateSelection()
        } else if driving || (nearVan && nearby == nil) {
            toggleVan()
        } else if let nearby {
            show(.site(nearby))
        }
    }

    func back() {
        switch panel {
        case .title: break
        case .controls: show(previousPanel ?? .pause)
        case .trade: show(.site(.supply))
        case .app, .map: show(.phone)
        case .conversation: show(.app(.inbox))
        case .layout: show(.app(.properties))
        case .storage(.trunk): show(nil)
        case .storage: show(.site(.workshop))
        case .reset: show(.title)
        case nil: show(.pause)
        default: show(nil)
        }
    }

    func turn(x deltaX: Float, y deltaY: Float) {
        guard panel == nil, !driving else { return }
        yaw = (yaw - deltaX * Float(lookSensitivity)).truncatingRemainder(dividingBy: 2 * .pi)
        let sign: Float = invertLook ? -1 : 1
        pitch = max(-0.94, min(0.94, pitch - sign * deltaY * Float(lookSensitivity)))
    }

    func updateNearby() {
        let vanClose = campaign.van && !insideWorkshop && hypotf(vehicle.x - x, vehicle.z - z) < 3.8
        if vanClose != nearVan { nearVan = vanClose }
        if driving {
            if nearby != nil { nearby = nil }
            return
        }
        if insideWorkshop {
            if nearby != .workshop { nearby = .workshop }
            return
        }
        let nearest = Site.allCases.first { site in
            let (siteX, siteZ) = site.location
            return hypotf(siteX - x, siteZ - z) < 3.0
        }
        if nearest != nearby { nearby = nearest }
    }

    func save() {
        guard !smoke, runStarted else { return }
        do {
            let curb = driving ? exitPoint() : nil
            let safeX = driving ? (curb?.0 ?? -13) : x
            let safeZ = driving ? (curb?.1 ?? 12.4) : z
            try store.write(RunSnapshot(campaign: campaign, x: safeX, z: safeZ, yaw: yaw,
                                        interior: interior, vehicle: campaign.van ? vehicle : nil))
            if !hasSave { hasSave = true }
        } catch {
            message = "Save failed. Your last valid save was preserved."
        }
    }

    private func startNewJourney() {
        let selectedDifficulty = campaign.difficulty
        campaign = Campaign()
        campaign.perform(.setDifficulty(selectedDifficulty))
        runStarted = true
        driving = false
        vehicle = VanPose()
        interior = nil
        x = -13; z = 12.4; yaw = 0; pitch = -0.06
        message = "New message from Val."
        updateNearby()
        show(nil)
        save()
        speak("June", "This is room six in Bellwether. You get a key, one starter charge, and twenty-six dollars. Open your phone. Val already wants Glimmer. Try the machine before you promise anyone a lifetime supply.")
    }

    private func perform(_ command: Command) {
        guard campaign.issue(command) == nil else { return }
        let ended = campaign.storyComplete
        message = campaign.perform(command)
        switch command {
        case let .deliver(_, customer):
            if soundEnabled && !smoke { sound.acknowledge(delivery: true) }
            switch campaign.sales {
            case 1: speak("June", "First sale. Now Margo wants Moon Fizz. Fenn just put the charge on the shelf. Buy three sleeves this time.")
            case 2: speak("June", "Two sales. If you’re tired of staring at the machine, offer me a shift through the crew app. I only take cash.")
            case 4: speak("Dex", "People are asking who’s making the good stuff. The freight annex is yours if you can pay the lease. I’d keep room for a few crates.")
            case 8: speak("June", "Eight sales. Remember when all you had was that room key? Get the annex lease and there’s no one left to ask for permission.")
            default: speak(customer.name, message)
            }
        case .start, .pack, .place, .move:
            if soundEnabled && !smoke { sound.acknowledge(delivery: false) }
        default: break
        }
        if !ended && campaign.storyComplete { show(.ending) }
        let count = choices.count
        if count > 0 { selection = min(selection, count - 1) }
        save()
    }

    private func speak(_ speaker: String, _ text: String) {
        radioTimeout?.cancel()
        radioLine = RadioLine(speaker: speaker, text: text)
        if voicesEnabled && applicationActive && !smoke { sound.speak(text, speaker: speaker) }
        radioTimeout = Task { @MainActor [weak self] in
            try? await Task.sleep(nanoseconds: UInt64(max(7, text.count / 13)) * 1_000_000_000)
            if !Task.isCancelled { self?.radioLine = nil }
        }
    }

    private func moveThroughWorkshopDoor(_ property: Property = .room) {
        let leaving = insideWorkshop
        let exit: (Float, Float)
        switch interior ?? property {
        case .room: exit = (-13, 12.4)
        case .backroom: exit = (13, -7.8)
        case .annex: exit = (0, -24.8)
        }
        interior = leaving ? nil : property
        x = leaving ? exit.0 : 60
        z = leaving ? exit.1 : 5.0
        yaw = 0; pitch = -0.035
        sprint = false; crouched = false
        show(nil)
        updateNearby()
        save()
    }

    private func exitPoint() -> (Float, Float)? {
        let sideX = cosf(vehicle.yaw) * 1.6
        let sideZ = -sinf(vehicle.yaw) * 1.6
        let frontX = sinf(vehicle.yaw) * 2.7
        let frontZ = cosf(vehicle.yaw) * 2.7
        let checks = [(sideX, sideZ), (-sideX, -sideZ), (frontX, frontZ), (-frontX, -frontZ)]
        return checks.map { (vehicle.x + $0.0, vehicle.z + $0.1) }
            .first(where: { canStand?($0.0, $0.1) == true })
    }

    func toggleVan() {
        if driving {
            guard abs(vanSpeed) < 1.1 else { message = "Slow down before parking."; return }
            guard let curb = exitPoint() else { message = "Move away from the wall before parking."; return }
            driving = false
            x = curb.0; z = curb.1
            yaw = vehicle.yaw
            pitch = -0.06
            updateNearby()
            save()
        } else if nearVan {
            driving = true
            message = ""
            vanSpeed = 0
            crouched = false
            x = vehicle.x; z = vehicle.z; yaw = vehicle.yaw
            pitch = -0.06
            updateNearby()
        }
    }

    private func button(_ id: String, _ title: String, _ detail: String = "", select: @escaping () -> Void) -> Choice {
        Choice(id: id, title: title, detail: detail, select: select)
    }

    private func action(_ id: String, _ title: String, _ detail: String, _ command: Command) -> Choice {
        let issue = campaign.issue(command)
        return Choice(id: id, title: title, detail: issue ?? detail, enabled: issue == nil, select: { self.perform(command) })
    }

    private func toggle(_ key: String, _ field: ReferenceWritableKeyPath<PlaySession, Bool>) {
        self[keyPath: field].toggle()
        defaults.set(self[keyPath: field], forKey: key)
    }

    private func conversation(_ customer: Customer) {
        if campaign.orders[customer] != nil { perform(.read(customer)) }
        show(.conversation(customer))
        speak(customer.name, customer.quote)
    }

    func chooseFixture(_ id: Int?) { layoutFixture = id }
    func chooseKind(_ kind: Fixture.Kind) { layoutKind = kind; layoutFixture = nil }
    func chooseTile(_ property: Property, x: Int, y: Int) {
        let command = layoutFixture.map { Command.move(property, $0, x, y) } ?? .place(property, layoutKind, x, y)
        if let issue = campaign.issue(command) { message = issue } else { perform(command) }
    }

    var choices: [Choice] {
        switch panel {
        case nil, .log: return []
        case .map:
            return [button("return-phone", "Return to phone") { self.show(.phone) }]
        case .controls: return settingsChoices
        case .title:
            var result = [button("start", hasJourney ? "Continue" : "Start a new game", "Bellwether") {
                if self.hasJourney { self.show(nil) } else { self.startNewJourney() }
            }, button("controls", "Settings", "Controls, graphics, dialogue") { self.show(.controls) }]
            if hasJourney { result.append(button("new", "New game", "This replaces the active run after confirmation.") { self.show(.reset) }) }
            return result
        case .reset:
            return [button("keep", "Keep current save") { self.show(.title) },
                    button("reset", "Replace save") { self.startNewJourney() }]
        case .pause:
            return [
                button("resume", "Resume") { self.show(nil) },
                button("phone", "Open phone") { self.show(.phone) },
                button("controls", "Settings") { self.show(.controls) },
                button("save", "Save game") { self.message = "Game saved."; self.save() },
                button("title", "Save and return to title") { self.save(); self.show(.title) }
            ]
        case .ending:
            return [button("continue", "Keep trading", "The freight annex is open for business.") { self.show(nil) }]
        case .phone:
            return PhoneApp.allCases.map { app in
                let detail = app == .inbox && campaign.unread > 0 ? "\(campaign.unread) unread" : ""
                return button(app.rawValue, app.title, detail) { self.show(.app(app)) }
            } + [
                button("map", "Town map") { self.show(.map) },
                button("settings", "Settings") { self.show(.controls) }
            ]
        case let .app(app): return phoneChoices(app)
        case let .conversation(customer):
            return [
                action("accept", "Accept offer", "You have three game hours to deliver.", .accept(customer)),
                action("counter", "Ask for a higher price", "One counteroffer per order.", .counter(customer)),
                button("replay", "Replay dialogue") { self.speak(customer.name, customer.quote) }
            ]
        case .bag:
            return Item.allCases.filter { campaign.amount($0) > 0 }.map { item in
                button("equip-\(item.rawValue)", "\(item.name) × \(campaign.amount(item))", item.description) { self.selectItem(item) }
            }
        case let .storage(pocket): return storageChoices(pocket)
        case let .layout(property):
            guard let id = layoutFixture else { return [] }
            return [action("rotate", "Rotate selected fixture", "90 degrees", .rotate(property, id))]
        case .trade:
            return Item.allCases.filter { campaign.amount($0) > 0 }.map { item in
                action("sell-\(item.rawValue)", "Sell \(item.name)", "$\(max(1, item.price / 2)) per unit", .sell(item))
            }
        case .site(.supply):
            return Item.allCases.filter(\.retail).map { item in
                action("buy-\(item.rawValue)", "Buy \(item.name)", "$\(item.price) · \(campaign.amount(item)) held", .buy(item, 1))
            } + [button("trade", "Sell spare stock") { self.show(.trade) }]
        case .site(.park):
            return [action("wait", "Sit for 15 minutes", "Machines and appointments keep running.", .wait(15))]
        case .site(.service):
            return [action("spare-sleeve", "Buy a blank sleeve", "$2", .buy(.sleeve, 1))]
        case .site(.precinct):
            return [button("risk-board", "Read the public noticeboard") { self.show(.app(.business)) }]
        case .site(.workshop):
            let unpacked = campaign.batches.filter { !$0.automated }.map { batch in
                action("pack-\(batch.id)", "Pack \(batch.recipe.name)", "\(batch.count) blank sleeves", .pack(batch.id))
            }
            let recipes = Recipe.allCases.map { recipe in
                action("batch-\(recipe.rawValue)", "Start \(recipe.name)", "1 × \(recipe.material.name) · \(recipe.minutes) minutes", .start(recipe))
            }
            return unpacked + recipes + [
                action("wait", "Wait 15 minutes", "Your machine continues running.", .wait(15)),
                button("workshop-door", insideWorkshop ? "Return to the street" : "Enter Room 6") { self.moveThroughWorkshopDoor() },
                button("stash", "Room storage") { self.show(.storage(.stash)) },
                button("ground", "Floor crate", "Drop or collect items at this location.") { self.show(.storage(.ground)) },
                action("service", "Service machine", "$8", .service),
                action("tune", "Tune machine", "$44 · faster and better-quality stock", .tune),
                action("advance", "Ask June for supply money", "$11 once a day when funds run low", .starterCredit),
                action("rest", "Sleep until 8 a.m.", "Accept only orders you can finish before sleeping.", .rest)
            ]
        case let .site(site):
            let customers = Customer.allCases.filter { $0.home == site && campaign.orders[$0] != nil }.flatMap { customer in
                [action("deliver", "Deliver to \(customer.name)", customer.quote, .deliver(site, customer)),
                 button("talk", "Talk to \(customer.name)") { self.conversation(customer) }]
            }
            let property: Property? = site == .pumping ? .backroom : (site == .tower ? .annex : nil)
            if let property, campaign.properties[property] != nil {
                return customers + [button("door", "Enter \(property.name)") { self.moveThroughWorkshopDoor(property) }]
            }
            return customers
        }
    }

    private var settingsChoices: [Choice] {
        [
            button("sound", soundEnabled ? "Effects on" : "Effects off") {
                self.toggle("relay-sound", \.soundEnabled); self.setApplicationActive(self.applicationActive)
            },
            button("voices", voicesEnabled ? "Voiced dialogue on" : "Voiced dialogue off") {
                self.toggle("relay-voices", \.voicesEnabled); if !self.voicesEnabled { self.sound.stopSpeech() }
            },
            button("captions", captionsEnabled ? "Subtitles on" : "Subtitles off") { self.toggle("relay-captions", \.captionsEnabled) },
            button("preset", "Graphics · \(renderPreset.name)", "Battery, Balanced, Detail") {
                let next = (self.renderPreset.rawValue + 1) % RenderPreset.allCases.count
                self.renderPreset = RenderPreset.allCases[next]; self.defaults.set(next, forKey: "relay-render")
            },
            button("fov", wideView ? "Wide field of view" : "Standard field of view") { self.toggle("relay-wide-fov", \.wideView) },
            button("invert", invertLook ? "Vertical look inverted" : "Vertical look standard") { self.toggle("relay-invert-look", \.invertLook) },
            action("risk", "Patrol risk · \(campaign.difficulty.title)", "Cycle difficulty for this save",
                   .setDifficulty(Difficulty.allCases[(campaign.difficulty.rawValue + 1) % Difficulty.allCases.count]))
        ]
    }

    private func phoneChoices(_ app: PhoneApp) -> [Choice] {
        switch app {
        case .inbox:
            return Customer.allCases.filter { campaign.messages[$0] != nil }.map { customer in
                let order = campaign.orders[customer]
                let title = "\(customer.name)\(order?.read == false ? " · New" : "")"
                return button("customer-\(customer.rawValue)", title,
                              campaign.messages[customer]?.last?.text ?? "") { self.conversation(customer) }
            }
        case .orders:
            return campaign.sortedOrders.map { order in
                button("customer-\(order.customer.rawValue)", "\(order.customer.name) · \(order.accepted ? "Accepted" : (order.read ? "Offer" : "New offer"))",
                       "\(order.quantity) × \(order.customer.recipe.name) · $\(order.payout)") { self.conversation(order.customer) }
            }
        case .contacts:
            return Customer.allCases.filter { campaign.sales >= $0.unlock }.map { customer in
                button("contact-\(customer.rawValue)", customer.name,
                       "\(customer.home.name) · Relationship \(campaign.opinions[customer, default: 0])") { self.speak(customer.name, customer.quote) }
            }
        case .bank:
            return [action("deposit", "Deposit $10", "", .deposit(10)), action("withdraw", "Withdraw $10", "", .withdraw(10))]
        case .business:
            return [action("van", "Buy cargo van", "$120 · parks by the waterfront and holds 55 items", .purchaseVan)]
        case .crew:
            return [
                action("hire", "Hire June", "$55 plus $12 a day", .hire),
                action("assign-glimmer", "Assign Glimmer", "Put a charge and sleeves in room storage.", .assign(.glimmer)),
                action("assign-fizz", "Assign Moon Fizz", "Stock Fizz dust and sleeves in room storage.", .assign(.fizz)),
                action("pause-worker", "Pause June’s assignment", "", .assign(nil))
            ]
        case .properties:
            return Property.allCases.map { property in
                if campaign.properties[property] != nil {
                    return button("layout-\(property.rawValue)", "Configure \(property.name)", "Place, move, and rotate fixtures.") {
                        self.layoutFixture = nil; self.show(.layout(property))
                    }
                }
                return action("lease-\(property.rawValue)", "Lease \(property.name)", "$\(property.price)", .acquire(property))
            }
        case .stock:
            return Recipe.allCases.map { recipe in
                button(recipe.rawValue, recipe.name, "One fictional charge, \(recipe.units) sleeves, \(recipe.minutes) game minutes.") {
                    self.message = "\(recipe.name) uses \(recipe.material.name). A tuned machine can produce Select stock."
                }
            }
        }
    }

    private func storageChoices(_ pocket: Pocket) -> [Choice] {
        Item.allCases.flatMap { item -> [Choice] in
            var result: [Choice] = []
            if campaign.amount(item, in: .bag) > 0 {
                result.append(action("store-\(item.rawValue)", "Store \(item.name)", "\(campaign.amount(item)) in bag", .transfer(item, 1, .bag, pocket)))
            }
            if campaign.amount(item, in: pocket) > 0 {
                result.append(action("retrieve-\(item.rawValue)", "Collect \(item.name)", "\(campaign.amount(item, in: pocket)) stored", .transfer(item, 1, pocket, .bag)))
            }
            return result
        }
    }
}
