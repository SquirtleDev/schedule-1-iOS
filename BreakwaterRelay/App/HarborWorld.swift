import GameController
import SceneKit
import SwiftUI

struct HarborView: UIViewRepresentable {
    let session: PlaySession

    func makeCoordinator() -> HarborDriver { HarborDriver(session: session) }

    func makeUIView(context: Context) -> SCNView {
        let view = SCNView(frame: .zero, options: [
            SCNView.Option.preferredRenderingAPI.rawValue: SCNRenderingAPI.metal.rawValue
        ])
        context.coordinator.connect(view)
        return view
    }

    func updateUIView(_ view: SCNView, context: Context) {}

    static func dismantleUIView(_ view: SCNView, coordinator: HarborDriver) {
        coordinator.stop()
        view.isPlaying = false
    }
}

final class HarborDriver: NSObject {
    private let session: PlaySession
    private let harbor = HarborScene()
    private var timer: CADisplayLink?
    private weak var view: SCNView?
    private var renderPreset: RenderPreset?
    private var previousTime: CFTimeInterval?
    private var previousButtons: Set<PadButton> = []
    private var previousController: GCController?

    private enum PadButton: Hashable { case use, back, log, map, up, down, pause, jump, crouch }

    init(session: PlaySession) { self.session = session }

    func connect(_ view: SCNView) {
        view.scene = harbor.scene
        self.view = view
        view.pointOfView = harbor.camera
        applyRenderSettings()
        view.backgroundColor = UIColor(red: 0.095, green: 0.155, blue: 0.20, alpha: 1)
        view.isPlaying = true
        session.canStand = { [weak harbor = self.harbor] x, z in harbor?.canWalk(x: x, z: z) == true }
        placeCamera()
        let timer = CADisplayLink(target: self, selector: #selector(frame(_:)))
        timer.add(to: .main, forMode: .common)
        self.timer = timer
    }

    func stop() { timer?.invalidate(); timer = nil }

    @objc private func frame(_ timer: CADisplayLink) {
        applyRenderSettings()
        let dt = Float(min(0.05, timer.timestamp - (previousTime ?? timer.timestamp)))
        previousTime = timer.timestamp
        session.updateFrame(dt)
        let controller = GCController.current ?? GCController.controllers().first
        if controller !== previousController {
            previousButtons.removeAll()
            previousController = controller
        }
        let pad = controller?.extendedGamepad
        session.setControllerConnected(pad != nil)
        if let pad {
            let input: [(PadButton, Bool)] = [
                (.use, pad.buttonA.isPressed), (.back, pad.buttonB.isPressed),
                (.log, pad.buttonX.isPressed), (.map, pad.buttonY.isPressed),
                (.up, pad.dpad.up.isPressed), (.down, pad.dpad.down.isPressed),
                (.pause, pad.buttonMenu.isPressed), (.jump, pad.rightShoulder.isPressed),
                (.crouch, pad.rightTrigger.isPressed)
            ]
            let pressed = Set(input.filter { $0.1 }.map { $0.0 })
            let tapped = pressed.subtracting(previousButtons)
            previousButtons = pressed
            if tapped.contains(.pause) || tapped.contains(.back) { session.back() }
            if tapped.contains(.up) { session.navigate(-1) }
            if tapped.contains(.down) { session.navigate(1) }
            if tapped.contains(.use) { session.interact() }
            if session.panel == nil {
                if tapped.contains(.log) { session.show(.phone) }
                if tapped.contains(.jump) { session.jump() }
                if tapped.contains(.crouch) { session.crouched.toggle() }
                if tapped.contains(.map) { session.show(.map) }
            }
        }

        if session.panel == nil {
            let stickX = filtered(pad?.leftThumbstick.xAxis.value ?? 0)
            let stickY = filtered(pad?.leftThumbstick.yAxis.value ?? 0)
            let x = stickX == 0 ? Float(session.motion.dx) : stickX
            let y = stickY == 0 ? Float(session.motion.dy) : stickY
            if session.driving {
                drive(dt: dt, steering: x, throttle: y)
            } else {
                let lookX = filtered(pad?.rightThumbstick.xAxis.value ?? 0)
                let lookY = filtered(pad?.rightThumbstick.yAxis.value ?? 0)
                session.turn(x: lookX * dt * 2.5, y: -lookY * dt * 2)
                let running = session.sprint || (pad?.leftShoulder.isPressed ?? false)
                let speed: Float = session.crouched ? 3.2 : (running ? 8.8 : 5.5)
                let pace = dt * speed * Float(session.movementSensitivity) / max(1, hypotf(x, y))
                let sine = sinf(session.yaw)
                let cosine = cosf(session.yaw)
                let nextX = session.x + (cosine * x - sine * y) * pace
                let nextZ = session.z + (-sine * x - cosine * y) * pace
                let beforeX = session.x
                let beforeZ = session.z
                if canWalk(x: nextX, z: session.z) { session.x = nextX }
                if canWalk(x: session.x, z: nextZ) { session.z = nextZ }
                session.footstep(distance: hypotf(session.x - beforeX, session.z - beforeZ))
            }
            session.updateNearby()
        }
        placeCamera()
        harbor.update(day: session.campaign.day, hour: session.campaign.hour, active: session.campaign.nextOrder?.customer.home)
        harbor.updateVan(session.campaign.van ? session.vehicle : nil)
        harbor.updateFixtures(property: session.interior, fixtures: session.interior.flatMap { session.campaign.properties[$0] } ?? [])
    }

    private func canWalk(x: Float, z: Float) -> Bool {
        if session.campaign.van && !session.insideWorkshop {
            let dx = x - session.vehicle.x
            let dz = z - session.vehicle.z
            let sine = sinf(session.vehicle.yaw)
            let cosine = cosf(session.vehicle.yaw)
            let width = abs(dx * cosine - dz * sine)
            let length = abs(dx * sine + dz * cosine)
            if width < 1.14 && length < 2.39 { return false }
        }
        return harbor.canWalk(x: x, z: z)
    }

    private func drive(dt: Float, steering: Float, throttle: Float) {
        let target = throttle >= 0 ? throttle * 11 : throttle * 4.2
        session.vanSpeed += (target - session.vanSpeed) * min(1, dt * 4.7)
        let update = session.vehicle.step(speed: session.vanSpeed, steer: steering, seconds: dt, allows: harbor.canDrive)
        session.vehicle = update.pose
        if update.blocked { session.vanSpeed = 0 }
        session.x = session.vehicle.x
        session.z = session.vehicle.z
        session.yaw = session.vehicle.yaw
    }

    private func filtered(_ input: Float) -> Float {
        let amount = abs(input)
        guard amount > 0.15 else { return 0 }
        return (input >= 0 ? 1 : -1) * (amount - 0.15) / 0.85
    }

    private func placeCamera() {
        if session.panel == .title {
            harbor.camera.position = SCNVector3(3.5, 2.35, 22.2)
            harbor.camera.eulerAngles = SCNVector3(-0.045, 0.26, 0)
            return
        }
        if session.driving {
            harbor.camera.position = SCNVector3(session.x - sinf(session.yaw) * 1.36, 2.05,
                                                session.z - cosf(session.yaw) * 1.36)
            harbor.camera.eulerAngles = SCNVector3(-0.085, session.yaw, 0)
            return
        }
        harbor.camera.position = SCNVector3(session.x, (session.crouched ? 1.15 : 1.7) + session.jumpHeight, session.z)
        harbor.camera.eulerAngles = SCNVector3(session.pitch, session.yaw, 0)
    }

    private func applyRenderSettings() {
        let fieldOfView: CGFloat = session.wideView ? 83 : 71
        if harbor.camera.camera?.fieldOfView != fieldOfView {
            harbor.camera.camera?.fieldOfView = fieldOfView
        }
        guard renderPreset != session.renderPreset else { return }
        renderPreset = session.renderPreset
        view?.preferredFramesPerSecond = session.renderPreset == .battery ? 30 : 60
        view?.antialiasingMode = session.renderPreset == .detail ? .multisampling4X
            : (session.renderPreset == .balanced ? .multisampling2X : .none)
        if let view {
            let scale: CGFloat = session.renderPreset == .battery ? 0.7 : (session.renderPreset == .balanced ? 0.88 : 1)
            view.contentScaleFactor = max(1, view.traitCollection.displayScale * scale)
        }
        harbor.setLightingDetail(session.renderPreset)
    }
}

final class HarborScene {
    let scene = SCNScene()
    let camera = SCNNode()
    private let skyLight = SCNLight()
    private let directional = SCNLight()
    private var lastLightKey = -1
    private var activeSite: Site?
    private var indicators: [Site: SCNNode] = [:]
    private var models: [String: SCNNode] = [:]
    private var van: SCNNode?
    private let fixtureNodes = SCNNode()
    private var fixtureFootprints: [Footprint] = []
    private var presentedProperty: Property?
    private var presentedFixtures: [Fixture] = []

