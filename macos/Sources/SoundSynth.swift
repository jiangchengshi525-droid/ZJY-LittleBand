import AppKit

@MainActor final class SoundSynth {
    var enabled = true { didSet { if !enabled { voices.forEach { $0.stop() } } } }
    private var voices = [NSSound]()
    private(set) var lastSelfSound = -10.0
    var playing:Bool { voices.contains { $0.isPlaying } }
    private var samples = [Int:Data]()
    func playEat() { play(6) }
    private var pitch = 0
    func soundSlot(for roleId:Int, form:RoleForm) -> Int {
        if roleId >= 6 { return roleId }
        if form == .vocal { return roleId == 5 ? 5 : 1 }
        return [0,9,2,10,11,12][roleId]
    }
    func play(_ id:Int,form:RoleForm = .vocal) {
        let now = ProcessInfo.processInfo.systemUptime
        guard enabled, id >= 6 || now-lastSelfSound > 0.075 else { return }
        let slot = soundSlot(for:id,form:form)
        let k = slot >= 9 ? pitch : 0
        if slot >= 9 { pitch = (pitch+1)%5 }
        let key = slot*5+k
        if samples[key] == nil { samples[key] = wave(slot,k:k) }
        voices.removeAll { !$0.isPlaying }
        if let sound = NSSound(data:samples[key]!) { if sound.play() { voices.append(sound); lastSelfSound = now } }
    }
    func wave(_ id:Int,k:Int = 0) -> Data {
        let count = id == 6 || id == 8 ? 33075:11025
        var data = Data()
        func word<T:FixedWidthInteger>(_ value:T) {
            withUnsafeBytes(of:value.littleEndian) { data.append(contentsOf:$0) }
        }
        data.append(contentsOf:"RIFF".utf8); word(UInt32(36+2*count))
        data.append(contentsOf:"WAVEfmt ".utf8); word(UInt32(16)); word(UInt16(1)); word(UInt16(1))
        word(UInt32(22050)); word(UInt32(44100)); word(UInt16(2)); word(UInt16(16))
        data.append(contentsOf:"data".utf8); word(UInt32(2*count))
        let pitches:[Double] = [261.63,329.63,392,440,329.63]
        let base:[Double] = [196,247,294,330,392,185.25,880,660,196]
        let f = id >= 9 ? pitches[k] : base[id]
        var previousNoise = 0.0
        for i in 0..<count {
            let t = Double(i)/22050, a = t*2*Double.pi*f
            var v:Double = 0
            switch id {
            case 0: v = (sin(a)+0.5*sin(2*a)+0.24*sin(3*a))*exp(-9*t)
            case 2: v = (sin(a)+sin(a*1.009)+0.32*sin(3*a))*exp(-5*t)
            case 9,10:
                let noise = Double.random(in:-1...1)
                let hiss = noise-previousNoise
                previousNoise = noise
                if id == 9 {
                    let stroke = sin(38*t)
                    v = 0.42*hiss*stroke*stroke*exp(-10*t)
                    v += 0.72*sin(4*a)*exp(-10*t) + 0.28*sin(6*a)*exp(-15*t)
                } else if k%3 == 0 {
                    v = 1.8*sin(345*t+12*(1-exp(-55*t)))*exp(-13*t)
                } else if k%3 == 1 {
                    v = (noise+sin(1160*t))*exp(-19*t)
                } else {
                    v = hiss*exp(-37*t)
                }
            case 11:
                let upper = 0.52*sin(4*a)+0.37*sin(6*a)
                v = (sin(a)+0.66*sin(2*a)+upper)*exp(-8*t)
            case 12:
                v = (1.35*sin(0.5*a)+0.42*sin(a)+0.16*sin(1.5*a))*exp(-6*t)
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
