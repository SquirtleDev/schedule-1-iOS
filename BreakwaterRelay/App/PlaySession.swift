import Combine
import CoreGraphics
import Foundation

enum Panel: Equatable {
    case title, pause, log, map, controls, site(Site), trade, ending, reset
}

struct Choice: Identifiable {
    let id: String
    let title: String
    let detail: String
    var enabled = true
    let select: () -> Void
}

final class PlaySession: ObservableObject {
    @Published private(set) var campaign: Campaign
    @Published private(set) var panel: Panel?
    @Published private(set) var nearby: Site?
    @Published private(set) var selection = 0
    @Published private(set) var message = ""
    @Published private(set) var controllerConnected = false
    @Published private(set) var soundEnabled: Bool
    @Published private(set) var lookSensitivity: Double {
        didSet { defaults.set(lookSensitivity, forKey: "relay-look-sensitivity") }
    }

    var motion = CGVector.zero
    var x: Float = -13
    var z: Float = 12.4
    var yaw: Float = 0
    var pitch: Float = -0.06

    private let defaults: UserDefaults
    private let sound = HarborSound()
    private var applicationActive = false
    private let saveKey = "breakwater-relay-save-v1"
    private var previousPanel: Panel?
    private let smoke: Bool

    private struct Save: Codable {
        let campaign: Campaign
        let x: Float
        let z: Float
        let yaw: Float
    }

    init(defaults: UserDefaults = .standard, smoke: Bool = false) {
        self.defaults = defaults
        self.smoke = smoke
        soundEnabled = defaults.object(forKey: "relay-sound") as? Bool ?? true
        lookSensitivity = max(0.65, min(1.65, defaults.object(forKey: "relay-look-sensitivity") as? Double ?? 1))
        let save = defaults.data(forKey: saveKey).flatMap { try? JSONDecoder().decode(Save.self, from: $0) }
        campaign = save?.campaign ?? Campaign()
        if let save {
            x = save.x
            z = save.z
            yaw = save.yaw
        }
        if smoke {
            x = 0
            z = 24
            yaw = 0
        }
        panel = smoke ? nil : .title
        updateNearby()
    }

    var hasJourney: Bool { defaults.data(forKey: saveKey) != nil }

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

    func setSensitivity(_ value: Double) {
        lookSensitivity = max(0.65, min(1.65, value))
    }

    func setApplicationActive(_ active: Bool) {
        applicationActive = active
        sound.setActive(active && soundEnabled && !smoke)
    }

    private func toggleSound() {
        soundEnabled.toggle()
        defaults.set(soundEnabled, forKey: "relay-sound")
        setApplicationActive(applicationActive)
    }

    func interact() {
        if panel != nil {
            activateSelection()
        } else if let nearby {
            show(.site(nearby))
        }
    }

    func back() {
        switch panel {
        case .title: break
        case .controls: show(previousPanel ?? .pause)
        case .trade: show(.site(.supply))
        case .reset: show(.title)
        case nil: show(.pause)
        default: show(nil)
        }
    }

    func turn(x deltaX: Float, y deltaY: Float) {
        guard panel == nil else { return }
        yaw -= deltaX * Float(lookSensitivity)
        pitch = max(-0.94, min(0.94, pitch - deltaY * Float(lookSensitivity)))
    }

    func updateNearby() {
        let nearest = Site.allCases.first { site in
            let (siteX, siteZ) = site.location
            return hypotf(siteX - x, siteZ - z) < 3.0
        }
        if nearest != nearby { nearby = nearest }
    }

    func save() {
        guard !smoke, panel != .title || hasJourney else { return }
        let snapshot = Save(campaign: campaign, x: x, z: z, yaw: yaw)
        if let data = try? JSONEncoder().encode(snapshot) { defaults.set(data, forKey: saveKey) }
    }

    private func startNewJourney() {
        campaign = Campaign()
        x = -13
        z = 12.4
        yaw = 0
        pitch = -0.06
        message = "Use the workshop to pack a repair kit for Lantern Clinic."
        updateNearby()
        show(nil)
        save()
    }

