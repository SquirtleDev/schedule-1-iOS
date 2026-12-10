import SwiftUI

@main
struct ProbeApp: App {
    var body: some Scene {
        WindowGroup {
            ProbeView()
        }
    }
}

struct ProbeView: View {
    @AppStorage("tapCount") private var tapCount = 0

    var body: some View {
        VStack(spacing: 20) {
            Text("iOS Build Probe")
                .font(.title)
            Text("Saved taps: \(tapCount)")
                .monospacedDigit()
            Button("Add a tap") { tapCount += 1 }
                .buttonStyle(.borderedProminent)
        }
        .padding()
    }
}
