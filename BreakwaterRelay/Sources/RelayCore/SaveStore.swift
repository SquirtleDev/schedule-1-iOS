import Foundation

struct RunSnapshot: Codable, Equatable {
    var campaign: Campaign
    var x: Float
    var z: Float
    var yaw: Float
    var interior: Property? = nil
    var vehicle: VanPose? = nil

    var isValid: Bool {
        guard x.isFinite, z.isFinite, yaw.isFinite, abs(yaw) < 1_000_000, campaign.isValid else { return false }
        let street = (-27...27).contains(x) && (-33...27).contains(z)
        let room = (55.4...64.6).contains(x) && (-4.6...5.6).contains(z)
        if let interior, (!room || campaign.properties[interior] == nil) { return false }
        if let vehicle, (!campaign.van || !vehicle.isValid) { return false }
        return street || room
    }
}

struct VanPose: Codable, Equatable {
    var x: Float = -7
    var z: Float = 23
    var yaw: Float = 0
    var isValid: Bool {
        x.isFinite && z.isFinite && yaw.isFinite &&
        (-26...26).contains(x) && (-32...26).contains(z) && abs(yaw) < 8
    }

    func step(speed: Float, steer: Float, seconds: Float, allows: (VanPose) -> Bool) -> (pose: VanPose, blocked: Bool) {
        let turn = max(-1, min(1, speed / 3))
        var next = self
        next.yaw = (yaw - steer * turn * seconds * 1.3).truncatingRemainder(dividingBy: 2 * .pi)
        next.x -= sinf(next.yaw) * speed * seconds
        next.z -= cosf(next.yaw) * speed * seconds
        guard next.isValid && allows(next) else { return (self, true) }
        return (next, false)
    }
}

struct SaveStore {
    enum Problem: Error { case invalidSnapshot, damagedFile, unsupportedVersion }

    private struct Envelope: Codable {
        let version: Int
        let checksum: UInt64
        let data: Data
    }

    let directory: URL
    private var current: URL { directory.appendingPathComponent("active.json") }
    private var backup: URL { directory.appendingPathComponent("previous.json") }

    func load() -> (snapshot: RunSnapshot, recovered: Bool)? {
        if let snapshot = try? decode(Data(contentsOf: current)) { return (snapshot, false) }
        if let snapshot = try? decode(Data(contentsOf: backup)) { return (snapshot, true) }
        return nil
    }

    func write(_ snapshot: RunSnapshot) throws {
        guard snapshot.isValid else { throw Problem.invalidSnapshot }
        let encoder = JSONEncoder()
        let data = try encoder.encode(snapshot)
        let envelope = try encoder.encode(Envelope(version: 1, checksum: checksum(data), data: data))
        let files = FileManager.default
        try files.createDirectory(at: directory, withIntermediateDirectories: true)
        // Preserve a known good backup when the current file was already corrupt.
        if let previous = try? Data(contentsOf: current), (try? decode(previous)) != nil {
            try previous.write(to: backup, options: .atomic)
        }
        try envelope.write(to: current, options: .atomic)
    }

    private func decode(_ data: Data) throws -> RunSnapshot {
        let decoder = JSONDecoder()
        let envelope = try decoder.decode(Envelope.self, from: data)
        guard envelope.version == 1 else { throw Problem.unsupportedVersion }
        guard checksum(envelope.data) == envelope.checksum else { throw Problem.damagedFile }
        let result = try decoder.decode(RunSnapshot.self, from: envelope.data)
        guard result.isValid else { throw Problem.invalidSnapshot }
        return result
    }

    private func checksum(_ data: Data) -> UInt64 {
        data.reduce(0xcbf29ce484222325) { ($0 ^ UInt64($1)) &* 0x100000001b3 }
    }
}