    private func perform(_ action: RelayAction) {
        let wasFinished = campaign.finished
        if soundEnabled && !smoke && campaign.canPerform(action) {
            let isDelivery: Bool
            switch action {
            case .deliver, .bonus: isDelivery = true
            default: isDelivery = false
            }
            sound.acknowledge(delivery: isDelivery)
        }
        message = campaign.perform(action)
        if !wasFinished && campaign.finished { show(.ending) }
        let count = choices.count
        if count > 0 { selection = min(selection, count - 1) }
        save()
    }

    private func button(_ id: String, _ title: String, _ detail: String = "", select: @escaping () -> Void) -> Choice {
        Choice(id: id, title: title, detail: detail, select: select)
    }

    private func action(_ id: String, _ title: String, _ detail: String, _ action: RelayAction) -> Choice {
        Choice(id: id, title: title, detail: campaign.rejection(for: action) ?? detail,
               enabled: campaign.canPerform(action), select: { self.perform(action) })
    }

    var choices: [Choice] {
        switch panel {
        case nil, .log, .map: return []
        case .controls:
            return [button("sound", soundEnabled ? "Sound on" : "Sound off") { self.toggleSound() }]
        case .title:
            var result = [
                button("start", hasJourney ? "Continue shift" : "Start the relay", "Enter the harbor") {
                    if self.hasJourney { self.show(nil) } else { self.startNewJourney() }
                },
                button("controls", "Controls", "Touch and gamepad") { self.show(.controls) }
            ]
            if hasJourney { result.append(button("new", "New journey", "Start from the first shift") { self.show(.reset) }) }
            return result
        case .reset:
            return [
                button("keep", "Keep current save") { self.show(.title) },
                button("reset", "Replace save", "This resets your current campaign.") { self.startNewJourney() }
            ]
        case .pause:
            return [
                button("resume", "Resume") { self.show(nil) },
                button("log", "Open logbook") { self.show(.log) },
                button("controls", "Controls") { self.show(.controls) },
                button("title", "Save and return to title") { self.save(); self.show(.title) }
            ]
        case .ending:
            return [button("continue", "Keep the workshop open", "Take optional orders around the harbor.") { self.show(nil) }]
        case .trade:
            let materials = Supply.allCases.map { supply in
                action("sell-\(supply.rawValue)", "Trade \(supply.name)", "+\(supply.price / 2) credits", .sellSupply(supply))
            }
            return materials + Product.allCases.map { product in
                action("sell-\(product.rawValue)", "Trade \(product.name)", "Trade one packed item", .sellProduct(product))
            }
        case .site(.supply):
            return Supply.allCases.map { supply in
                action("buy-\(supply.rawValue)", "Buy \(supply.name)", "\(supply.price) credits · \(campaign.supplies[supply, default: 0]) owned", .buy(supply))
            } + [button("trade", "Trade surplus", "Sell spare materials or packed goods") { self.show(.trade) }]
        case .site(.workshop):
            var options = Product.allCases.map { product in
                action("build-\(product.rawValue)", "Build \(product.name)", product.recipeLabel, .craft(product))
            }
            if !campaign.upgraded {
                options.append(action("upgrade", "Upgrade workbench", "\(Campaign.upgradeCost) credits", .upgrade))
            }
            if !campaign.assistant {
                options.append(action("hire", "Hire Rook", "\(Campaign.hireCost) credits", .hire))
            }
            return options + [action("rest", "Start next shift", "Refill effort and collect spare materials", .rest)]
        case let .site(site):
            var options: [Choice] = []
            if let contract = campaign.contract, contract.site == site {
                options.append(action("deliver", "Hand over shipment", "+\(contract.reward) credits", .deliver(site)))
            }
            if let order = campaign.bonus(at: site) {
                options.append(action("extra", "Deliver extra order",
                                      "\(order.quantity) × \(order.product.name) · +\(order.reward) credits", .bonus(site)))
            }
            return options
        }
    }
}