    private struct ModelSurface: Decodable {
        let slot: String
        let color: [CGFloat]
        let metal: Double
        let rough: Double
        let points, normals: [Float]
        let indices: [UInt32]
    }

    private struct Footprint {
        let x: Float
        let z: Float
        let width: Float
        let depth: Float
    }
    private var footprints: [Footprint] = []

    private let asphalt = UIColor(red: 0.15, green: 0.19, blue: 0.22, alpha: 1)
    private let concrete = UIColor(red: 0.32, green: 0.36, blue: 0.35, alpha: 1)
    private let dark = UIColor(red: 0.055, green: 0.085, blue: 0.11, alpha: 1)
    private let water = UIColor(red: 0.045, green: 0.22, blue: 0.25, alpha: 1)
    private let amber = UIColor(red: 1, green: 0.63, blue: 0.27, alpha: 1)
    private let jade = UIColor(red: 0.29, green: 0.86, blue: 0.67, alpha: 1)
    private let ice = UIColor(red: 0.48, green: 0.73, blue: 0.86, alpha: 1)
    private let rust = UIColor(red: 0.53, green: 0.23, blue: 0.16, alpha: 1)
    private let lightOff = UIColor(red: 0.22, green: 0.30, blue: 0.35, alpha: 1)
    private var materials: [MaterialKey: SCNMaterial] = [:]

    private struct MaterialKey: Hashable {
        let color: UIColor
        let glow: Bool
    }

    init() {
        scene.fogStartDistance = 36
        scene.fogEndDistance = 110
        scene.physicsWorld.speed = 0

        camera.camera = SCNCamera()
        camera.camera?.zNear = 0.08
        camera.camera?.zFar = 115
        camera.camera?.fieldOfView = 71
        camera.camera?.wantsHDR = false
        scene.rootNode.addChildNode(camera)

        skyLight.type = .ambient
        skyLight.color = UIColor(red: 0.58, green: 0.73, blue: 0.87, alpha: 1)
        let ambient = SCNNode()
        ambient.light = skyLight
        scene.rootNode.addChildNode(ambient)

        directional.type = .directional
        directional.color = UIColor(red: 0.75, green: 0.83, blue: 1.0, alpha: 1)
        directional.castsShadow = true
        directional.shadowRadius = 2
        directional.shadowMapSize = CGSize(width: 1024, height: 1024)
        directional.maximumShadowDistance = 42
        let moon = SCNNode()
        moon.light = directional
        moon.eulerAngles = SCNVector3(-0.9, -0.55, 0)
        scene.rootNode.addChildNode(moon)

        layGround()
        buildDistrict()
        dressDistrict()
        buildScenery()
        buildTownLandmarks()
        buildWorkshopInterior()
        scene.rootNode.addChildNode(fixtureNodes)
        buildStreetActivity()
        update(day: 1, hour: 8, active: .clinic)
    }

