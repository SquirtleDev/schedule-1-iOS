import Foundation

enum Site: String, CaseIterable, Codable {
    case workshop, supply, clinic, pumping, tower, park, service, precinct

    var name: String {
        switch self {
        case .workshop: "Room 6"
        case .supply: "Fenn’s Hardware"
        case .clinic: "Blue Hour Motel"
        case .pumping: "Spin Cycle"
        case .tower: "Freight Annex"
        case .park: "Foundry Park"
        case .service: "Juniper Fuel"
        case .precinct: "Town Patrol"
        }
    }

    var location: (Float, Float) {
        switch self {
        case .workshop: (-13, 10)
        case .supply: (13, 10)
        case .clinic: (-13, -10)
        case .pumping: (13, -10)
        case .tower: (0, -27)
        case .park: (-16, 0)
        case .service: (16, 21)
        case .precinct: (18, -21)
        }
    }

    var resident: String {
        switch self {
        case .workshop: "June"
        case .supply: "Fenn"
        case .clinic: "Val"
        case .pumping: "Margo"
        case .tower: "Dex"
        case .park: "Park noticeboard"
        case .service: "Lou"
        case .precinct: "Public desk"
        }
    }
}

enum Item: String, Codable, CaseIterable, Identifiable {
    case emberSeed, fizzDust, sleeve, glimmer, fizz, selectGlimmer, selectFizz

    var id: String { rawValue }
    var name: String {
        switch self {
        case .emberSeed: "Ember seed"
        case .fizzDust: "Fizz dust"
        case .sleeve: "Blank sleeve"
        case .glimmer: "Glimmer"
        case .fizz: "Moon Fizz"
        case .selectGlimmer: "Select Glimmer"
        case .selectFizz: "Select Moon Fizz"
        }
    }
    var icon: String {
        switch self {
        case .emberSeed: "sparkle"
        case .fizzDust: "moon.stars"
        case .sleeve: "envelope"
        case .glimmer, .selectGlimmer: "diamond.fill"
        case .fizz, .selectFizz: "moon.fill"
        }
    }
    var price: Int {
        switch self {
        case .emberSeed: 7
        case .fizzDust: 12
        case .sleeve: 2
        case .glimmer: 13
        case .fizz: 20
        case .selectGlimmer: 17
        case .selectFizz: 24
        }
    }
    var retail: Bool { self == .emberSeed || self == .fizzDust || self == .sleeve }
    var description: String {
        switch self {
        case .emberSeed: "A fictional charge for the Glimmer machine."
        case .fizzDust: "An imaginary shimmer used by the Moon Fizz machine."
        case .sleeve: "Used to seal one unit of finished stock."
        default: "Packaged fictional contraband. Check orders before selling spare stock."
        }
    }
}

enum Recipe: String, Codable, CaseIterable, Identifiable {
    case glimmer, fizz
    var id: String { rawValue }
    var name: String { self == .glimmer ? "Glimmer" : "Moon Fizz" }
    var material: Item { self == .glimmer ? .emberSeed : .fizzDust }
    var minutes: Int { self == .glimmer ? 10 : 20 }
    var units: Int { self == .glimmer ? 2 : 3 }
    func output(select: Bool) -> Item {
        if self == .glimmer { return select ? .selectGlimmer : .glimmer }
        return select ? .selectFizz : .fizz
    }
}

enum Pocket: String, CaseIterable, Codable {
    case bag, stash, ground, trunk
    var name: String {
        switch self {
        case .bag: "Bag"
        case .stash: "Room storage"
        case .ground: "Floor crate"
        case .trunk: "Vehicle cargo"
        }
    }
    var capacity: Int {
        switch self {
        case .bag: 28
        case .stash: 100
        case .ground: 40
        case .trunk: 55
        }
    }
}

enum Property: String, Codable, CaseIterable, Identifiable {
    case room, backroom, annex
    var id: String { rawValue }
    var name: String {
        switch self {
        case .room: "Room 6"
        case .backroom: "Spin Cycle backroom"
        case .annex: "Freight Annex"
        }
    }
    var price: Int { self == .room ? 0 : (self == .backroom ? 95 : 250) }
    var grid: Int { self == .room ? 3 : (self == .backroom ? 4 : 5) }
}

