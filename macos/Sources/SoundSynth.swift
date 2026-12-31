import AppKit

@MainActor final class SoundSynth {
    var enabled = true { didSet { if !enabled { voices.forEach { $0.stop() } } } }
    private var voices = [NSSound]()
    private(set) var lastSelfSound = -10.0
    var playing:Bool { voices.contains { $0.isPlaying } }
    private var samples = [Int:Data]()
    func playEat() { play(6) }
    func play(_ id:Int) {
        let now = ProcessInfo.processInfo.systemUptime
        guard enabled, id >= 6 || now-lastSelfSound > 0.075 else { return }
        if samples[id] == nil { samples[id] = wave(id) }
        voices.removeAll { !$0.isPlaying }
        if let sound = NSSound(data:samples[id]!) { if sound.play() { voices.append(sound); lastSelfSound = now } }
    }
    private func wave(_ id:Int) -> Data {
        let count = id == 6 || id == 8 ? 33075:11025
        var data = Data()
        func word<T:FixedWidthInteger>(_ value:T) {
            withUnsafeBytes(of:value.littleEndian) { data.append(contentsOf:$0) }
        }
        data.append(contentsOf:"RIFF".utf8); word(UInt32(36+2*count))
        data.append(contentsOf:"WAVEfmt ".utf8); word(UInt32(16)); word(UInt16(1)); word(UInt16(1))
        word(UInt32(22050)); word(UInt32(44100)); word(UInt16(2)); word(UInt16(16))
        data.append(contentsOf:"data".utf8); word(UInt32(2*count))
        let f:Double = [196,247,294,330,392,440,880,660,196][id]
        for i in 0..<count {
            let t = Double(i)/22050, a = t*2*Double.pi*f
            var v:Double = 0
            switch id {
            case 0: v = (sin(a)+0.5*sin(2*a)+0.24*sin(3*a))*exp(-9*t)
            case 2: v = (sin(a)+sin(a*1.009)+0.32*sin(3*a))*exp(-5*t)
            case 8:
                v = (sin(a)+0.55*sin(1.47*a)+0.3*sin(2.71*a))*exp(-3*t)
            case 7:
                v = sin(a)*exp(-8*t)
                if t > 0.12 { v += sin(1.5*a)*exp(-9*(t-0.12)) }
            case 6:
                for start in [0.0,0.21,0.42] where t >= start {
                    v += Double.random(in:-1...1)*exp(-23*(t-start))
                }
                if t > 0.65 { v += sin(a)*exp(-7*(t-0.65)) }
                if t > 0.88 { v += sin(1.5*a)*exp(-7*(t-0.88)) }
            default:
                for k in 1...9 {
                    let hz = Double(k)*f
                    let weight = exp(-pow((hz-720)/230,2))+0.6*exp(-pow((hz-1250)/200,2))
                    v += sin(Double(k)*a)*weight*exp(-6*t)
                }
            }
            word(Int16(clamping:Int(v*10000*min(1,t*160)*min(1,Double(count-i)/500))))
        }
        return data
    }
}