    func canWalk(x: Float, z: Float) -> Bool {
        let street = x >= -27 && x <= 27 && z >= -33 && z <= 27
        let workshop = x >= 55.4 && x <= 64.6 && z >= -4.6 && z <= 5.6
        guard street || workshop else { return false }
        let obstacles = workshop ? footprints + fixtureFootprints : footprints
        return !obstacles.contains {
            abs(x - $0.x) < $0.width / 2 + 0.34 && abs(z - $0.z) < $0.depth / 2 + 0.34
        }
    }

    func canDrive(_ pose: VanPose) -> Bool {
        guard pose.isValid else { return false }
        let sine = sinf(pose.yaw)
        let cosine = cosf(pose.yaw)
        for x in [-0.87 as Float, 0, 0.87] {
            for z in [-2.1 as Float, 0, 2.1] {
                if !canWalk(x: pose.x + x * cosine + z * sine, z: pose.z - x * sine + z * cosine) { return false }
            }
        }
        return true
    }

    func updateVan(_ pose: VanPose?) {
        guard let pose else { van?.isHidden = true; return }
        if van == nil, let vehicle = model("UtilityPickup", at: SCNVector3(pose.x, 0.07, pose.z)) {
            let roof = box(0, 1.61, -1.13, 1.58, 0.71, 1.84, steelBlue, bevel: 0.075)
            roof.removeFromParentNode()
            vehicle.addChildNode(roof)
            for side in [-1 as Float, 1] {
                let trim = box(side * 0.79, 1.81, -1.13, 0.018, 0.11, 1.78, amber)
                trim.removeFromParentNode()
                vehicle.addChildNode(trim)
            }
            van = vehicle
        }
        van?.isHidden = false
        // The authored headlamps point toward local +Z.
        van?.position = SCNVector3(pose.x, 0.07, pose.z)
        van?.eulerAngles.y = pose.yaw + .pi
    }

    func updateFixtures(property: Property?, fixtures: [Fixture]) {
        guard property != presentedProperty || fixtures != presentedFixtures else { return }
        presentedProperty = property
        presentedFixtures = fixtures
        fixtureNodes.childNodes.forEach { $0.removeFromParentNode() }
        fixtureFootprints.removeAll()
        guard let property else { return }
        for fixture in fixtures {
            let spacing: Float = property.grid == 3 ? 1.35 : 1.0
            let x = 60 + (Float(fixture.x) - Float(property.grid - 1) / 2) * spacing
            let z = -0.95 + Float(fixture.y) * spacing
            let node: SCNNode?
            switch fixture.kind {
            case .station:
                node = model("RelayBench", at: SCNVector3(x, 0, z), scale: 0.61)
            case .locker:
                node = box(x, 0.72, z, 0.75, 1.44, 0.62, steelBlue, bevel: 0.048)
            case .chair:
                node = box(x, 0.24, z, 0.54, 0.48, 0.54, rust, bevel: 0.073)
            }
            if let node {
                node.removeFromParentNode()
                fixtureNodes.addChildNode(node)
                node.eulerAngles.y = Float(fixture.turns) * .pi / 2
            }
            let size: Float = fixture.kind == .station ? 1.15 : 0.73
            fixtureFootprints.append(.init(x: x, z: z, width: size, depth: 0.73))
        }
    }

    private func buildStreetActivity() {
        if let truck = model("UtilityPickup", at: SCNVector3(-30, -0.01, -38), yaw: .pi / 2, scale: 0.95) {
            let across = SCNAction.move(to: SCNVector3(30, -0.01, -38), duration: 16)
            let restart = SCNAction.move(to: SCNVector3(-30, -0.01, -38), duration: 0)
            truck.runAction(.repeatForever(.sequence([across, .wait(duration: 9), restart])))
        }
        for (x, coat) in [(-7.7 as Float, amber), (7.8, ice)] {
            guard let walker = model("RelayCrew", at: SCNVector3(x, 0.06, 6), yaw: .pi, trim: coat) else { continue }
            let go = SCNAction.move(to: SCNVector3(x, 0.06, -8), duration: 12.4)
            let returnWalk = SCNAction.move(to: SCNVector3(x, 0.06, 6), duration: 12.4)
            let turn = SCNAction.rotateBy(x: 0, y: .pi, z: 0, duration: 0.6)
            walker.runAction(.repeatForever(.sequence([go, .wait(duration: 6), turn, returnWalk, .wait(duration: 3), turn])))
        }
    }

    func update(day: Int, hour: Int, active: Site?) {
        let lightKey = day * 24 + hour
        if lightKey != lastLightKey {
            lastLightKey = lightKey
            let night = hour < 6 || hour >= 20
            let zenith = night ? UIColor(red: 0.075, green: 0.12, blue: 0.22, alpha: 1)
                               : UIColor(red: 0.42, green: 0.59, blue: 0.75, alpha: 1)
            let horizon = night ? UIColor(red: 0.23, green: 0.29, blue: 0.40, alpha: 1)
                                : UIColor(red: 0.91, green: 0.69, blue: 0.50, alpha: 1)
            let sky = UIGraphicsImageRenderer(size: CGSize(width: 32, height: 512)).image { context in
                if let gradient = CGGradient(colorsSpace: CGColorSpaceCreateDeviceRGB(),
                                             colors: [zenith.cgColor, horizon.cgColor] as CFArray,
                                             locations: [0, 0.57]) {
                    context.cgContext.drawLinearGradient(gradient, start: .zero, end: CGPoint(x: 0, y: 512),
                                                         options: [.drawsAfterEndLocation])
                }
            }
            scene.background.contents = sky
            scene.fogColor = night ? zenith : UIColor(red: 0.62, green: 0.58, blue: 0.55, alpha: 1)
            skyLight.intensity = night ? 570 : 790
            directional.intensity = night ? 375 : 1010
            directional.color = night ? UIColor(red: 0.63, green: 0.77, blue: 1, alpha: 1)
                                      : UIColor(red: 1, green: 0.81, blue: 0.61, alpha: 1)
        }
        if active != activeSite {
            activeSite = active
            for (site, beacon) in indicators {
                beacon.geometry?.firstMaterial = material(site == active ? jade : amber, glow: true)
            }
        }
    }

