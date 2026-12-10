import XCTest

final class RelayUITests: XCTestCase {
    func testPhoneOrderProductionAndRestoreAfterRelaunch() {
        continueAfterFailure = false
        XCUIDevice.shared.orientation = .landscapeLeft
        let app = XCUIApplication()
        app.launch()
        let start = app.buttons["start"]
        XCTAssertTrue(start.waitForExistence(timeout: 15))
        start.tap()

        let phone = app.buttons["Phone"]
        XCTAssertTrue(phone.waitForExistence(timeout: 12))
        phone.tap()
        app.buttons["inbox"].tap()
        app.buttons["customer-val"].tap()
        let counter = app.buttons["counter"]
        let accept = app.buttons["accept"]
        scrollTo(counter, in: app)
        counter.tap()
        scrollTo(accept, in: app)
        accept.tap()
        for _ in 0..<3 { app.buttons["Close"].tap() }

        let interact = app.buttons["interact"]
        XCTAssertTrue(interact.waitForExistence(timeout: 10))
        interact.tap()
        app.buttons["batch-glimmer"].tap()
        let pack = app.buttons.matching(NSPredicate(format: "identifier BEGINSWITH %@", "pack-")).firstMatch
        XCTAssertTrue(pack.waitForExistence(timeout: 5))
        XCTAssertFalse(pack.isEnabled)
        let wait = app.buttons["wait"]
        scrollTo(wait, in: app)
        wait.tap()
        let scroll = app.scrollViews.firstMatch
        for _ in 0..<3 where !pack.isHittable { scroll.swipeDown() }
        XCTAssertTrue(pack.isEnabled)
        pack.tap()
        XCTAssertTrue(app.staticTexts["Packed 2 × Glimmer."].waitForExistence(timeout: 5))
        let door = app.buttons["workshop-door"]
        scrollTo(door, in: app)
        door.tap()
        XCTAssertTrue(interact.waitForExistence(timeout: 10))

        app.buttons["Inventory"].tap()
        let packed = app.buttons["equip-glimmer"]
        XCTAssertTrue(packed.waitForExistence(timeout: 5))
        app.buttons["Close"].tap()
        phone.tap()
        app.buttons["properties"].tap()
        app.buttons["layout-room"].tap()
        app.buttons["Chair $8"].tap()
        let first = app.buttons["tile-0"]
        let second = app.buttons["tile-1"]
        first.tap()
        XCTAssertEqual(first.label, "chair")
        first.tap()
        second.tap()
        XCTAssertEqual(second.label, "chair")
        XCTAssertTrue(first.label.contains("Empty tile"))
        app.terminate()

        app.launch()
        XCTAssertTrue(start.waitForExistence(timeout: 15))
        start.tap()
        app.buttons["Inventory"].tap()
        XCTAssertTrue(packed.waitForExistence(timeout: 8))
    }

    func testTouchWalkAndDeliverAtMotel() {
        continueAfterFailure = false
        XCUIDevice.shared.orientation = .landscapeLeft
        let app = XCUIApplication()
        app.launchArguments = ["--route-smoke"]
        app.launch()
        let pad = app.descendants(matching: .any).matching(identifier: "movement-pad").firstMatch
        XCTAssertTrue(pad.waitForExistence(timeout: 10))
        let start = pad.coordinate(withNormalizedOffset: CGVector(dx: 0.5, dy: 0.5))
        let up = pad.coordinate(withNormalizedOffset: CGVector(dx: 0.5, dy: 0.08))
        start.press(forDuration: 0.10, thenDragTo: up, withVelocity: .slow, thenHoldForDuration: 3.8)
        let motel = app.buttons["interact"]
        for _ in 0..<6 {
            if motel.exists && motel.label.contains("Blue Hour Motel") { break }
            start.press(forDuration: 0.10, thenDragTo: up, withVelocity: .slow, thenHoldForDuration: 0.52)
        }
        XCTAssertTrue(motel.waitForExistence(timeout: 5))
        XCTAssertTrue(motel.label.contains("Blue Hour Motel"))
        motel.tap()
        let deliver = app.buttons["deliver"]
        scrollTo(deliver, in: app)
        XCTAssertTrue(deliver.isEnabled)
        deliver.tap()
        XCTAssertTrue(app.staticTexts["Val paid $46."].waitForExistence(timeout: 5))
    }

    private func scrollTo(_ element: XCUIElement, in app: XCUIApplication) {
        for _ in 0..<4 where !element.isHittable { app.scrollViews.firstMatch.swipeUp() }
        XCTAssertTrue(element.isHittable)
    }
}