struct Fixture: Codable, Equatable, Identifiable {
    enum Kind: String, Codable, CaseIterable {
        case station, locker, chair
        var price: Int { self == .station ? 48 : (self == .locker ? 15 : 8) }
    }
    let id: Int
    let kind: Kind
    var x: Int
    var y: Int
    var turns: Int
}

enum Customer: String, Codable, CaseIterable, Identifiable {
    case val, margo, dex
    var id: String { rawValue }
    var name: String { rawValue.capitalized }
    var home: Site { self == .val ? .clinic : (self == .margo ? .pumping : .tower) }
    var recipe: Recipe { self == .val ? .glimmer : .fizz }
    var unlock: Int { self == .val ? 0 : (self == .margo ? 1 : 4) }
    var quote: String {
        switch self {
        case .val: "Room 9, beside the ice machine. I’ll buy two. If you hear the machine talking back, that’s normal."
        case .margo: "I close the laundromat at eight. Bring Moon Fizz. The washing machines can wait."
        case .dex: "Meet me at the freight office. I only buy in batches. My pockets are very organized."
        }
    }
}

struct Order: Codable, Equatable, Identifiable {
    let id: Int
    let customer: Customer
    let quantity: Int
    var payout: Int
    var deadline: Int?
    var countered = false
    var read = false
    var accepted: Bool { deadline != nil }
}

struct Batch: Codable, Equatable, Identifiable {
    let id: Int
    let recipe: Recipe
    let finish: Int
    let count: Int
    let select: Bool
    let automated: Bool
}

struct ChatEntry: Codable, Equatable, Identifiable {
    let id: Int
    let minute: Int
    let text: String
}

enum Difficulty: Int, Codable, CaseIterable {
    case relaxed, standard, risky
    var title: String { ["Relaxed", "Standard", "High risk"][rawValue] }
}

enum Command {
    case buy(Item, Int), sell(Item), transfer(Item, Int, Pocket, Pocket)
    case start(Recipe), pack(Int), service, tune
    case read(Customer), accept(Customer), counter(Customer), deliver(Site, Customer)
    case deposit(Int), withdraw(Int)
    case acquire(Property), place(Property, Fixture.Kind, Int, Int), move(Property, Int, Int, Int), rotate(Property, Int)
    case hire, assign(Recipe?), wait(Int), rest, purchaseVan, setDifficulty(Difficulty), starterCredit
}

struct Campaign: Codable, Equatable {
    private(set) var cash = 26
    private(set) var bank = 0
    private(set) var revenue = 0
    private(set) var expenses = 0
    private(set) var sales = 0
    private(set) var minute = 8 * 60
    private(set) var inventory: [Pocket: [Item: Int]] = [
        .bag: [.emberSeed: 1, .sleeve: 2]
    ]
    private(set) var orders: [Customer: Order] = [:]
    private(set) var opinions: [Customer: Int] = [:]
    private(set) var completedByCustomer: [Customer: Int] = [:]
    private(set) var lastSale: [Customer: Int] = [:]
    private(set) var batches: [Batch] = []
    private(set) var properties: [Property: [Fixture]] = [.room: []]
    private(set) var employee = false
    private(set) var assignment: Recipe?
    private(set) var workerPaid = false
    private(set) var van = false
    private(set) var tuned = false
    private(set) var condition = 100
    private(set) var heat = 0
    private(set) var difficulty = Difficulty.standard
    private(set) var nextID = 1
    private(set) var expired = 0
    private(set) var messages: [Customer: [ChatEntry]] = [:]
    private(set) var lastStarterCredit = 0

    init() { refreshOrders() }