    func setLightingDetail(_ preset: RenderPreset) {
        directional.castsShadow = preset != .battery
        let size: CGFloat = preset == .detail ? 2048 : 1024
        directional.shadowMapSize = CGSize(width: size, height: size)
    }

    @discardableResult
    private func model(_ name: String, at position: SCNVector3, yaw: Float = 0, scale: Float = 1,
                       trim: UIColor? = nil) -> SCNNode? {
        if models[name] == nil {
            guard let url = Bundle.main.url(forResource: name, withExtension: "json", subdirectory: "Models"),
                  let data = try? Data(contentsOf: url),
                  let surfaces = try? JSONDecoder().decode([ModelSurface].self, from: data), !surfaces.isEmpty else {
                assertionFailure("Missing authored model: \(name)")
                return nil
            }
            let modelNode = SCNNode()
            for surface in surfaces {
                func vectors(_ data: [Float]) -> [SCNVector3] {
                    stride(from: 0, to: data.count, by: 3).map { i in SCNVector3(data[i], data[i + 1], data[i + 2]) }
                }
                let vertices = SCNGeometrySource(vertices: vectors(surface.points))
                let normals = SCNGeometrySource(normals: vectors(surface.normals))
                let indices = surface.indices.withUnsafeBytes { Data($0) }
                let faces = SCNGeometryElement(data: indices, primitiveType: .triangles,
                                               primitiveCount: surface.indices.count / 3, bytesPerIndex: MemoryLayout<UInt32>.size)
                let geometry = SCNGeometry(sources: [vertices, normals], elements: [faces])
                let material = SCNMaterial()
                material.lightingModel = .physicallyBased
                material.diffuse.contents = UIColor(red: surface.color[0], green: surface.color[1], blue: surface.color[2], alpha: 1)
                material.roughness.contents = surface.rough
                material.metalness.contents = surface.metal * 0.55
                geometry.firstMaterial = material
                let part = SCNNode(geometry: geometry)
                part.name = surface.slot
                modelNode.addChildNode(part)
            }
            models[name] = modelNode
        }
        guard let node = models[name]?.clone() else { return nil }
        if let trim, let coat = node.childNode(withName: "Coat tint", recursively: false),
           let geometry = coat.geometry?.copy() as? SCNGeometry,
           let material = geometry.firstMaterial?.copy() as? SCNMaterial {
            material.diffuse.contents = trim
            geometry.firstMaterial = material
            coat.geometry = geometry
        }
        node.position = position
        node.eulerAngles.y = yaw
        node.scale = SCNVector3(scale, scale, scale)
        scene.rootNode.addChildNode(node)
        return node
    }

    private func material(_ color: UIColor, glow: Bool = false) -> SCNMaterial {
        let key = MaterialKey(color: color, glow: glow)
        if let cached = materials[key] { return cached }
        let result = SCNMaterial()
        result.lightingModel = glow ? .constant : .blinn
        result.diffuse.contents = color
        result.specular.contents = UIColor(white: 0.18, alpha: 1)
        result.shininess = 20
        if glow { result.emission.contents = color }
        materials[key] = result
        return result
    }

    @discardableResult
    private func box(_ x: Float, _ y: Float, _ z: Float, _ width: Float, _ height: Float, _ depth: Float,
                     _ color: UIColor, glow: Bool = false, bevel: CGFloat = 0) -> SCNNode {
        let geometry = SCNBox(width: CGFloat(width), height: CGFloat(height), length: CGFloat(depth), chamferRadius: bevel)
        geometry.firstMaterial = material(color, glow: glow)
        let node = SCNNode(geometry: geometry)
        node.position = SCNVector3(x, y, z)
        scene.rootNode.addChildNode(node)
        return node
    }

    private func cylinder(_ x: Float, _ y: Float, _ z: Float, radius: CGFloat, height: CGFloat,
                          color: UIColor, glow: Bool = false) {
        let cylinder = SCNCylinder(radius: radius, height: height)
        cylinder.radialSegmentCount = 12
        cylinder.firstMaterial = material(color, glow: glow)
        let node = SCNNode(geometry: cylinder)
        node.position = SCNVector3(x, y, z)
        scene.rootNode.addChildNode(node)
    }

    private func addFootprint(_ x: Float, _ z: Float, _ width: Float, _ depth: Float) {
        footprints.append(.init(x: x, z: z, width: width, depth: depth))
    }

