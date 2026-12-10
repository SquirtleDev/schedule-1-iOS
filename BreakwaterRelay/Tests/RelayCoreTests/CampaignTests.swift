import Foundation
import XCTest
@testable import RelayCore

final class CampaignTests: XCTestCase {
    func testStoryRouteFromNothingThroughEightSalesToAnnex() throws {
        var game = Campaign()
        for _ in 0..<6 { try sellToVal(&game) }
        try sell(&game, customer: .margo)
        try sell(&game, customer: .dex)
        XCTAssertEqual(game.sales, 8)
        XCTAssertGreaterThanOrEqual(game.cash, Property.annex.price)
        XCTAssertNil(game.issue(.acquire(.annex)))
        game.perform(.acquire(.annex))
        XCTAssertTrue(game.storyComplete)
        XCTAssertTrue(game.isValid)
    }

    private func sellToVal(_ game: inout Campaign) throws {
        try sell(&game, customer: .val)
    }

    private func sell(_ game: inout Campaign, customer: Customer) throws {
        if game.orders[customer] == nil { game.perform(.wait(35)) }
        XCTAssertNil(game.issue(.accept(customer)))
        game.perform(.accept(customer))
        let order = try XCTUnwrap(game.orders[customer])
        let recipe = customer.recipe
        if game.stock(recipe, in: .bag) < order.quantity {
            if game.amount(recipe.material) == 0 { game.perform(.buy(recipe.material, 1)) }
            if game.amount(.sleeve) < recipe.units { game.perform(.buy(.sleeve, recipe.units - game.amount(.sleeve))) }
            game.perform(.start(recipe))
            let batch = try XCTUnwrap(game.batches.last)
            game.perform(.wait(recipe.minutes))
            XCTAssertNil(game.issue(.pack(batch.id)))
            game.perform(.pack(batch.id))
        }
        XCTAssertNil(game.issue(.deliver(customer.home, customer)))
        game.perform(.deliver(customer.home, customer))
    }

    func testInvalidTransfersAndBatchActionsAreAtomic() throws {
        var game = Campaign()
        let initial = game
        for action: Command in [.transfer(.emberSeed, -1, .bag, .stash), .transfer(.emberSeed, 2, .bag, .stash),
                                .transfer(.emberSeed, 1, .bag, .trunk), .withdraw(10), .buy(.emberSeed, Int.max),
                                .deliver(.clinic, .val), .pack(99), .place(.annex, .chair, 0, 0)] {
            XCTAssertNotNil(game.issue(action))
            game.perform(action)
            XCTAssertEqual(game, initial)
        }
        game.perform(.transfer(.emberSeed, 1, .bag, .stash))
        XCTAssertEqual(game.amount(.emberSeed, in: .stash), 1)
        XCTAssertEqual(game.amount(.emberSeed), 0)
        game.perform(.transfer(.emberSeed, 1, .stash, .bag))
        XCTAssertEqual(game, initial)
        game.perform(.start(.glimmer))
        let batch = try XCTUnwrap(game.batches.first)
        XCTAssertNotNil(game.issue(.pack(batch.id)))
        game.perform(.wait(10))
        game.perform(.pack(batch.id))
        XCTAssertEqual(game.amount(.glimmer), 2)
        let packed = game
        game.perform(.pack(batch.id))
        XCTAssertEqual(game, packed)
    }

    func testOfferExpirationAndLocation() {
        var game = Campaign()
        game.perform(.counter(.val))
        XCTAssertEqual(game.orders[.val]?.payout, 50)
        XCTAssertNotNil(game.issue(.counter(.val)))
        game.perform(.accept(.val))
        XCTAssertNotNil(game.issue(.deliver(.tower, .val)))
        for _ in 0..<4 { game.perform(.wait(60)) }
        XCTAssertEqual(game.expired, 1)
        XCTAssertEqual(game.orders[.val]?.accepted, false)
        XCTAssertEqual(game.sales, 0)
    }

    func testWorkerUsesStorageAndSleevesAndPaysLaterWages() throws {
        var game = Campaign()
        try sellToVal(&game)
        try sellToVal(&game)
        game.perform(.hire)
        XCTAssertTrue(game.employee)
        game.perform(.buy(.emberSeed, 1))
        game.perform(.buy(.sleeve, 2))
        game.perform(.transfer(.emberSeed, 1, .bag, .stash))
        game.perform(.transfer(.sleeve, 2, .bag, .stash))
        game.perform(.assign(.glimmer))
        XCTAssertEqual(game.batches.first?.automated, true)
        game.perform(.wait(10))
        XCTAssertEqual(game.amount(.glimmer, in: .stash), 2)
        XCTAssertEqual(game.amount(.sleeve, in: .stash), 0)
        XCTAssertEqual(game.amount(.glimmer), 0)
        let cash = game.cash
        game.perform(.rest)
        XCTAssertEqual(game.cash, cash - 12)
        XCTAssertEqual(game.day, 2)
        XCTAssertTrue(game.workerPaid)
    }

