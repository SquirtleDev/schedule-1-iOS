import Foundation

enum Supply: String, CaseIterable, Codable {
    case cable, filter, cell

    var name: String {
        switch self {
        case .cable: "Cable"
        case .filter: "Filter media"
        case .cell: "Battery cell"
        }
    }

    var price: Int {
        switch self {
        case .cable: 9
        case .filter: 8
        case .cell: 14
        }
    }
}

enum Product: String, CaseIterable, Codable {
    case repair, water, beacon, repeater, lifeline

    var name: String {
        switch self {
        case .repair: "Repair kit"
        case .water: "Water cartridge"
        case .beacon: "Signal beacon"
        case .repeater: "Roof repeater"
        case .lifeline: "Lifeline case"
        }
    }

    var recipe: [(Supply, Int)] {
        switch self {
        case .repair: [(.cable, 2)]
        case .water: [(.filter, 2), (.cable, 1)]
        case .beacon: [(.cell, 2), (.cable, 1)]
        case .repeater: [(.cell, 3), (.cable, 2)]
        case .lifeline: [(.filter, 2), (.cell, 1), (.cable, 2)]
        }
    }

    var recipeLabel: String {
        recipe.map { "\($0.1) × \($0.0.name)" }.joined(separator: " + ")
    }
}

enum Site: String, CaseIterable, Codable {
    case workshop, supply, clinic, pumping, tower

    var name: String {
        switch self {
        case .workshop: "Relay workshop"
        case .supply: "Dock supply"
        case .clinic: "Lantern clinic"
        case .pumping: "Tideworks"
        case .tower: "Signal station"
        }
    }

    // Each coordinate is an exterior interaction point on a walkable surface.
    var location: (Float, Float) {
        switch self {
        case .workshop: (-13, 10)
        case .supply: (13, 10)
        case .clinic: (-13, -10)
        case .pumping: (13, -10)
        case .tower: (0, -27)
        }
    }

    var resident: String {
        switch self {
        case .workshop: "Workshop"
        case .supply: "Mina"
        case .clinic: "Dr. Ames"
        case .pumping: "Sol"
        case .tower: "Inez"
        }
    }
}

struct Contract: Identifiable {
    let id: String
    let site: Site
    let title: String
    let description: String
    let product: Product
    let quantity: Int
    let reward: Int

    static let campaign: [Contract] = [
        .init(id: "lantern", site: .clinic, title: "Keep a light on",
              description: "Dr. Ames is seeing patients by flashlight. Patch the clinic's supply line before the next ferry arrives.",
              product: .repair, quantity: 1, reward: 70),
        .init(id: "pumps", site: .pumping, title: "Below the floodline",
              description: "Sol has the pumps moving again. Bring enough cartridges to flush the brackish water from the public taps.",
              product: .water, quantity: 2, reward: 118),
        .init(id: "relay", site: .tower, title: "A voice across the water",
              description: "Inez heard a reply from the mainland. Deliver a pair of beacons and give the harbor a signal it can rely on.",
              product: .beacon, quantity: 2, reward: 174),
        .init(id: "nightshift", site: .clinic, title: "The night shift",
              description: "Now that the ferries are moving, the clinic can set up a second ward. Bring backup hardware for both rooms.",
              product: .repair, quantity: 3, reward: 140),
        .init(id: "breakwater", site: .tower, title: "Breakwater Relay",
              description: "A storm is due at dawn. Mark the outer channel so crews can keep the harbor open through the night.",
              product: .beacon, quantity: 3, reward: 240),
        .init(id: "rising", site: .pumping, title: "The water is rising",
              description: "The storm pushed seawater into the old drainage tunnel. Drop a sealed lifeline case at the pumps. The tunnel crew can take it from there.",
              product: .lifeline, quantity: 2, reward: 170),
        .init(id: "bedside", site: .clinic, title: "Two beds left",
              description: "We’ve got a bus full of evacuees and two beds left. The school gave us a spare room. Two lifeline cases will turn it into a field ward.",
              product: .lifeline, quantity: 2, reward: 182),
        .init(id: "roofline", site: .tower, title: "Above the waterline",
              description: "The old station goes dead every time a wave hits the cables. I can move the relay onto the roof if you bring two repeaters.",
              product: .repeater, quantity: 2, reward: 223),
        .init(id: "dispute", site: .pumping, title: "The quiet pump",
              description: "The council wants us to save the freight yard first. I think the east block should get water. Help me build another line so we can serve both.",
              product: .repair, quantity: 4, reward: 172),
        .init(id: "crossing", site: .supply, title: "Mina’s crossing",
              description: "My boat can get through the inner harbor, but the fog is coming in. Bring three beacons and I’ll take a load of supplies to the island.",
              product: .beacon, quantity: 3, reward: 220),
        .init(id: "people", site: .clinic, title: "People on the island",
              description: "Mina made it. She brought word that families stayed on the island. I’m sending a medic back with her. Pack enough equipment to give them a real chance.",
              product: .lifeline, quantity: 4, reward: 315),
        .init(id: "last-ferry", site: .tower, title: "The first ferry home",
              description: "You can see the mainland lights tonight. Give me three roof repeaters and I can keep the crossing on the air after the ferries start bringing people home.",
              product: .repeater, quantity: 3, reward: 360)
    ]