    private func layGround() {
        box(0, -0.53, 0, 205, 0.28, 205, water).geometry?.firstMaterial =
            texturedMaterial(color: water, variation: 11, repeats: 15, ripples: true)
        box(0, -0.21, -3, 55.5, 0.42, 62, asphalt).geometry?.firstMaterial =
            texturedMaterial(color: asphalt, variation: 17, repeats: 18)
        box(0, -0.1, 26.4, 54, 0.30, 2.8, concrete)
        for sign in [-1 as Float, 1] {
            box(sign * 20.5, -0.1, -2.5, 13, 0.3, 57, concrete)
            box(sign * 6.7, -0.11, -2.5, 0.28, 0.26, 57, concrete)
            for stripe in 0..<12 {
                let z = Float(stripe) * 4 - 25
                box(sign * 0.3, 0.012, z, 0.085, 0.018, 1.1, amber)
            }
        }
        for crossing in [4 as Float, -15] {
            for line in -4...4 {
                box(Float(line) * 0.9, 0.015, crossing, 0.47, 0.018, 1.6, ice)
            }
        }
        for index in -14...14 {
            let x = Float(index) * 1.95
            box(x, 0.47, 27.35, 0.17, 0.95, 0.17, dark)
        }
        box(0, 0.89, 27.35, 54, 0.1, 0.15, dark)
    }

    private func buildDistrict() {
        facade(x: -18.6, z: 9.4, width: 8.5, depth: 8, height: 5.3, color: rust, face: 1,
               windowColor: amber, name: "ROOM 6")
        facade(x: 18.7, z: 10.4, width: 8.8, depth: 9, height: 6.7, color: UIColor(red: 0.22, green: 0.36, blue: 0.36, alpha: 1), face: -1,
               windowColor: jade, name: "FENN’S HARDWARE")
        facade(x: -19.6, z: -10.6, width: 9.4, depth: 9.4, height: 7.8, color: UIColor(red: 0.35, green: 0.41, blue: 0.49, alpha: 1), face: 1,
               windowColor: ice, name: "BLUE HOUR MOTEL")
        facade(x: 19.4, z: -9.6, width: 9.8, depth: 10.5, height: 5.8, color: rust, face: -1,
               windowColor: amber, name: "SPIN CYCLE")
        for index in 0..<3 {
            let x = Float(index) * 5.6 - 5.6
            box(x, 2.2 + Float(index) * 1.0, -32, 4.8, 4.4 + Float(index) * 2, 3, dark, bevel: 0.05)
            addFootprint(x, -32, 4.8, 3)
            box(x, 2.5, -30.45, 3.4, 0.15, 0.04, index == 1 ? jade : ice, glow: true)
        }
        box(0, 7.0, -32, 1.05, 13, 1.05, rust)
        box(0, 13.65, -32, 1.8, 0.22, 1.8, amber, glow: true)
        box(0, 10.9, -32, 4.7, 0.18, 0.18, concrete)
        box(0, 8.95, -32, 3.3, 0.16, 0.18, concrete)
        sign("FREIGHT ANNEX", at: SCNVector3(0, 3.3, -30.33), yaw: 0, width: 4.2, color: jade)

        for site in Site.allCases {
            let (x, z) = site.location
            cylinder(x, 0.10, z, radius: 0.56, height: 0.19, color: dark)
            cylinder(x, 0.40, z, radius: 0.10, height: 0.58, color: concrete)
            indicators[site] = box(x, 0.76, z, 0.34, 0.16, 0.34, amber, glow: true, bevel: 0.045)
        }
        dockworker(at: .supply, coat: jade, facing: -.pi / 2)
        dockworker(at: .clinic, coat: ice, facing: .pi / 2)
        dockworker(at: .pumping, coat: rust, facing: -.pi / 2)
        dockworker(at: .tower, coat: concrete, facing: 0)
    }

    private func texturedMaterial(color: UIColor, variation: Int, repeats: Float, ripples: Bool = false) -> SCNMaterial {
        var red: CGFloat = 0
        var green: CGFloat = 0
        var blue: CGFloat = 0
        color.getRed(&red, green: &green, blue: &blue, alpha: nil)
        let size = 128
        var pixels = [UInt8](repeating: 255, count: size * size * 4)
        var seed: UInt32 = 793
        for y in 0..<size {
            for x in 0..<size {
                seed = seed &* 1_664_525 &+ 1_013_904_223
                let grain = Int((seed >> 24) % UInt32(variation)) - variation / 2
                let wave = ripples ? Int(8 * sin(Double(y) * 0.39 + Double(x) * 0.13)) : 0
                let offset = grain + wave
                let index = (y * size + x) * 4
                pixels[index] = UInt8(clamping: Int(red * 255) + offset)
                pixels[index + 1] = UInt8(clamping: Int(green * 255) + offset)
                pixels[index + 2] = UInt8(clamping: Int(blue * 255) + offset)
            }
        }
        let texture = SCNMaterial()
        texture.lightingModel = .blinn
        if let provider = CGDataProvider(data: Data(pixels) as CFData),
           let image = CGImage(width: size, height: size, bitsPerComponent: 8, bitsPerPixel: 32,
                               bytesPerRow: size * 4, space: CGColorSpaceCreateDeviceRGB(),
                               bitmapInfo: CGBitmapInfo(rawValue: CGImageAlphaInfo.last.rawValue),
                               provider: provider, decode: nil, shouldInterpolate: true, intent: .defaultIntent) {
            texture.diffuse.contents = UIImage(cgImage: image)
            texture.diffuse.wrapS = .repeat
            texture.diffuse.wrapT = .repeat
            texture.diffuse.mipFilter = .linear
            texture.diffuse.contentsTransform = SCNMatrix4MakeScale(repeats, repeats, 1)
        } else {
            texture.diffuse.contents = color
        }
        texture.specular.contents = UIColor(white: ripples ? 0.6 : 0.15, alpha: 1)
        return texture
    }

