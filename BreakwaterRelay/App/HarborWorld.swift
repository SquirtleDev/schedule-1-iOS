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
    private var previousTime: CFTimeInterval?
    private var previousButtons: Set<PadButton> = []
    private var previousController: GCController?

    private enum PadButton: Hashable { case use, back, log, map, up, down, pause }

    init(session: PlaySession) { self.session = session }

    func connect(_ view: SCNView) {
        view.scene = harbor.scene
        view.pointOfView = harbor.camera
        view.antialiasingMode = .multisampling2X
        view.preferredFramesPerSecond = 60
        view.backgroundColor = UIColor(red: 0.095, green: 0.155, blue: 0.20, alpha: 1)
        view.isPlaying = true
        placeCamera()
        let timer = CADisplayLink(target: self, selector: #selector(frame(_:)))
        timer.add(to: .main, forMode: .common)
        self.timer = timer
    }

    func stop() { timer?.invalidate(); timer = nil }

    @objc private func frame(_ timer: CADisplayLink) {
        let dt = Float(min(0.05, timer.timestamp - (previousTime ?? timer.timestamp)))
        previousTime = timer.timestamp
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
                (.pause, pad.buttonMenu.isPressed)
            ]
            let pressed = Set(input.filter { $0.1 }.map { $0.0 })
            let tapped = pressed.subtracting(previousButtons)
            previousButtons = pressed
            if tapped.contains(.pause) || tapped.contains(.back) { session.back() }
            if tapped.contains(.up) { session.navigate(-1) }
            if tapped.contains(.down) { session.navigate(1) }
            if tapped.contains(.use) { session.interact() }
            if session.panel == nil {
                if tapped.contains(.log) { session.show(.log) }
                if tapped.contains(.map) { session.show(.map) }
            }
        }

        if session.panel == nil {
            let stickX = filtered(pad?.leftThumbstick.xAxis.value ?? 0)
            let stickY = filtered(pad?.leftThumbstick.yAxis.value ?? 0)
            let x = stickX == 0 ? Float(session.motion.dx) : stickX
            let y = stickY == 0 ? Float(session.motion.dy) : stickY
            let lookX = filtered(pad?.rightThumbstick.xAxis.value ?? 0)
            let lookY = filtered(pad?.rightThumbstick.yAxis.value ?? 0)
            session.turn(x: lookX * dt * 2.5, y: -lookY * dt * 2)
            let pace = dt * 6.2 / max(1, hypotf(x, y))
            let sine = sinf(session.yaw)
            let cosine = cosf(session.yaw)
            let nextX = session.x + (cosine * x - sine * y) * pace
            let nextZ = session.z + (-sine * x - cosine * y) * pace
            if harbor.canWalk(x: nextX, z: session.z) { session.x = nextX }
            if harbor.canWalk(x: session.x, z: nextZ) { session.z = nextZ }
            session.updateNearby()
        }
        placeCamera()
        harbor.update(day: session.campaign.day, active: session.campaign.contract?.site)
    }

    private func filtered(_ input: Float) -> Float {
        let amount = abs(input)
        guard amount > 0.15 else { return 0 }
        return (input >= 0 ? 1 : -1) * (amount - 0.15) / 0.85
    }

    private func placeCamera() {
        harbor.camera.position = SCNVector3(session.x, 1.7, session.z)
        harbor.camera.eulerAngles = SCNVector3(session.pitch, session.yaw, 0)
    }
}