    var chapter: String {
        switch id {
        case "lantern", "pumps", "relay", "nightshift", "breakwater": "Restore the harbor"
        case "rising", "bedside", "roofline", "dispute": "Ride out the storm"
        default: "Reopen the crossing"
        }
    }
}

struct Delivery: Equatable {
    let product: Product
    let quantity: Int
    let reward: Int
}

enum RelayAction: Equatable {
    case buy(Supply), sellSupply(Supply), sellProduct(Product), craft(Product)
    case upgrade, hire, deliver(Site), rest, bonus(Site), delegate(Site)
}

struct Campaign: Codable, Equatable {
    static let upgradeCost = 65
    static let hireCost = 90
    static let carryLimit = 30

    private(set) var cash = 60
    private(set) var supplies: [Supply: Int] = [.cable: 2]
    private(set) var products: [Product: Int] = [:]
    private(set) var stage = 0
    private(set) var day = 1
    private(set) var work = 0
    private(set) var upgraded = false
    private(set) var assistant = false
    private(set) var completedJobs = 0
    private(set) var lastBonusDay: [Site: Int] = [:]

    var contract: Contract? {
        Contract.campaign.indices.contains(stage) ? Contract.campaign[stage] : nil
    }

    var capacity: Int { 5 + (upgraded ? 2 : 0) + (assistant ? 2 : 0) }
    var cargoCount: Int { supplies.values.reduce(0, +) + products.values.reduce(0, +) }
    var reputation: Int { stage * 2 + completedJobs }
    var finished: Bool { stage == Contract.campaign.count }

    func bonus(at site: Site) -> Delivery? {
        guard stage >= 2, lastBonusDay[site] != day else { return nil }
        switch site {
        case .clinic: return .init(product: .repair, quantity: 1, reward: 34)
        case .pumping: return .init(product: .water, quantity: 1, reward: 44)
        case .tower: return .init(product: .beacon, quantity: 1, reward: 57)
        default: return nil
        }
    }

    func canPerform(_ action: RelayAction) -> Bool { rejection(for: action) == nil }