    private func dockworker(at site: Site, coat: UIColor, facing: Float) {
        let (x, z) = site.location
        let position = SCNVector3(x + (site == .tower ? 1.4 : 0), 0.07, z - (site == .tower ? 0 : 1.35))
        guard let crew = model("RelayCrew", at: position, yaw: facing,
                               scale: site == .clinic ? 0.96 : 1.04, trim: coat) else { return }
        let turn = SCNAction.rotateBy(x: 0, y: 0.27, z: 0, duration: 2.1)
        turn.timingMode = .easeInEaseOut
        crew.runAction(.repeatForever(.sequence([turn, .wait(duration: 1.7), turn.reversed(), .wait(duration: 2.9)])))
    }

    private func facade(x: Float, z: Float, width: Float, depth: Float, height: Float,
                        color: UIColor, face: Float, windowColor: UIColor, name: String) {
        addFootprint(x, z, width, depth)
        box(x, height / 2, z, width, height, depth, color, bevel: 0.07)
        box(x, height + 0.05, z, width + 0.38, 0.27, depth + 0.34, dark, bevel: 0.04)
        box(x, height + 0.8, z - 1.5, 2.2, 1.1, 2.4, concrete, bevel: 0.08)

        let wall = x + face * width / 2
        for i in 0...7 {
            let stripZ = z - depth / 2 + 0.47 + Float(i) * (depth - 0.94) / 7
            box(wall + face * 0.07, height / 2, stripZ, 0.12, height - 0.36, 0.075, dark)
        }
        for floor in 0..<Int((height - 1) / 2) {
            let y = 1.95 + Float(floor) * 2.05
            for window in [-1, 1] {
                let windowZ = z + Float(window) * 2.37
                box(wall + face * 0.1, y, windowZ, 0.14, 1.32, 2.13, dark)
                let tint = (floor + window + 4) % 3 == 0 ? lightOff : windowColor
                box(wall + face * 0.18, y, windowZ, 0.038, 1.04, 1.89, tint, glow: tint != lightOff)
                box(wall + face * 0.21, y, windowZ, 0.06, 1.10, 0.075, dark)
            }
        }
        box(wall + face * 0.13, 1.12, z, 0.15, 2.24, 1.52, dark, bevel: 0.04)
        box(wall + face * 0.24, 2.66, z, 0.69, 0.14, 2.24, concrete)
        sign(name, at: SCNVector3(wall + face * 0.23, 3.22, z), yaw: face * .pi / 2, width: 3.6, color: windowColor)
    }

    private func sign(_ title: String, at point: SCNVector3, yaw: Float, width: CGFloat, color: UIColor) {
        let size = CGSize(width: 512, height: 108)
        let image = UIGraphicsImageRenderer(size: size).image { data in
            dark.setFill()
            data.fill(CGRect(origin: .zero, size: size))
            color.setFill()
            data.fill(CGRect(x: 8, y: 7, width: 496, height: 4))
            data.fill(CGRect(x: 8, y: 97, width: 496, height: 4))
            let style = NSMutableParagraphStyle()
            style.alignment = .center
            (title as NSString).draw(in: CGRect(x: 12, y: 30, width: 488, height: 69), withAttributes: [
                .font: UIFont.monospacedSystemFont(ofSize: 31, weight: .bold),
                .foregroundColor: color,
                .paragraphStyle: style
            ])
        }
        let plate = SCNPlane(width: width, height: width * size.height / size.width)
        let surface = SCNMaterial()
        surface.lightingModel = .constant
        surface.diffuse.contents = image
        plate.firstMaterial = surface
        let node = SCNNode(geometry: plate)
        node.position = point
        node.eulerAngles.y = yaw
        scene.rootNode.addChildNode(node)
    }

    private func dressDistrict() {
        for (index, z) in [22, 11, -1, -14, -24].enumerated() {
            let x: Float = index % 2 == 0 ? -6.2 : 6.2
            let z = Float(z)
            cylinder(x, 2.1, z, radius: 0.075, height: 4.2, color: dark)
            box(x, 4.23, z, 0.67, 0.13, 0.54, dark)
            box(x, 4.14, z, 0.5, 0.07, 0.37, amber, glow: true)
            let bulb = SCNNode()
            bulb.position = SCNVector3(x, 4.03, z)
            let source = SCNLight()
            source.type = .omni
            source.intensity = 440
            source.color = amber
            source.attenuationStartDistance = 1.2
            source.attenuationEndDistance = 8.5
            bulb.light = source
            scene.rootNode.addChildNode(bulb)
        }

        for index in 0..<9 {
            let x: Float = index % 2 == 0 ? 23 : -23
            let z = Float(index) * 3.9 - 18
            box(x, 0.5, z, 0.94, 1, 0.94, index % 3 == 0 ? rust : concrete, bevel: 0.07)
            addFootprint(x, z, 0.94, 0.94)
            for ring in [0.23 as Float, 0.78] { box(x, ring, z, 1, 0.065, 1, dark) }
        }

        for i in 0..<9 {
            let x = Float(i) * 7.8 - 30
            let z: Float = i % 2 == 0 ? -43 : -47
            let height = Float((i * 7) % 11) + 4
            box(x, height / 2, z, 5.6, height, 4.0, dark)
            for window in 0..<3 {
                box(x - 1.3 + Float(window) * 1.3, height - 0.8, z + 2.03, 0.39, 0.1, 0.03,
                    window % 2 == 0 ? amber : lightOff, glow: window % 2 == 0)
            }
        }

        // Two stylized boats tied off beyond the boardwalk.
        for (index, x) in [-15, 12].enumerated() {
            let x = Float(x)
            let z: Float = index == 0 ? 32 : 35
            box(x, -0.17, z, 5.6, 0.57, 2.0, index == 0 ? rust : dark, bevel: 0.22)
            box(x - 0.38, 0.42, z, 2.2, 0.81, 1.58, concrete, bevel: 0.13)
            box(x - 0.38, 0.55, z - 0.8, 1.9, 0.32, 0.028, ice, glow: true)
            cylinder(x, 1.2, z, radius: 0.045, height: 1.5, color: dark)
            box(x, 1.92, z, 0.18, 0.19, 0.18, amber, glow: true)
        }
    }