    func testLayoutMoveRotationAndCollision() throws {
        var game = Campaign()
        game.perform(.place(.room, .chair, 0, 0))
        let chair = try XCTUnwrap(game.properties[.room]?.first)
        XCTAssertNotNil(game.issue(.place(.room, .chair, 0, 0)))
        game.perform(.rotate(.room, chair.id))
        game.perform(.move(.room, chair.id, 2, 2))
        XCTAssertEqual(game.properties[.room]?.first?.turns, 1)
        XCTAssertEqual(game.properties[.room]?.first?.x, 2)
        XCTAssertNotNil(game.issue(.move(.room, chair.id, 3, 2)))
    }

    func testBankReconcilesWithoutChangingRevenue() {
        var game = Campaign()
        game.perform(.deposit(10))
        XCTAssertEqual(game.cash, 16)
        XCTAssertEqual(game.bank, 10)
        XCTAssertEqual(game.revenue, 0)
        game.perform(.withdraw(10))
        XCTAssertEqual(game, Campaign())
    }

    func testShopHoursAndEmergencyAdvance() {
        var game = Campaign()
        game.perform(.buy(.emberSeed, 3))
        XCTAssertEqual(game.cash, 5)
        XCTAssertNil(game.issue(.starterCredit))
        game.perform(.starterCredit)
        XCTAssertEqual(game.cash, 16)
        XCTAssertNotNil(game.issue(.starterCredit))
        for _ in 0..<15 { game.perform(.wait(60)) }
        XCTAssertFalse(game.shopOpen)
        XCTAssertNotNil(game.issue(.buy(.sleeve, 1)))
        game.perform(.rest)
        XCTAssertTrue(game.shopOpen)
    }

    func testVehicleStorageAndPoseRoundTrip() throws {
        var game = Campaign()
        for _ in 0..<4 { try sellToVal(&game) }
        game.perform(.purchaseVan)
        XCTAssertTrue(game.van)
        game.perform(.buy(.sleeve, 1))
        game.perform(.transfer(.sleeve, 1, .bag, .trunk))
        let save = RunSnapshot(campaign: game, x: -13, z: 12.4, yaw: 0, vehicle: VanPose(x: 7, z: 17, yaw: 0.4))
        XCTAssertTrue(save.isValid)
        XCTAssertEqual(try JSONDecoder().decode(RunSnapshot.self, from: JSONEncoder().encode(save)), save)
        XCTAssertEqual(save.campaign.amount(.sleeve, in: .trunk), 1)
    }

    func testVehicleForwardReverseAndCollision() {
        let start = VanPose(x: 0, z: 0, yaw: 0)
        let forward = start.step(speed: 5, steer: 0, seconds: 0.1) { _ in true }
        XCTAssertEqual(forward.pose.z, -0.5, accuracy: 0.001)
        XCTAssertFalse(forward.blocked)
        let reverse = forward.pose.step(speed: -5, steer: 0, seconds: 0.1) { _ in true }
        XCTAssertEqual(reverse.pose, start)
        XCTAssertTrue(start.step(speed: 5, steer: 1, seconds: 0.1) { _ in false }.blocked)
        XCTAssertTrue(VanPose(x: 0, z: -31.9, yaw: 0).step(speed: 5, steer: 0, seconds: 0.1) { _ in true }.blocked)
    }

    func testAtomicSaveCorruptionBackupRecoveryAndInvalidWrite() throws {
        let directory = FileManager.default.temporaryDirectory.appendingPathComponent(UUID().uuidString)
        defer { try? FileManager.default.removeItem(at: directory) }
        let store = SaveStore(directory: directory)
        var snapshot = RunSnapshot(campaign: Campaign(), x: -13, z: 12, yaw: 0)
        let first = snapshot
        try store.write(snapshot)
        snapshot.campaign.perform(.deposit(10))
        try store.write(snapshot)
        XCTAssertEqual(store.load()?.snapshot, snapshot)
        var invalid = snapshot
        invalid.x = 100
        XCTAssertThrowsError(try store.write(invalid))
        XCTAssertEqual(store.load()?.snapshot, snapshot)
        try Data("corrupt".utf8).write(to: directory.appendingPathComponent("active.json"))
        XCTAssertEqual(store.load()?.snapshot, first)
        XCTAssertEqual(store.load()?.recovered, true)
        try store.write(snapshot)
        XCTAssertEqual(store.load()?.snapshot, snapshot)
    }
}