    var day: Int { minute / 1440 + 1 }
    var hour: Int { minute % 1440 / 60 }
    var shopOpen: Bool { (8..<23).contains(hour) }
    var time: String { String(format: "%02d:%02d", hour, minute % 60) }
    var storyComplete: Bool { sales >= 8 && allCustomersServed && properties[.annex] != nil }
    var allCustomersServed: Bool { Customer.allCases.allSatisfy { completedByCustomer[$0, default: 0] > 0 } }
    var unread: Int { orders.values.filter { !$0.read }.count }
    var bagTotal: Int { count(in: .bag) }
    var inventoryValue: Int {
        inventory.values.reduce(0) { total, contents in
            total + contents.reduce(0) { $0 + $1.key.price * $1.value }
        }
    }
    var productionSlots: Int { min(4, 1 + properties.values.flatMap { $0 }.filter { $0.kind == .station }.count) }
    var nextOrder: Order? {
        sortedOrders.first { $0.accepted }
            ?? sortedOrders.first { completedByCustomer[$0.customer, default: 0] == 0 }
            ?? sortedOrders.first
    }
    var sortedOrders: [Order] { Customer.allCases.compactMap { orders[$0] } }
    var chapter: String {
        if storyComplete { return "Bellwether after hours" }
        if sales == 0 { return "A key and twenty-six dollars" }
        if sales < 4 { return "Word gets around" }
        return "Somebody’s keeping score"
    }
    var objective: String {
        if storyComplete { return "The annex is yours. Keep trading, building, and hiring out deliveries." }
        if sales >= 8 && allCustomersServed { return "Lease the Freight Annex from Phone → Properties." }
        if let order = nextOrder {
            if !order.accepted { return "Open the phone and accept \(order.customer.name)’s offer." }
            if stock(order.customer.recipe, in: .bag) >= order.quantity {
                return "Bring \(order.quantity) × \(order.customer.recipe.name) to \(order.customer.home.name)."
            }
            if batches.contains(where: { $0.recipe == order.customer.recipe && !$0.automated }) {
                return "Check the machine at Room 6. Wait for the timer, then pack the batch."
            }
            return "Start a \(order.customer.recipe.name) batch at Room 6. Buy supplies from Fenn when needed."
        }
        return "Wait a few minutes for new offers."
    }

    func amount(_ item: Item, in pocket: Pocket = .bag) -> Int { inventory[pocket]?[item, default: 0] ?? 0 }
    func count(in pocket: Pocket) -> Int { inventory[pocket]?.values.reduce(0, +) ?? 0 }
    func capacity(of pocket: Pocket) -> Int {
        pocket == .stash ? pocket.capacity + 20 * properties.values.flatMap { $0 }.filter { $0.kind == .locker }.count : pocket.capacity
    }
    func stock(_ recipe: Recipe, in pocket: Pocket) -> Int {
        amount(recipe.output(select: false), in: pocket) + amount(recipe.output(select: true), in: pocket)
    }
    func ready(_ batch: Batch) -> Bool { minute >= batch.finish }

    private mutating func change(_ item: Item, in pocket: Pocket, by value: Int) {
        let quantity = amount(item, in: pocket) + value
        inventory[pocket, default: [:]][item] = quantity == 0 ? nil : quantity
        if inventory[pocket]?.isEmpty == true { inventory.removeValue(forKey: pocket) }
    }
    private mutating func charge(_ value: Int) { cash -= value; expenses += value }
    private mutating func earn(_ value: Int) { cash += value; revenue += value }
    private mutating func makeID() -> Int { defer { nextID += 1 }; return nextID }

    private mutating func log(_ customer: Customer, _ text: String) {
        let entry = ChatEntry(id: makeID(), minute: minute, text: text)
        messages[customer, default: []].append(entry)
        if messages[customer, default: []].count > 24 { messages[customer]?.removeFirst() }
    }

    private mutating func refreshOrders() {
        for customer in Customer.allCases where sales >= customer.unlock && orders[customer] == nil {
            if let last = lastSale[customer], minute - last < 35 { continue }
            let count = customer == .dex ? 3 : 2
            let basic = customer == .val ? 46 : (customer == .margo ? 64 : 103)
            let payout = basic + min(12, opinions[customer, default: 0] * 3)
            orders[customer] = Order(id: makeID(), customer: customer, quantity: count, payout: payout)
            log(customer, "\(customer.name) offered $\(payout) for \(count) × \(customer.recipe.name).")
        }
    }

    private mutating func advance(to target: Int) {
        // Minute ticks ensure overnight wages and automation match a sequence of normal world updates.
        guard target > minute else { return }
        while minute < target {
            minute += 1
            if minute % 1440 == 0 && employee {
                workerPaid = cash >= 12
                if workerPaid { charge(12) }
            }
            if minute % 15 == 0 { heat = max(0, heat - 3) }
            for customer in Customer.allCases {
                if let deadline = orders[customer]?.deadline, minute > deadline {
                    opinions[customer] = max(0, opinions[customer, default: 0] - 1)
                    orders.removeValue(forKey: customer)
                    lastSale[customer] = minute - 20
                    expired += 1
                    log(customer, "The delivery window expired. A new offer can arrive later.")
                }
            }
            automate()
            refreshOrders()
        }
    }

