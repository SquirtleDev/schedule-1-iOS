import XCTest

final class RelayUITests: XCTestCase {
    func testTouchWorkshopAndResumeAfterRelaunch() {
        continueAfterFailure = false
        XCUIDevice.shared.orientation = .landscapeLeft
        let app = XCUIApplication()
        app.launch()
        let start = app.buttons["start"]
        XCTAssertTrue(start.waitForExistence(timeout: 15))
        start.tap()

        let interact = app.buttons["interact"]
        XCTAssertTrue(interact.waitForExistence(timeout: 10))
        interact.tap()
        let build = app.buttons["build-repair"]
        XCTAssertTrue(build.waitForExistence(timeout: 5))
        XCTAssertTrue(build.isEnabled)
        build.tap()
        XCTAssertTrue(app.staticTexts["Packed Repair kit."].waitForExistence(timeout: 5))
        XCTAssertFalse(build.isEnabled)
        app.buttons["Close"].tap()
        let cargo = app.staticTexts.containing(NSPredicate(format: "label CONTAINS[c] %@", "1/1 Repair kit")).firstMatch
        XCTAssertTrue(cargo.waitForExistence(timeout: 5))
        app.buttons["District map"].tap()
        XCTAssertTrue(app.staticTexts["The green marker shows your story destination. You are the white marker."]
            .waitForExistence(timeout: 5))
        app.terminate()

        app.launch()
        XCTAssertTrue(start.waitForExistence(timeout: 15))
        start.tap()
        XCTAssertTrue(cargo.waitForExistence(timeout: 8))
    }
}
