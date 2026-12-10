import AVFoundation

final class HarborSound {
    private var ambient: AVAudioPlayer?
    private var click: AVAudioPlayer?
    private var shipment: AVAudioPlayer?
    private var steps: AVAudioPlayer?
    private let narrator = AVSpeechSynthesizer()
    var effectsVolume: Float = 0.8
    var dialogueVolume: Float = 0.92

    init() {
        try? AVAudioSession.sharedInstance().setCategory(.ambient, mode: .default, options: [.mixWithOthers])
        ambient = player("Harbor")
        ambient?.numberOfLoops = -1
        ambient?.volume = 0.65
        click = player("Click")
        shipment = player("Shipment")
        steps = player("Step")
    }

    func setActive(_ active: Bool) {
        if active { ambient?.play() } else { ambient?.pause() }
    }

    func setAmbienceVolume(_ value: Float) { ambient?.volume = value }

    func footstep(quiet: Bool) {
        steps?.volume = effectsVolume * (quiet ? 0.22 : 0.42)
        steps?.currentTime = 0
        steps?.play()
    }

    func acknowledge(delivery: Bool) {
        let cue = delivery ? shipment : click
        cue?.volume = effectsVolume
        cue?.currentTime = 0
        cue?.play()
    }

    func speak(_ text: String, speaker: String) {
        stopSpeech()
        let line = AVSpeechUtterance(string: text)
        let locale = ["Margo": "en-GB", "Dex": "en-AU"][speaker] ?? "en-US"
        line.voice = AVSpeechSynthesisVoice(language: locale)
        line.rate = speaker == "Val" ? 0.47 : 0.43
        line.pitchMultiplier = speaker == "Dex" ? 0.87 : 1.0
        line.volume = dialogueVolume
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