    private mutating func automate() {
        guard employee, workerPaid, let assignment else { return }
        if let batch = batches.first(where: { $0.automated }) {
            guard ready(batch), amount(.sleeve, in: .stash) >= batch.count,
                  count(in: .stash) <= capacity(of: .stash) else { return }
            change(.sleeve, in: .stash, by: -batch.count)
            change(batch.recipe.output(select: batch.select), in: .stash, by: batch.count)
            batches.removeAll { $0.id == batch.id }
        }
        if batches.count < productionSlots && amount(assignment.material, in: .stash) > 0 && condition >= 10 {
            createBatch(assignment, from: .stash, automated: true)
        }
    }

    private mutating func createBatch(_ recipe: Recipe, from pocket: Pocket, automated: Bool) {
        change(recipe.material, in: pocket, by: -1)
        let quality = tuned && condition >= 40
        condition -= 10
        let speed = tuned ? 5 : 0
        batches.append(Batch(id: makeID(), recipe: recipe, finish: minute + recipe.minutes - speed,
                             count: recipe.units, select: quality, automated: automated))
    }

    func issue(_ command: Command) -> String? {
        switch command {
        case let .buy(item, n):
            if !shopOpen { return "Suppliers open 08:00–23:00. Sleep at your room to reach opening time." }
            guard item.retail, n > 0, n <= 10 else { return "That product isn’t on the shelf." }
            if item == .fizzDust && sales == 0 { return "Complete Val’s first order to unlock Fizz dust." }
            if cash < item.price * n { return "Not enough cash." }
            if count(in: .bag) + n > capacity(of: .bag) { return "Your bag is full." }
        case let .sell(item):
            if !shopOpen { return "Fenn’s is open 08:00–23:00." }
            if amount(item) == 0 { return "There’s none in your bag." }
        case let .transfer(item, n, from, to):
            if n <= 0 || from == to || n > amount(item, in: from) { return "Invalid transfer." }
            if (from == .trunk || to == .trunk) && !van { return "Buy a cargo van first." }
            if n > capacity(of: to) - count(in: to) { return "\(to.name) is full." }
        case let .start(recipe):
            if recipe == .fizz && sales == 0 { return "Val’s first sale unlocks Moon Fizz." }
            if batches.count >= productionSlots { return "All processing stations are occupied." }
            if condition < 10 { return "Service the machine first." }
            if amount(recipe.material) < 1 { return "Buy \(recipe.material.name) at Fenn’s." }
        case let .pack(id):
            guard let batch = batches.first(where: { $0.id == id && !$0.automated }) else { return "That batch is unavailable." }
            if !ready(batch) { return "Ready in \(batch.finish - minute) minutes." }
            if amount(.sleeve) < batch.count { return "Pack \(batch.count) blank sleeves in your bag." }
        case .service:
            if condition == 100 { return "The machine is serviced." }
            if cash < 8 { return "Servicing costs $8." }
        case .tune:
            if tuned { return "The machine is already tuned." }
            if cash < 44 { return "Tuning costs $44." }
        case let .read(customer):
            if orders[customer] == nil { return "No current conversation." }
        case let .accept(customer):
            guard let order = orders[customer], !order.accepted else { return "There’s no offer to accept." }
            if order.quantity < 1 { return "This offer is invalid." }
        case let .counter(customer):
            guard let order = orders[customer], !order.accepted, !order.countered else { return "You already have the final quote." }
        case let .deliver(site, customer):
            guard site == customer.home, let order = orders[customer], order.accepted else { return "No delivery is due here." }
            if stock(customer.recipe, in: .bag) < order.quantity { return "Bring \(order.quantity) × \(customer.recipe.name) in your bag." }
        case let .deposit(n):
            if n <= 0 || n > cash { return "Not enough cash." }
        case let .withdraw(n):
            if n <= 0 || n > bank { return "Not enough in the bank." }
        case let .acquire(property):
            if properties[property] != nil { return "You already lease this space." }
            if property == .annex && sales < 4 { return "Make four sales to unlock the annex." }
            if cash < property.price { return "Not enough cash." }
        case let .place(property, kind, x, y):
            guard let fixtures = properties[property] else { return "Lease the property first." }
            if cash < kind.price { return "Not enough cash." }
            if !validTile(property, x, y) || fixtures.contains(where: { $0.x == x && $0.y == y }) { return "That tile is occupied or outside the room." }
        case let .move(property, id, x, y):
            guard let fixtures = properties[property], fixtures.contains(where: { $0.id == id }) else { return "Fixture unavailable." }
            if !validTile(property, x, y) || fixtures.contains(where: { $0.id != id && $0.x == x && $0.y == y }) {
                return "That tile is occupied or outside the room."
            }
        case let .rotate(property, id):
            if properties[property]?.contains(where: { $0.id == id }) != true { return "Fixture unavailable." }
        case .hire:
            if employee { return "June is already on payroll." }
            if sales < 2 || cash < 55 { return "Hire June after two sales with $55 cash." }
        case let .assign(recipe):
            if !employee { return "Hire June first." }
            if recipe != nil && !workerPaid { return "June is off shift. Fund tomorrow’s $12 wages and rest." }
        case let .wait(n):
            if n < 1 || n > 60 { return "Choose a shorter wait." }
        case .purchaseVan:
            if van { return "You own the van." }
            if sales < 3 || cash < 120 { return "Requires three sales and $120 cash." }
        case .starterCredit:
            if lastStarterCredit == day || cash + bank >= 11 { return "June offers one emergency advance per day when funds run low." }
        case .rest, .setDifficulty:
            break
        }
        return nil
    }

