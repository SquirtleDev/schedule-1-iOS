import Foundation
import XCTest
@testable import RelayCore

final class CampaignTests: XCTestCase {
    func testStoryCanBeCompletedAndRoundTripsThroughSave() throws {
        var campaign = Campaign()
        for contract in Contract.campaign {
            XCTAssertEqual(campaign.contract?.id, contract.id)
            for _ in 0..<contract.quantity {
                if campaign.work == campaign.capacity { campaign.perform(.rest) }
                for (supply, count) in contract.product.recipe {
                    while campaign.supplies[supply, default: 0] < count {
                        guard campaign.canPerform(.buy(supply)) else {
                            return XCTFail("Campaign ran out of credits in \(contract.id)")
                        }
                        campaign.perform(.buy(supply))
                    }
                }
                XCTAssertTrue(campaign.canPerform(.craft(contract.product)))
                campaign.perform(.craft(contract.product))
            }
            XCTAssertTrue(campaign.canPerform(.deliver(contract.site)))
            campaign.perform(.deliver(contract.site))
            let save = try JSONEncoder().encode(campaign)
            XCTAssertEqual(try JSONDecoder().decode(Campaign.self, from: save), campaign)
        }
        XCTAssertTrue(campaign.finished)
        XCTAssertNil(campaign.contract)
        XCTAssertEqual(campaign.reputation, 24)
    }

    func testRejectedActionsDoNotChangeState() {
        var campaign = Campaign()
        let initial = campaign
        for action: RelayAction in [.deliver(.clinic), .deliver(.tower), .craft(.beacon), .hire, .upgrade] {
            XCTAssertFalse(campaign.canPerform(action))
            XCTAssertFalse(campaign.perform(action).isEmpty)
            XCTAssertEqual(campaign, initial)
        }
    }

    func testShiftSuppliesKeepRecoveryPossibleWithoutExceedingBagLimit() {
        var campaign = Campaign()
        for _ in 0..<20 { campaign.perform(.rest) }
        XCTAssertEqual(campaign.cargoCount, Campaign.carryLimit)
        XCTAssertGreaterThanOrEqual(campaign.supplies[.cell, default: 0], 2)
        XCTAssertFalse(campaign.canPerform(.buy(.cell)))
        campaign.perform(.craft(.beacon))
        XCTAssertLessThan(campaign.cargoCount, Campaign.carryLimit)
        let cash = campaign.cash
        campaign.perform(.sellProduct(.beacon))
        XCTAssertGreaterThan(campaign.cash, cash)
        XCTAssertEqual(campaign.products[.beacon], 0)
    }

    func testShiftCapacityRejectsAnExtraBuildAndResetsOnRest() {
        var campaign = Campaign()
        for _ in 0..<5 { campaign.perform(.rest) }
        for _ in 0..<5 { campaign.perform(.craft(.repair)) }
        XCTAssertEqual(campaign.work, campaign.capacity)
        let before = campaign
        campaign.perform(.craft(.repair))
        XCTAssertEqual(campaign, before)
        campaign.perform(.rest)
        XCTAssertTrue(campaign.canPerform(.craft(.repair)))
    }

    func testWorkLimitUpgradesAndDailyOrders() {
        var campaign = Campaign()
        campaign.perform(.craft(.repair))
        campaign.perform(.deliver(.clinic))
        campaign.perform(.upgrade)
        XCTAssertEqual(campaign.capacity, 7)
        campaign.perform(.rest)
        campaign.perform(.rest)
        for _ in 0..<2 { campaign.perform(.buy(.filter)) }
        for _ in 0..<2 { campaign.perform(.craft(.water)) }
        XCTAssertTrue(campaign.canPerform(.deliver(.pumping)))
        campaign.perform(.deliver(.pumping))
        campaign.perform(.hire)
        XCTAssertEqual(campaign.capacity, 9)
        campaign.perform(.craft(.beacon))
        XCTAssertEqual(campaign.products[.beacon], 1)
        XCTAssertFalse(campaign.canPerform(.delegate(.tower)))
        campaign.perform(.buy(.cable))
        campaign.perform(.craft(.repair))
        XCTAssertTrue(campaign.canPerform(.delegate(.clinic)))
        campaign.perform(.delegate(.clinic))
        XCTAssertEqual(campaign.completedJobs, 1)
        XCTAssertNil(campaign.bonus(at: .clinic))
        campaign.perform(.rest)
        XCTAssertNotNil(campaign.bonus(at: .clinic))
    }
}
