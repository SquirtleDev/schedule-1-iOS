import AVFoundation

final class HarborSound {
    private var ambient: AVAudioPlayer?
    private var click: AVAudioPlayer?
    private var shipment: AVAudioPlayer?
    private let narrator = AVSpeechSynthesizer()

    init() {
        try? AVAudioSession.sharedInstance().setCategory(.ambient, mode: .default, options: [.mixWithOthers])
        ambient = player("Harbor")
        ambient?.numberOfLoops = -1
        ambient?.volume = 0.65
        click = player("Click")
        shipment = player("Shipment")
    }

    func setActive(_ active: Bool) {
        if active { ambient?.play() } else { ambient?.pause() }
    }

    func acknowledge(delivery: Bool) {
        let cue = delivery ? shipment : click
        cue?.currentTime = 0
        cue?.play()
    }

    func speak(_ text: String, speaker: String) {
        stopSpeech()
        let line = AVSpeechUtterance(string: text)
        let locale = ["Inez": "en-GB", "Sol": "en-AU"][speaker] ?? "en-US"
        line.voice = AVSpeechSynthesisVoice(language: locale)
        line.rate = speaker == "Mina" ? 0.47 : 0.43
        line.pitchMultiplier = speaker == "Sol" ? 0.87 : 1.0
        narrator.speak(line)
    }

    func stopSpeech() { narrator.stopSpeaking(at: .immediate) }

    private func player(_ name: String) -> AVAudioPlayer? {
        guard let url = Bundle.main.url(forResource: name, withExtension: "wav", subdirectory: "Audio") else {
            return nil
        }
        let player = try? AVAudioPlayer(contentsOf: url)
        player?.prepareToPlay()
        return player
    }
}