    private func validTile(_ property: Property, _ x: Int, _ y: Int) -> Bool {
        (0..<property.grid).contains(x) && (0..<property.grid).contains(y)
    }

    @discardableResult
    mutating func perform(_ command: Command) -> String {
        if let issue = issue(command) { return issue }
        switch command {
        case let .buy(item, n):
            charge(item.price * n)
            change(item, in: .bag, by: n)
            return "Bought \(n) × \(item.name)."
        case let .sell(item):
            change(item, in: .bag, by: -1)
            earn(max(1, item.price / 2))
            return "Sold one \(item.name)."
        case let .transfer(item, n, from, to):
            change(item, in: from, by: -n)
            change(item, in: to, by: n)
            return "Moved \(n) × \(item.name) to \(to.name)."
        case let .start(recipe):
            createBatch(recipe, from: .bag, automated: false)
            return "\(recipe.name) batch started."
        case let .pack(id):
            guard let batch = batches.first(where: { $0.id == id }) else { return "Batch unavailable." }
            change(.sleeve, in: .bag, by: -batch.count)
            change(batch.recipe.output(select: batch.select), in: .bag, by: batch.count)
            batches.removeAll { $0.id == id }
            return "Packed \(batch.count) × \(batch.recipe.name)."
        case .service:
            charge(8)
            condition = 100
            return "Machine serviced."
        case .tune:
            charge(44)
            tuned = true
            return "Tuning improves quality and processing speed."
        case let .read(customer):
            orders[customer]?.read = true
            return customer.quote
        case let .accept(customer):
            orders[customer]?.deadline = minute + 180
            orders[customer]?.read = true
            log(customer, "You accepted the order. Deliver within three game hours.")
            return "Meet \(customer.name) at \(customer.home.name)."
        case let .counter(customer):
            let bonus = opinions[customer, default: 0] > 0 ? 10 : 4
            orders[customer]?.payout += bonus
            orders[customer]?.countered = true
            orders[customer]?.read = true
            log(customer, "\(customer.name) raised the offer by $\(bonus).")
            return "\(customer.name) added $\(bonus)."
        case let .deliver(_, customer):
            guard let order = orders.removeValue(forKey: customer) else { return "Order unavailable." }
            let recipe = customer.recipe
            let basic = min(order.quantity, amount(recipe.output(select: false)))
            let premium = order.quantity - basic
            change(recipe.output(select: false), in: .bag, by: -basic)
            change(recipe.output(select: true), in: .bag, by: -premium)
            let paid = order.payout + 4 * premium
            earn(paid)
            log(customer, "Order delivered. \(customer.name) paid $\(paid).")
            sales += 1
            completedByCustomer[customer, default: 0] += 1
            opinions[customer, default: 0] += 1 + min(1, premium)
            lastSale[customer] = minute
            heat = min(125, heat + (difficulty == .relaxed ? 6 : (difficulty == .standard ? 17 : 26)))
            refreshOrders()
            if heat >= 100 {
                let fine = min(cash, difficulty == .risky ? 35 : 20)
                charge(fine)
                heat = 32
                return "Sale paid $\(paid). Town patrol charged $\(fine), and your operation stays open."
            }
            return "\(customer.name) paid $\(paid)."
        case let .deposit(n):
            cash -= n; bank += n
            return "Deposited $\(n)."
        case let .withdraw(n):
            bank -= n; cash += n
            return "Withdrew $\(n)."
        case let .acquire(property):
            charge(property.price)
            properties[property] = []
            return "Leased \(property.name)."
        case let .place(property, kind, x, y):
            charge(kind.price)
            let fixture = Fixture(id: makeID(), kind: kind, x: x, y: y, turns: 0)
            properties[property, default: []].append(fixture)
            return "Placed \(kind.rawValue)."
        case let .move(property, id, x, y):
            if let index = properties[property]?.firstIndex(where: { $0.id == id }) {
                properties[property]?[index].x = x
                properties[property]?[index].y = y
            }
            return "Fixture moved."
        case let .rotate(property, id):
            if let index = properties[property]?.firstIndex(where: { $0.id == id }),
               let fixture = properties[property]?[index] {
                properties[property]?[index].turns = (fixture.turns + 1) % 4
            }
            return "Fixture rotated."
        case .hire:
            charge(55)
            employee = true
            workerPaid = true
            return "June joined. Stock the room storage and assign a recipe."
        case let .assign(recipe):
            assignment = recipe
            automate()
            return recipe.map { "June is assigned to \($0.name)." } ?? "June’s assignment is paused."
        case let .wait(n):
            advance(to: minute + n)
            return "It’s now \(time)."
        case .rest:
            advance(to: ((minute / 1440) + 1) * 1440 + 480)
            return "Day \(day). June checks payroll at midnight."
        case .purchaseVan:
            charge(120)
            van = true
            return "Cargo van purchased. Vehicle storage is now available."
        case .starterCredit:
            cash += 11
            lastStarterCredit = day
            return "June advanced you $11 for fresh supplies."
        case let .setDifficulty(value):
            difficulty = value
            return "\(value.title) risk selected."
        }
    }

