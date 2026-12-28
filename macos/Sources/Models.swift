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
enum FacingMode: Int, Codable, CaseIterable {
    case smart = 0, left = 1, right = 2
    var label:String { ["智能朝向","朝左","朝右"][rawValue] }
    func facesRight(seat:Int, count:Int, midX:CGFloat, screenMidX:CGFloat) -> Bool {
        if self != .smart { return self == .right }
        return count > 1 ? seat < count / 2 : midX < screenMidX
    }
}

struct BandSettings: Codable {
    var current = 0, side: CGFloat = 180, sound = true, order = defaultOrder
    var dockMode = DockMode.taskbar, ensembleCount = 1, point: CGPoint?
    var facingMode: FacingMode = .smart
    var musicReact: Bool = false
    var dndAuto: Bool = true

    var accessoryMode:AccessoryMode = .auto
    var affection = [0,0,0,0,0,0]
    var walkEnabled = true, sedentaryEnabled = true, nowPlayingEnabled = true

    init() {}
    init(from decoder:Decoder) throws {
        let c = try decoder.container(keyedBy:CodingKeys.self)
        current = try c.decodeIfPresent(Int.self, forKey:.current) ?? current
        side = try c.decodeIfPresent(CGFloat.self, forKey:.side) ?? side
        sound = try c.decodeIfPresent(Bool.self, forKey:.sound) ?? sound
        order = try c.decodeIfPresent([Int].self, forKey:.order) ?? order
        dockMode = try c.decodeIfPresent(DockMode.self, forKey:.dockMode) ?? dockMode
        ensembleCount = try c.decodeIfPresent(Int.self, forKey:.ensembleCount) ?? ensembleCount
        facingMode = try c.decodeIfPresent(FacingMode.self, forKey:.facingMode) ?? facingMode
        musicReact = try c.decodeIfPresent(Bool.self, forKey:.musicReact) ?? musicReact
        dndAuto = try c.decodeIfPresent(Bool.self, forKey:.dndAuto) ?? dndAuto
        accessoryMode = try c.decodeIfPresent(AccessoryMode.self, forKey:.accessoryMode) ?? .auto
        if let xp = try c.decodeIfPresent([Int].self, forKey:.affection), xp.count == 6 {
            affection = xp.map { min(Int.max-10,max(0,$0)) }
        }
        walkEnabled = try c.decodeIfPresent(Bool.self, forKey:.walkEnabled) ?? true
        sedentaryEnabled = try c.decodeIfPresent(Bool.self, forKey:.sedentaryEnabled) ?? true
        nowPlayingEnabled = try c.decodeIfPresent(Bool.self, forKey:.nowPlayingEnabled) ?? true
        point = try c.decodeIfPresent(CGPoint.self, forKey:.point)
    }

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
            else {
                fputs("ASSET_ERR: Invalid PNG \(path)\n",stderr)
                fflush(stderr)
                exit(1)
            }
            cache[key] = image
        }
        load("acc_xmas","配饰/hat_xmas")
        load("acc_cny","配饰/scarf_cny")
        load("acc_party","配饰/hat_party")
        let pets = try! FileManager.default.contentsOfDirectory(atPath:root.appendingPathComponent("音乐桌宠六人组").path)
        for i in 0..<6 {
            let file = pets.first { $0.hasPrefix("0\(i+1)-") && $0.hasSuffix(".png") }!
            load("pet\(i)", "音乐桌宠六人组/"+String(file.dropLast(4)))
            for (key,dir) in ["sitbar":"坐栏","sitbaralt":"坐栏反","sleep":"打盹","peektop":"顶趴","peekleft":"左趴","peekright":"右趴",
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
    subscript(_ key:String) -> CGImage {
        guard let image = cache[key] else {
            fputs("ASSET_ERR: Missing cached key \(key)\n",stderr)
            fflush(stderr)
            exit(1)
        }
        return image
    }
    func verifyAllLoaded() -> Bool {
        cache.count == 297 && cache.values.allSatisfy { $0.width > 0 && $0.height > 0 }
    }
}

enum AccessoryMode:Int, Codable, CaseIterable {
    case auto = 0, none = 1, xmas = 2, cny = 3, party = 4
    var label:String { ["自动","无","圣诞","围巾","派对"][rawValue] }
}
enum Emote:Int { case none = 0, happy = 1, shy = 2, pout = 3, surprised = 4 }

let localCalendar = Calendar(identifier:.gregorian)
func monthDay(_ date:Date) -> Int {
    localCalendar.component(.month,from:date)*100 + localCalendar.component(.day,from:date)
}
func birthdayRole(on date:Date) -> Int {
    [725,305,1130,919,424,602].firstIndex(of:monthDay(date)) ?? -1
}
func isLateNight(_ date:Date) -> Bool { localCalendar.component(.hour,from:date) < 5 }
func resolveAccessory(_ mode:AccessoryMode, on date:Date) -> AccessoryMode {
    guard mode == .auto else { return mode }
    if birthdayRole(on:date) >= 0 { return .party }
    switch monthDay(date) {
    case 1220...1228: return .xmas
    case 101,120...220: return .cny
    default: return .none
    }
}
func affectionLevel(_ xp:Int) -> Int { 1 + [50,120,220,360].filter { xp >= $0 }.count }