    private func buildScenery() {
        // Freight spur and gantry frame frame the view north without blocking the street.
        let girder = UIColor(red: 0.31, green: 0.26, blue: 0.23, alpha: 1)
        for x in [-12 as Float, 12] {
            box(x, 3.6, -21.8, 0.46, 7.2, 0.48, girder, bevel: 0.04)
            box(x, 0.30, -21.8, 0.86, 0.60, 0.86, concrete, bevel: 0.06)
            addFootprint(x, -21.8, 0.86, 0.86)
        }
        box(0, 7.3, -21.8, 25.6, 0.44, 0.59, girder, bevel: 0.035)
        box(0, 6.65, -21.8, 24.9, 0.24, 0.43, dark)
        for x in -6...6 {
            let diagonal = box(Float(x) * 1.85, 6.98, -21.8, 0.12, 1.13, 0.18, rust)
            diagonal.eulerAngles.z = (x.isMultiple(of: 2) ? 1 : -1) * 0.82
        }
        box(3.7, 7.13, -21.8, 1.53, 0.64, 1.10, amber, bevel: 0.09)
        cylinder(3.7, 5.9, -21.8, radius: 0.021, height: 1.8, color: dark)
        box(3.7, 4.87, -21.8, 0.31, 0.24, 0.38, steelBlue, bevel: 0.08)

        let parked: [(Float, Float, Float)] = [(-6.6, 16.0, 0), (7.2, -16, .pi), (8.4, 23, -.pi / 2)]
        for (x, z, yaw) in parked {
            model("UtilityPickup", at: SCNVector3(x, 0.07, z), yaw: yaw)
            let across = abs(sinf(yaw)) > 0.5
            addFootprint(x, z, across ? 4.5 : 1.85, across ? 1.85 : 4.5)
        }

        let trees: [(Float, Float, Float)] = [(-11, 20, 1.28), (12, 22.2, 1.18), (-9.6, 3.2, 0.95),
            (9.4, -4.9, 1.04), (-13.2, -22.9, 1.24), (15.2, -24.6, 1.1),
            (-25, -28, 1.46), (24.5, -28.8, 1.34), (-22, -36, 2.0), (21, -36, 1.8)]
        for (x, z, scale) in trees {
            box(x, 0.17, z, 2.5, 0.34, 2.0, concrete, bevel: 0.09)
            box(x, 0.36, z, 2.28, 0.075, 1.78, UIColor(red: 0.23, green: 0.27, blue: 0.15, alpha: 1))
            model("CoastalFir", at: SCNVector3(x, 0.38, z), yaw: x * 0.71, scale: scale)
            addFootprint(x, z, 2.5, 2.0)
        }

        for i in 0..<8 {
            let poleX: Float = i % 2 == 0 ? -24 : 24
            let z = Float(i) * 6.6 - 28
            cylinder(poleX, 2.65, z, radius: 0.09, height: 5.3, color: girder)
            box(poleX, 4.95, z, 1.28, 0.10, 0.10, dark)
            for offset in [-0.46 as Float, 0.46] {
                cylinder(poleX + offset, 5.13, z, radius: 0.065, height: 0.25, color: ice)
                if i < 6 { box(poleX + offset, 5.14, z + 6.6, 0.026, 0.022, 13.2, dark) }
            }
        }

        for (x, z) in [(-9 as Float, 11 as Float), (9, 6), (-8.8, -8.9), (8.8, -15)] {
            box(x, 0.46, z, 0.19, 0.12, 1.9, girder, bevel: 0.022)
            box(x + 0.24, 0.46, z, 0.19, 0.12, 1.9, girder, bevel: 0.022)
            box(x - 0.15, 0.74, z, 0.10, 0.29, 1.95, girder, bevel: 0.025)
            for dz in [-0.66 as Float, 0.66] { box(x + 0.14, 0.25, z + dz, 0.52, 0.51, 0.12, dark) }
            addFootprint(x, z, 0.6, 1.96)
        }
    }

    private func buildTownLandmarks() {
        // Distinct public landmarks break up the industrial row.
        let grass = UIColor(red: 0.22, green: 0.36, blue: 0.22, alpha: 1)
        let tile = UIColor(red: 0.67, green: 0.58, blue: 0.42, alpha: 1)
        box(-20.4, 0.06, 0, 7.9, 0.12, 8.6, grass, bevel: 0.035)
        box(-20.4, 0.13, 0.4, 7.7, 0.03, 1.42, tile)
        box(-20.4, 0.13, 0, 1.37, 0.03, 8.57, tile)
        for z in [-2.8 as Float, 2.72] {
            model("CoastalFir", at: SCNVector3(-22.8, 0.12, z), yaw: z, scale: 1.01)
            addFootprint(-22.8, z, 0.57, 0.57)
        }
        box(-19.5, 0.54, -2.3, 2.9, 1.08, 1.9, concrete, bevel: 0.08)
        box(-19.5, 1.08, -2.3, 2.48, 0.05, 1.47, water)
        cylinder(-19.5, 1.37, -2.3, radius: 0.15, height: 0.60, color: amber)
        addFootprint(-19.5, -2.3, 2.9, 1.9)
        sign("FOUNDRY PARK", at: SCNVector3(-16.84, 1.50, 2.5), yaw: .pi / 2, width: 2.28, color: jade)
        box(-16.94, 0.62, 2.5, 0.16, 1.25, 0.13, dark)

        let canopy = UIColor(red: 0.56, green: 0.25, blue: 0.11, alpha: 1)
        box(20.7, 3.25, 20.8, 8, 0.35, 6.7, canopy, bevel: 0.08)
        box(20.7, 3.002, 20.8, 8.1, 0.12, 6.8, tile)
        for x in [18.1 as Float, 23.3] {
            for z in [18.3 as Float, 23.2] {
                box(x, 1.49, z, 0.27, 2.99, 0.27, concrete)
                addFootprint(x, z, 0.27, 0.27)
            }
            box(x, 0.63, 20.7, 0.58, 1.25, 0.86, canopy, bevel: 0.077)
            box(x - 0.3, 0.83, 20.7, 0.027, 0.31, 0.51, ice, glow: true)
            addFootprint(x, 20.7, 0.58, 0.86)
        }
        sign("JUNIPER FUEL", at: SCNVector3(16.63, 3.28, 20.8), yaw: -.pi / 2, width: 3.05, color: amber)

        facade(x: 23.0, z: -21.2, width: 5.5, depth: 6.3, height: 4.8, color: steelBlue,
               face: -1, windowColor: ice, name: "TOWN PATROL")
        box(19.8, 0.15, -21.1, 1.1, 0.30, 2.1, concrete, bevel: 0.035)
        box(19.52, 0.05, -21.1, 0.53, 0.15, 2.2, concrete, bevel: 0.028)
    }

