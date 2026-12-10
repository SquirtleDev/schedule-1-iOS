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
    @Published var sprint = false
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
    private var radioTimeout: Task<Void, Never>?

    private struct Save: Codable {
        let campaign: Campaign
        let x: Float
        let z: Float
        let yaw: Float
    }

    init(defaults: UserDefaults = .standard, smoke: Bool = false,
         indoorSmoke: Bool = false, crewSmoke: Bool = false) {
        self.defaults = defaults
        self.smoke = smoke
        soundEnabled = defaults.object(forKey: "relay-sound") as? Bool ?? true
        voicesEnabled = defaults.object(forKey: "relay-voices") as? Bool ?? true
        captionsEnabled = defaults.object(forKey: "relay-captions") as? Bool ?? true
        invertLook = defaults.bool(forKey: "relay-invert-look")
        renderPreset = RenderPreset(rawValue: defaults.object(forKey: "relay-render") as? Int ?? 1) ?? .balanced
        wideView = defaults.bool(forKey: "relay-wide-fov")
        lookSensitivity = max(0.65, min(1.65, defaults.object(forKey: "relay-look-sensitivity") as? Double ?? 1))
        let save = defaults.data(forKey: saveKey).flatMap { try? JSONDecoder().decode(Save.self, from: $0) }
        campaign = save?.campaign ?? Campaign()
        if let save {
            x = save.x
            z = save.z
            yaw = save.yaw
        }
        if smoke {
            x = indoorSmoke ? 60 : (crewSmoke ? 10.6 : 0)
            z = indoorSmoke ? 5 : (crewSmoke ? 8.65 : 24)
            yaw = crewSmoke ? -.pi / 2 : 0
        }
        panel = smoke ? nil : .title
        updateNearby()
    }

    var hasJourney: Bool { defaults.data(forKey: saveKey) != nil }
    var insideWorkshop: Bool { x > 45 }

    var currentInstruction: String {
        guard let contract = campaign.contract else { return "Visit contacts for optional orders." }
        let packed = campaign.products[contract.product, default: 0]
        if packed >= contract.quantity {
            return "Follow the map to \(contract.site.name) and hand over your cargo."
        }
        if campaign.work >= campaign.capacity {
            return "Start a new shift at the workshop."
        }
        if contract.product.recipe.contains(where: { campaign.supplies[$0.0, default: 0] < $0.1 }) {
            return "Buy components at Dock Supply or rest at the workshop to collect spares."
        }
        return "Build \(contract.product.name) at the Relay Workshop."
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

    func setSensitivity(_ value: Double) {
        lookSensitivity = max(0.65, min(1.65, value))
    }

    func setApplicationActive(_ active: Bool) {
        applicationActive = active
        sound.setActive(active && soundEnabled && !smoke)
        if !active { sound.stopSpeech() }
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
            if let contract = campaign.contract, contract.site == nearby {
                speak(nearby.resident, contract.description)
            } else if nearby == .workshop && campaign.stage == 0 {
                speak("Inez", "That bench still works. Build a repair kit with the cable in your bag, then take it to the clinic.")
            }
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
        let sign: Float = invertLook ? -1 : 1
        pitch = max(-0.94, min(0.94, pitch - sign * deltaY * Float(lookSensitivity)))
    }

    func updateNearby() {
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
        speak("Inez", "You made it. The storm knocked out half the harbor. The workshop is right in front of you. Walk up to the marker and use the bench. Doctor Ames is waiting.")
    }

    private func perform(_ action: RelayAction) {
        let wasFinished = campaign.finished
        let previous = campaign.contract
        if soundEnabled && !smoke && campaign.canPerform(action) {
            let isDelivery: Bool
            switch action {
            case .deliver, .bonus, .delegate: isDelivery = true
            default: isDelivery = false
            }
            sound.acknowledge(delivery: isDelivery)
        }
        message = campaign.perform(action)
        if let previous, campaign.contract?.id != previous.id {
            let reply = campaign.finished
                ? "The ferry is coming in. You kept this place on the air. Come outside and listen to the horns."
                : "That’s the whole shipment. Thank you. Check your logbook for the next stop."
            speak(previous.site.resident, reply)
        }
        if !wasFinished && campaign.finished { show(.ending) }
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

    private func moveThroughWorkshopDoor() {
        let leaving = insideWorkshop
        x = leaving ? -13 : 60
        z = leaving ? 12.4 : 5.0
        yaw = 0
        pitch = -0.035
        sprint = false
        show(nil)
        updateNearby()
        save()
    }

    private func button(_ id: String, _ title: String, _ detail: String = "", select: @escaping () -> Void) -> Choice {
        Choice(id: id, title: title, detail: detail, select: select)
    }

    private func action(_ id: String, _ title: String, _ detail: String, _ action: RelayAction) -> Choice {
        Choice(id: id, title: title, detail: campaign.rejection(for: action) ?? detail,
               enabled: campaign.canPerform(action), select: { self.perform(action) })
    }

    private func contractChoices(at site: Site) -> [Choice] {
        var options: [Choice] = []
        if let contract = campaign.contract, contract.site == site {
            options.append(action("deliver", "Hand over shipment", "+\(contract.reward) credits", .deliver(site)))
            options.append(button("replay", "Replay dialogue") { self.speak(site.resident, contract.description) })
        }
        if let order = campaign.bonus(at: site) {
            options.append(action("extra", "Deliver extra order",
                                  "\(order.quantity) × \(order.product.name) · +\(order.reward) credits", .bonus(site)))
        }
        return options
    }

    var choices: [Choice] {
        switch panel {
        case nil, .log, .map: return []
        case .controls:
            return [
                button("sound", soundEnabled ? "Ambience and effects on" : "Ambience and effects off") { self.toggleSound() },
                button("voices", voicesEnabled ? "Voiced dialogue on" : "Voiced dialogue off") {
                    self.voicesEnabled.toggle()
                    self.defaults.set(self.voicesEnabled, forKey: "relay-voices")
                    if !self.voicesEnabled { self.sound.stopSpeech() }
                },
                button("captions", captionsEnabled ? "Subtitles on" : "Subtitles off") {
                    self.captionsEnabled.toggle()
                    self.defaults.set(self.captionsEnabled, forKey: "relay-captions")
                },
                button("preset", "Graphics · \(renderPreset.name)", "Cycle Battery, Balanced, and Detail") {
                    let next = (self.renderPreset.rawValue + 1) % RenderPreset.allCases.count
                    self.renderPreset = RenderPreset.allCases[next]
                    self.defaults.set(next, forKey: "relay-render")
                },
                button("fov", wideView ? "Wide field of view" : "Standard field of view") {
                    self.wideView.toggle()
                    self.defaults.set(self.wideView, forKey: "relay-wide-fov")
                },
                button("invert", invertLook ? "Vertical look inverted" : "Vertical look standard") {
                    self.invertLook.toggle()
                    self.defaults.set(self.invertLook, forKey: "relay-invert-look")
                }
            ]
        case .title:
            var result = [
                button("start", hasJourney ? "Continue shift" : "Start the relay", "Enter the harbor") {
                    if self.hasJourney { self.show(nil) } else { self.startNewJourney() }
                },
                button("controls", "Settings", "Controls, graphics, dialogue") { self.show(.controls) }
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
            return contractChoices(at: .supply) + Supply.allCases.map { supply in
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
            } else {
                for site in Site.allCases {
                    if let order = campaign.bonus(at: site) {
                        options.append(action("delegate-\(site.rawValue)", "Send Rook to \(site.name)",
                                              "\(order.quantity) × \(order.product.name) · +\(order.reward) credits",
                                              .delegate(site)))
                    }
                }
            }
            return options + [
                action("rest", "Start next shift", "Refill effort and collect spare materials", .rest),
                button("workshop-door", insideWorkshop ? "Return to the street" : "Enter the workshop") { self.moveThroughWorkshopDoor() }
            ]
        case let .site(site):
            return contractChoices(at: site)
        }
    }
}