final class HarborScene {
    let scene = SCNScene()
    let camera = SCNNode()
    private let skyLight = SCNLight()
    private let directional = SCNLight()
    private var lastDay = 0
    private var activeSite: Site?
    private var indicators: [Site: SCNNode] = [:]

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
        scene.fogStartDistance = 28
        scene.fogEndDistance = 92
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
        update(day: 1, active: .clinic)
    }

    func canWalk(x: Float, z: Float) -> Bool {
        guard x >= -27, x <= 27, z >= -33, z <= 27 else { return false }
        return !footprints.contains {
            abs(x - $0.x) < $0.width / 2 + 0.34 && abs(z - $0.z) < $0.depth / 2 + 0.34
        }
    }

    func update(day: Int, active: Site?) {
        if day != lastDay {
            lastDay = day
            let dawn = day % 3 == 0
            let sky = dawn ? UIColor(red: 0.26, green: 0.28, blue: 0.33, alpha: 1)
                           : UIColor(red: 0.092, green: 0.15, blue: 0.205, alpha: 1)
            scene.background.contents = sky
            scene.fogColor = sky
            skyLight.intensity = dawn ? 670 : 490
            directional.intensity = dawn ? 620 : 390
        }
        if active != activeSite {
            activeSite = active
            for (site, beacon) in indicators {
                beacon.geometry?.firstMaterial = material(site == active ? jade : amber, glow: true)
            }
        }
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
               windowColor: amber, name: "RELAY WORKSHOP")
        facade(x: 18.7, z: 10.4, width: 8.8, depth: 9, height: 6.7, color: UIColor(red: 0.22, green: 0.36, blue: 0.36, alpha: 1), face: -1,
               windowColor: jade, name: "DOCK SUPPLY")
        facade(x: -19.6, z: -10.6, width: 9.4, depth: 9.4, height: 7.8, color: UIColor(red: 0.35, green: 0.41, blue: 0.49, alpha: 1), face: 1,
               windowColor: ice, name: "LANTERN CLINIC")
        facade(x: 19.4, z: -9.6, width: 9.8, depth: 10.5, height: 5.8, color: rust, face: -1,
               windowColor: amber, name: "TIDEWORKS")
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
        sign("SIGNAL STATION", at: SCNVector3(0, 3.3, -30.33), yaw: 0, width: 4.2, color: jade)

        for site in Site.allCases {
            let (x, z) = site.location
            cylinder(x, 0.10, z, radius: 0.56, height: 0.19, color: dark)
            cylinder(x, 0.40, z, radius: 0.10, height: 0.58, color: concrete)
            indicators[site] = box(x, 0.76, z, 0.34, 0.16, 0.34, amber, glow: true, bevel: 0.045)
        }
        dockworker(at: .supply, coat: jade, cap: dark, facing: -.pi / 2)
        dockworker(at: .clinic, coat: ice, cap: dark, facing: .pi / 2)
        dockworker(at: .pumping, coat: rust, cap: amber, facing: -.pi / 2)
        dockworker(at: .tower, coat: concrete, cap: jade, facing: 0)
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

    private func dockworker(at site: Site, coat: UIColor, cap: UIColor, facing: Float) {
        let (x, z) = site.location
        let figure = SCNNode()
        figure.position = SCNVector3(x + (site == .tower ? 1.4 : 0), 0.07, z - (site == .tower ? 0 : 1.35))
        figure.eulerAngles.y = facing
        scene.rootNode.addChildNode(figure)
        let skin = UIColor(red: 0.58, green: 0.34, blue: 0.23, alpha: 1)

        func part(_ x: Float, _ y: Float, _ z: Float, _ w: CGFloat, _ h: CGFloat, _ d: CGFloat,
                  _ color: UIColor, radius: CGFloat = 0.045) {
            let body = SCNBox(width: w, height: h, length: d, chamferRadius: radius)
            body.firstMaterial = material(color)
            let node = SCNNode(geometry: body)
            node.position = SCNVector3(x, y, z)
            figure.addChildNode(node)
        }

        for side in [-1 as Float, 1] {
            part(side * 0.12, 0.39, 0, 0.17, 0.57, 0.22, dark)
            part(side * 0.12, 0.11, 0.06, 0.19, 0.13, 0.29, cap)
            part(side * 0.27, 0.97, 0, 0.14, 0.45, 0.17, coat)
            part(side * 0.27, 0.72, 0, 0.11, 0.12, 0.12, skin)
        }
        part(0, 1, 0, 0.44, 0.53, 0.27, coat)
        part(0, 1.02, 0.144, 0.28, 0.04, 0.02, amber, radius: 0)
        part(0, 1.38, 0.02, 0.22, 0.23, 0.23, skin, radius: 0.07)
        part(0, 1.53, 0.02, 0.28, 0.13, 0.27, cap)
        part(0, 1.49, 0.17, 0.29, 0.035, 0.13, cap, radius: 0)
        let breathe = SCNAction.rotateBy(x: 0, y: 0.15, z: 0, duration: 2.3)
        breathe.timingMode = .easeInEaseOut
        figure.runAction(.repeatForever(.sequence([breathe, breathe.reversed()])))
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
}