    private var steelBlue: UIColor { UIColor(red: 0.24, green: 0.37, blue: 0.46, alpha: 1) }

    private func buildWorkshopInterior() {
        let floor = UIColor(red: 0.32, green: 0.22, blue: 0.14, alpha: 1)
        let wall = UIColor(red: 0.27, green: 0.34, blue: 0.34, alpha: 1)
        let violet = UIColor(red: 0.35, green: 0.38, blue: 0.80, alpha: 1)
        box(60, -0.20, 0.5, 10.5, 0.42, 11.7, floor).geometry?.firstMaterial =
            texturedMaterial(color: floor, variation: 15, repeats: 11)
        box(60, 3.47, 0.5, 10.5, 0.25, 11.7, dark)
        for x in [54.8 as Float, 65.2] { box(x, 1.72, 0.5, 0.21, 3.45, 11.7, wall) }
        for z in [-5.3 as Float, 6.3] { box(60, 1.72, z, 10.5, 3.45, 0.22, wall) }
        for x in 55...65 {
            box(Float(x), 3.28, 0.52, 0.12, 0.21, 11.55, dark)
        }
        for x in 56...64 {
            box(Float(x), 0.017, 0.52, 0.011, 0.009, 11.5, UIColor(white: 0.16, alpha: 1))
        }
        for (x, z, yaw) in [(57 as Float, -3.4 as Float, 0 as Float), (60, -3.4, 0), (63, -3.4, 0)] {
            model("RelayBench", at: SCNVector3(x, 0.0, z), yaw: yaw)
            addFootprint(x, z, 1.92, 0.90)
        }
        for idx in 0..<4 {
            let z = -1.3 + Float(idx) * 1.50
            box(64.2, 1.33, z, 0.79, 2.65, 0.89, dark, bevel: 0.04)
            for level in 0..<5 {
                let y = 0.55 + Float(level) * 0.36
                box(63.8, y, z, 0.035, 0.11, 0.72, level == 3 ? jade : concrete, glow: level == 3)
            }
            addFootprint(64.2, z, 0.79, 0.89)
        }
        box(55.12, 1.81, 0.2, 0.19, 1.35, 3.25, dark, bevel: 0.04)
        for i in 0..<3 {
            box(55.24, 1.8, Float(i) * 1.065 - 0.87, 0.02, 1.14, 0.99, steelBlue, glow: true)
        }
        box(55.93, 0.55, 0.2, 1.47, 0.17, 3.05, dark, bevel: 0.04)
        box(55.93, 1.22, 0.2, 1.47, 0.15, 3.05, floor, bevel: 0.04)
        for z in [-1.07 as Float, 1.47] {
            box(56.59, 0.62, z, 0.087, 1.25, 0.089, dark)
        }
        for i in 0..<5 {
            let z = Float(i) * 0.54 - 0.88
            box(55.94, 0.74, z, 1.03, 0.29, 0.42, i % 2 == 0 ? steelBlue : rust, bevel: 0.04)
            box(56.48, 0.76, z, 0.019, 0.10, 0.22, dark, bevel: 0.01)
            cylinder(55.78, 1.36, z, radius: 0.13, height: 0.16, color: i % 2 == 0 ? amber : steelBlue)
        }
        addFootprint(55.93, 0.2, 1.47, 3.05)
        box(60, 0.019, -1.78, 5.2, 0.026, 1.77, steelBlue, bevel: 0.009)
        for x in [57.51 as Float, 62.49] {
            box(x, 0.035, -1.78, 0.11, 0.009, 1.70, amber)
        }
        box(60, 1.08, 6.17, 1.37, 2.16, 0.09, rust, bevel: 0.06)
        sign("STREET EXIT", at: SCNVector3(60, 2.41, 6.10), yaw: .pi, width: 1.32, color: amber)
        sign("PROCESS • PACK • STORE", at: SCNVector3(60, 2.68, -5.14), yaw: 0, width: 4.04, color: jade)
        for (z, tint) in [(-2.2 as Float, violet), (2.1, UIColor(red: 0.91, green: 0.79, blue: 0.62, alpha: 1))] {
            box(60, 3.14, z, 3.7, 0.045, 0.10, tint, glow: true)
            let point = SCNNode()
            point.position = SCNVector3(60, 2.96, z)
            point.light = SCNLight()
            point.light?.type = .omni
            point.light?.color = tint
            point.light?.intensity = 355
            point.light?.attenuationEndDistance = 10.5
            scene.rootNode.addChildNode(point)
        }
    }
}
