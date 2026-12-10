# Test report

The first macOS run exposed that returning the last transferred stack left an empty storage key. The command now removes empty containers, restoring equality after the round trip. The first run stopped before app compilation.

## Coverage

- Swift package tests cover the path from starting funds to eight sales and the annex lease, invalid transfers, production timers and duplicate packing, appointment expiration, customer location, bank reconciliation, payroll, automation, property layout validation, and backup recovery.
- The simulator test drives phone negotiation and acceptance, production and waiting, packing, a room transition, inventory, and save restoration.
- CI checks ARM64, the packaged artwork, and simulator launches for the title, street, interior, and customer scene.

## Verified result

The macOS run for commit `61f0658` passed 10 Swift tests and two iPhone simulator tests. The story test served all three customers, completed eight sales, and leased the annex. The simulator negotiated and accepted a phone order, produced and packed Glimmer, entered Room 6, placed and moved a chair, and restored inventory after relaunch. A separate test used the touch joystick to walk to Blue Hour Motel and complete the sale.

The downloaded IPA passed archive integrity and metadata checks. It contains an ARM64 iPhoneOS executable, iOS 16.0 minimum, and the bundled assets. The unsigned IPA has SHA-256 `bae88247881b2eba0fac45f811f76f07acd85a72cef3bb497efde9cb3a579ea1`. Five landscape captures were downloaded and inspected.

Apple signing, sustained frame timing, actual Bluetooth controller input, device audio, and extended physical-device lifecycle testing remain unverified.

[Passing GitHub Actions run](https://github.com/dracomain64n63-maker/schedule-1-iOS/actions/runs/48560701561)
