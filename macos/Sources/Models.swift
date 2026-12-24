import AppKit

let names = ["生","醒","亮","糊","虎","远"]
let defaultOrder = [0,1,3,5,2,4]
let colors = ["#EF3952","#FFC328","#559DEF","#FF80A1","#E6667A","#558EFF"]
let tones = ["#FFE6E3","#FFF1CB","#DFF0FF","#FFE3EF","#F6EADB","#E5E6FA"]
func ink(_ hex: String) -> NSColor {
    let n = Int(hex.dropFirst(), radix:16)!
    return NSColor(srgbRed: CGFloat(n >> 16)/255, green: CGFloat(n >> 8 & 255)/255,
                   blue: CGFloat(n & 255)/255, alpha:1)
}
enum DockMode: String, Codable, CaseIterable {
    case free, taskbar, peekLeft, peekRight, peekTop
    var label: String {
        switch self {
        case .free: return "自由"
        case .taskbar: return "坐这里"
        case .peekTop: return "顶缘探头"
        case .peekLeft: return "左缘探头"
        case .peekRight: return "右缘探头"
        }
    }
}
struct BandSettings: Codable {
    var current = 0, side: CGFloat = 180, sound = true, order = defaultOrder
    var dockMode = DockMode.taskbar, ensembleCount = 1, point: CGPoint?
    func save(_ db: UserDefaults = .standard) {
        db.set(try? JSONEncoder().encode(self), forKey:"band")
    }
    static func load(_ db: UserDefaults = .standard) -> Self {
        guard let data = db.data(forKey:"band"),
              var s = try? JSONDecoder().decode(Self.self, from:data) else { return Self() }
        if s.order.sorted() != Array(0..<6) { s.order = defaultOrder }
        if !names.indices.contains(s.current) { s.current = 0 }
        if ![1,2,3,6].contains(s.ensembleCount) { s.ensembleCount = 1 }
        s.side = min(360,max(100,s.side))
        return s
    }
}
final class AssetLibrary {
    static let shared = AssetLibrary()
    private var cache = [String:CGImage]()
    private init() {
        let args = CommandLine.arguments
        var root = Bundle.main.resourceURL!.appendingPathComponent("Assets")
        if let i = args.firstIndex(of:"--assets"), i+1 < args.count {
            root = URL(fileURLWithPath:args[i+1])
        }
        func load(_ key:String, _ path:String) {
            let url = root.appendingPathComponent(path+".png")
            guard let provider = CGDataProvider(url:url as CFURL),
                  let image = CGImage(pngDataProviderSource:provider,decode:nil,
                                      shouldInterpolate:true,intent:.defaultIntent)
            else { fatalError("Invalid PNG: "+path) }
            cache[key] = image
        }
        let pets = try! FileManager.default.contentsOfDirectory(atPath:root.appendingPathComponent("音乐桌宠六人组").path)
        for i in 0..<6 {
            let file = pets.first { $0.hasPrefix("0\(i+1)-") && $0.hasSuffix(".png") }!
            load("pet\(i)", "音乐桌宠六人组/"+String(file.dropLast(4)))
            for (key,dir) in ["sitbar":"坐栏","sleep":"打盹","peektop":"顶趴","peekleft":"左趴","peekright":"右趴",
                              "lift":"拎起","stand":"站姿","side":"侧走","sideb":"侧走B","walk":"接班","look":"回头"] {
                load(key+String(i),dir+"/\(i)")
            }
            for j in 0..<20 {
                let f = String(format:"%02d",j)
                load("vid\(i)_"+f,"过渡视频帧/\(i)/frame_"+f)
                if j < 16 { load("wvid\(i)_"+f,"走路视频帧/\(i)/frame_"+f) }
            }
        }
    }
    subscript(_ key:String) -> CGImage { cache[key]! }
    func verifyAllLoaded() -> Bool {
        cache.count == 288 && cache.values.allSatisfy { $0.width > 0 && $0.height > 0 }
    }
}