    var isValid: Bool {
        guard (0...100_000_000).contains(cash), (0...100_000_000).contains(bank),
              (0...100_000_000).contains(revenue), (0...100_000_000).contains(expenses),
              (0...1_000_000).contains(sales), minute >= 0,
              minute < 144_000_000, (0...100).contains(condition), (0...125).contains(heat),
              properties[.room] != nil, nextID > 0 else { return false }
        for pocket in Pocket.allCases {
            let contents = Array(inventory[pocket, default: [:]].values)
            if contents.contains(where: { $0 <= 0 || $0 > 500 }) || contents.reduce(0, +) > capacity(of: pocket) { return false }
        }
        for (property, fixtures) in properties {
            if fixtures.contains(where: { !validTile(property, $0.x, $0.y) || !(0..<4).contains($0.turns) }) { return false }
            if Set(fixtures.map { $0.x + $0.y * property.grid }).count != fixtures.count { return false }
        }
        let ids = batches.map(\.id) + orders.values.map(\.id) + properties.values.flatMap { $0 }.map(\.id)
            + messages.values.flatMap { $0 }.map(\.id)
        return Set(ids).count == ids.count && ids.allSatisfy { $0 > 0 && $0 < nextID }
            && completedByCustomer.values.allSatisfy { (0...sales).contains($0) }
            && completedByCustomer.values.reduce(0, +) == sales
            && batches.allSatisfy { (1...3).contains($0.count) }
            && orders.allSatisfy { $0.key == $0.value.customer && (1...3).contains($0.value.quantity) && $0.value.payout > 0 }
    }
}