    func rejection(for action: RelayAction) -> String? {
        switch action {
        case let .buy(supply):
            if cargoCount >= Self.carryLimit { return "Bag is full." }
            if cash < supply.price { return "You need more credits." }
        case let .sellSupply(supply):
            if supplies[supply, default: 0] == 0 { return "None in your bag." }
        case let .sellProduct(product):
            if products[product, default: 0] == 0 { return "None in your bag." }
        case let .craft(product):
            if work >= capacity { return "Rest at the workshop to start a new shift." }
            if product.recipe.contains(where: { supplies[$0.0, default: 0] < $0.1 }) {
                return "Missing materials. Visit Dock Supply."
            }
        case .upgrade:
            if upgraded { return "Workbench is already upgraded." }
            if cash < Self.upgradeCost { return "You need more credits." }
        case .hire:
            if assistant { return "Rook is already on your crew." }
            if !upgraded { return "Upgrade the workbench to make room for Rook." }
            if cash < Self.hireCost { return "You need more credits." }
        case let .deliver(site):
            guard let contract, contract.site == site else { return "No story delivery is due here." }
            if products[contract.product, default: 0] < contract.quantity {
                return "Pack \(contract.quantity) × \(contract.product.name) first."
            }
        case let .bonus(site):
            guard let delivery = bonus(at: site) else { return "No order available this shift." }
            if products[delivery.product, default: 0] < delivery.quantity {
                return "Pack \(delivery.quantity) × \(delivery.product.name) first."
            }
        case let .delegate(site):
            guard assistant else { return "Hire Rook to delegate an order." }
            guard let delivery = bonus(at: site) else { return "No order available this shift." }
            let reserved = contract?.product == delivery.product ? contract?.quantity ?? 0 : 0
            if products[delivery.product, default: 0] - reserved < delivery.quantity {
                return "Pack spare \(delivery.product.name). Your story cargo is reserved."
            }
        case .rest:
            break
        }
        return nil
    }

    @discardableResult
    mutating func perform(_ action: RelayAction) -> String {
        if let rejection = rejection(for: action) { return rejection }
        switch action {
        case let .buy(supply):
            cash -= supply.price
            supplies[supply, default: 0] += 1
            return "Packed \(supply.name)."
        case let .sellSupply(supply):
            supplies[supply, default: 0] -= 1
            cash += supply.price / 2
            return "Traded one \(supply.name)."
        case let .sellProduct(product):
            products[product, default: 0] -= 1
            cash += product.recipe.reduce(0) { $0 + $1.0.price * $1.1 } / 2
            return "Traded one \(product.name)."
        case let .craft(product):
            for (supply, count) in product.recipe { supplies[supply, default: 0] -= count }
            products[product, default: 0] += 1
            work += 1
            return "Packed \(product.name)."
        case .upgrade:
            cash -= Self.upgradeCost
            upgraded = true
            return "Workbench upgraded. Two extra builds each shift."
        case .hire:
            cash -= Self.hireCost
            assistant = true
            return "Rook joined the crew. Two extra builds each shift."
        case let .deliver(site):
            guard let contract else { return "No story delivery is due here." }
            products[contract.product, default: 0] -= contract.quantity
            cash += contract.reward
            stage += 1
            return finished ? "The coast can hear us. Campaign complete." : "\(site.resident) paid \(contract.reward) credits."
        case let .bonus(site):
            guard let delivery = bonus(at: site) else { return "No order available this shift." }
            products[delivery.product, default: 0] -= delivery.quantity
            cash += delivery.reward
            completedJobs += 1
            lastBonusDay[site] = day
            return "Order delivered. +\(delivery.reward) credits."
        case let .delegate(site):
            guard let delivery = bonus(at: site) else { return "No order available this shift." }
            perform(.bonus(site))
            return "Rook delivered the order to \(site.name). +\(delivery.reward) credits."
        case .rest:
            day += 1
            work = 0
            // The harbor cooperative replenishes basic stock each shift.
            let kit: [(Supply, Int)] = [(.cable, 2), (.filter, 1), (.cell, 1)]
            for (supply, count) in kit {
                supplies[supply, default: 0] += min(count, Self.carryLimit - cargoCount)
            }
            return "Shift \(day). The co-op left spare materials at the bench."
        }
    }
}
