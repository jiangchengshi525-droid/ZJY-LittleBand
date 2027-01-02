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
enum RoleForm: Int, Codable, CaseIterable { case vocal = 0, instrument = 1 }
let defaultMemberForms:[RoleForm] = [.instrument,.vocal,.instrument,.vocal,.vocal,.vocal]
let instrumentLabels = ["琴","词","琴","鼓","琴","贝"]
func noteColor(_ id:Int, second:Bool) -> String {
    if second && id == 2 { return "#7EB8FF" }
    if second && id == 4 { return "#34CCFF" }
    return ["#E30719","#E94D96","#003892","#F3C62F","#00C73E","#E5C700"][id]
}

enum FacingMode: Int, Codable, CaseIterable {
    case smart = 0, left = 1, right = 2
    var label:String { ["智能朝向","朝左","朝右"][rawValue] }
    func facesRight(seat:Int, count:Int, midX:CGFloat, screenMidX:CGFloat) -> Bool {
        if self != .smart { return self == .right }
        return count > 1 ? seat < count / 2 : midX < screenMidX
    }
}


enum WeatherMode:String, Codable, CaseIterable { case off, rain, cold, hot }
enum DailyRoutinePhase { case none, morning, noon, afternoonTea, night, weekend }

struct AchievementDef:Identifiable {
    let id:String, title:String, hint:String, goal:Int
    let progress:(BandSettings)->Int
    static let all:[AchievementDef] = [
        .init(id:"first_five", title:"初次击掌", hint:"和成员击掌", goal:1) { $0.highFives },
        .init(id:"five_buddy", title:"击掌老铁", hint:"累计击掌", goal:10) { $0.highFives },
        .init(id:"pat_master", title:"摸头狂魔", hint:"摸摸脑袋", goal:20) { $0.patsTotal },
        .init(id:"snack_tycoon", title:"零食大亨", hint:"投喂零食", goal:15) { $0.feedsTotal },
        .init(id:"trash_hero", title:"废稿粉碎机", hint:"回收废稿", goal:10) { $0.trashTotal },
        .init(id:"focus_pro", title:"专注达人", hint:"完成番茄钟", goal:3) { $0.focusDone },
        .init(id:"on_time", title:"守时大师", hint:"完成倒计时", goal:3) { $0.countdowns },
        .init(id:"full_band", title:"全员集结", hint:"六人同台", goal:1) { $0.ensemble6Seen ? 1:0 },
        .init(id:"stage_saver", title:"舞台救场王", hint:"化解舞台意外", goal:5) { $0.mishaps },
        .init(id:"curtain_star", title:"完美谢幕", hint:"参加下班庆祝", goal:1) { $0.curtainCalls },
        .init(id:"night_owl", title:"深夜陪练", hint:"夜间陪伴 22:30–05:00", goal:1) { $0.nightSeen ? 1:0 },
        .init(id:"best_friend", title:"七日乐队挚友", hint:"不同日期相伴", goal:7) { $0.daysSeen.count },
    ]
}

struct BandSettings: Codable {
    var manualWeather:WeatherMode = .off
    var autoWeatherEnabled:Bool = false
    var nightSeen:Bool = false
    var ensemble6Seen:Bool = false
    var stickyFolded:Bool = false
    var offWorkAutoEnabled:Bool = true
    var offWorkHour:Int = 18
    var offWorkMinute:Int = 0
    var highFives:Int = 0
    var patsTotal:Int = 0
    var feedsTotal:Int = 0
    var trashTotal:Int = 0
    var countdowns:Int = 0
    var mishaps:Int = 0
    var curtainCalls:Int = 0
    var focusDone:Int = 0
    var stickyText:String = ""
    var lastWeatherDate:String = ""
    var lastWeatherSummary:String = ""
    var lastOffWorkDate:String = ""
    var daysSeen:[String] = []
    var unlocked:[String:String] = [:]

    var current = 0, side: CGFloat = 180, sound = true, order = defaultOrder
    var dockMode = DockMode.taskbar, ensembleCount = 1, point: CGPoint?
    var facingMode: FacingMode = .smart
    var memberForm = defaultMemberForms
    func isAltForm(_ id:Int) -> Bool { memberForm[id] != defaultMemberForms[id] }
    mutating func setGlobalForm(_ form:RoleForm) { memberForm = Array(repeating:form,count:6) }
    mutating func resetDefaultForms() { memberForm = defaultMemberForms }
    mutating func toggleMemberForm(_ id:Int) {
        memberForm[id] = memberForm[id] == .vocal ? .instrument : .vocal
    }
    var memberFacing = Array(repeating: FacingMode.smart, count: 6)

    func effectiveFacing(for id:Int) -> FacingMode {
        memberFacing[id] == .smart ? facingMode : memberFacing[id]
    }
    mutating func setGlobalFacing(_ mode:FacingMode) {
        facingMode = mode
        memberFacing = Array(repeating:.smart,count:6)
    }
    var musicReact: Bool = false
    var dndAuto: Bool = true

    var accessoryMode:AccessoryMode = .auto
    var affection = [0,0,0,0,0,0]
    var walkEnabled = true, sedentaryEnabled = true, nowPlayingEnabled = true

    init() {}
    init(from decoder:Decoder) throws {
        let c = try decoder.container(keyedBy:CodingKeys.self)
        current = (try? c.decodeIfPresent(Int.self, forKey:.current)) ?? current
        side = (try? c.decodeIfPresent(CGFloat.self, forKey:.side)) ?? side
        sound = (try? c.decodeIfPresent(Bool.self, forKey:.sound)) ?? sound
        order = (try? c.decodeIfPresent([Int].self, forKey:.order)) ?? order
        dockMode = (try? c.decodeIfPresent(DockMode.self, forKey:.dockMode)) ?? dockMode
        ensembleCount = (try? c.decodeIfPresent(Int.self, forKey:.ensembleCount)) ?? ensembleCount
        if let forms = try? c.decodeIfPresent([RoleForm].self,forKey:.memberForm), forms.count == 6 {
            memberForm = forms
        }
        if let modes = try? c.decode([FacingMode].self,forKey:.memberFacing), modes.count == 6 {
            memberFacing = modes
        }
        facingMode = (try? c.decodeIfPresent(FacingMode.self, forKey:.facingMode)) ?? facingMode
        musicReact = (try? c.decodeIfPresent(Bool.self, forKey:.musicReact)) ?? musicReact
        dndAuto = (try? c.decodeIfPresent(Bool.self, forKey:.dndAuto)) ?? dndAuto
        accessoryMode = (try? c.decodeIfPresent(AccessoryMode.self, forKey:.accessoryMode)) ?? .auto
        if let xp = try? c.decodeIfPresent([Int].self, forKey:.affection), xp.count == 6 {
            affection = xp.map { min(Int.max-10,max(0,$0)) }
        }
        walkEnabled = (try? c.decodeIfPresent(Bool.self, forKey:.walkEnabled)) ?? true
        sedentaryEnabled = (try? c.decodeIfPresent(Bool.self, forKey:.sedentaryEnabled)) ?? true
        nowPlayingEnabled = (try? c.decodeIfPresent(Bool.self, forKey:.nowPlayingEnabled)) ?? true
        manualWeather = (try? c.decodeIfPresent(WeatherMode.self, forKey:.manualWeather)) ?? manualWeather
        autoWeatherEnabled = (try? c.decodeIfPresent(Bool.self, forKey:.autoWeatherEnabled)) ?? autoWeatherEnabled
        nightSeen = (try? c.decodeIfPresent(Bool.self, forKey:.nightSeen)) ?? nightSeen
        ensemble6Seen = (try? c.decodeIfPresent(Bool.self, forKey:.ensemble6Seen)) ?? ensemble6Seen
        stickyFolded = (try? c.decodeIfPresent(Bool.self, forKey:.stickyFolded)) ?? stickyFolded
        offWorkAutoEnabled = (try? c.decodeIfPresent(Bool.self, forKey:.offWorkAutoEnabled)) ?? offWorkAutoEnabled
        offWorkHour = (try? c.decodeIfPresent(Int.self, forKey:.offWorkHour)) ?? offWorkHour
        offWorkMinute = (try? c.decodeIfPresent(Int.self, forKey:.offWorkMinute)) ?? offWorkMinute
        highFives = (try? c.decodeIfPresent(Int.self, forKey:.highFives)) ?? highFives
        patsTotal = (try? c.decodeIfPresent(Int.self, forKey:.patsTotal)) ?? patsTotal
        feedsTotal = (try? c.decodeIfPresent(Int.self, forKey:.feedsTotal)) ?? feedsTotal
        trashTotal = (try? c.decodeIfPresent(Int.self, forKey:.trashTotal)) ?? trashTotal
        countdowns = (try? c.decodeIfPresent(Int.self, forKey:.countdowns)) ?? countdowns
        mishaps = (try? c.decodeIfPresent(Int.self, forKey:.mishaps)) ?? mishaps
        curtainCalls = (try? c.decodeIfPresent(Int.self, forKey:.curtainCalls)) ?? curtainCalls
        focusDone = (try? c.decodeIfPresent(Int.self, forKey:.focusDone)) ?? focusDone
        stickyText = (try? c.decodeIfPresent(String.self, forKey:.stickyText)) ?? stickyText
        lastWeatherDate = (try? c.decodeIfPresent(String.self, forKey:.lastWeatherDate)) ?? lastWeatherDate
        lastWeatherSummary = (try? c.decodeIfPresent(String.self, forKey:.lastWeatherSummary)) ?? lastWeatherSummary
        lastOffWorkDate = (try? c.decodeIfPresent(String.self, forKey:.lastOffWorkDate)) ?? lastOffWorkDate
        daysSeen = (try? c.decodeIfPresent([String].self, forKey:.daysSeen)) ?? daysSeen
        unlocked = (try? c.decodeIfPresent([String:String].self, forKey:.unlocked)) ?? unlocked
        stickyText = cleanNote(stickyText)
        if !(0...23).contains(offWorkHour) { offWorkHour = 18 }
        if !(0...59).contains(offWorkMinute) { offWorkMinute = 0 }
        point = try? c.decodeIfPresent(CGPoint.self, forKey:.point)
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
        load("acc_bstar","配饰/crown_bstar")
        load("prop_umbrella","配饰/prop_umbrella")
        load("prop_earmuffs","配饰/prop_earmuffs")
        load("prop_popsicle","配饰/prop_popsicle")
        load("prop_coffee","配饰/prop_coffee")
        load("prop_lamp","配饰/prop_lamp")
        let pets = try! FileManager.default.contentsOfDirectory(atPath:root.appendingPathComponent("音乐桌宠六人组").path)
        for i in 0..<6 {
            let file = pets.first { $0.hasPrefix("0\(i+1)-") && $0.hasSuffix(".png") }!
            load("pet\(i)", "音乐桌宠六人组/"+String(file.dropLast(4)))
            for (key,dir) in ["petform":"盘腿形态","sitbarform":"坐栏形态","sitbaraltform":"坐栏形态反","petanimal":"盘腿动物","sitbaranimal":"坐栏动物","sitbaraltanimal":"坐栏动物反","petbstar":"盘腿寿星","sitbarbstar":"坐栏寿星","sitbaraltbstar":"坐栏寿星反","petparty":"盘腿派对","sitbarparty":"坐栏派对","sitbaraltparty":"坐栏派对反","petcny":"盘腿围巾","sitbarcny":"坐栏围巾","sitbaraltcny":"坐栏围巾反","petxmas":"盘腿圣诞","sitbar":"坐栏","sitbaralt":"坐栏反","sitbarxmas":"坐栏圣诞","sitbaraltxmas":"坐栏圣诞反","sleep":"打盹","peektop":"顶趴","peekleft":"左趴","peekright":"右趴",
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
        cache.count == 411 && cache.values.allSatisfy { $0.width > 0 && $0.height > 0 }
    }
}

enum AccessoryMode:Int, Codable, CaseIterable {
    case auto = 0, none = 1, xmas = 2, cny = 3, party = 4, birthdayStar = 5, animal = 6
    var label:String { ["自动","无","圣诞","围巾","派对","寿星","动物"][rawValue] }
}
enum Emote:Int { case none = 0, happy = 1, shy = 2, pout = 3, surprised = 4 }

let localCalendar = Calendar(identifier:.gregorian)
func monthDay(_ date:Date) -> Int {
    localCalendar.component(.month,from:date)*100 + localCalendar.component(.day,from:date)
}
func effectiveAccessory(for roleId:Int, resolved:AccessoryMode, birthdayRole:Int) -> AccessoryMode {
    resolved == .party && roleId == birthdayRole ? .birthdayStar : resolved
}

func birthdayRole(on date:Date) -> Int {
    [725,305,1130,919,424,602].firstIndex(of:monthDay(date)) ?? -1
}
func isLateNight(_ date:Date) -> Bool { routinePhase(date) == .night }
private func adjacentDays(_ date:Date) -> [Date] {
    [0,-1,1].compactMap { localCalendar.date(byAdding:.day,value:$0,to:date) }
}
func birthdayWindowRole(on date:Date) -> Int {
    for day in adjacentDays(date) {
        let role = birthdayRole(on:day)
        if role >= 0 { return role }
    }
    return -1
}
func isChristmasWindow(on date:Date) -> Bool {
    (1224...1226).contains(monthDay(date))
}
func isNewYearWindow(on date:Date) -> Bool {
    [1231,101,102].contains(monthDay(date))
}
func isLunarNewYearWindow(on date:Date) -> Bool {
    var lunar = Calendar(identifier:.chinese)
    lunar.timeZone = localCalendar.timeZone
    return adjacentDays(date).contains { day in
        let parts = lunar.dateComponents(in:lunar.timeZone,from:day)
        return parts.month == 1 && parts.day == 1 && !(parts.isLeapMonth ?? false)
    }
}
func resolveAccessory(_ mode:AccessoryMode, on date:Date) -> AccessoryMode {
    guard mode == .auto else { return mode }
    if birthdayWindowRole(on:date) >= 0 { return .party }
    if isChristmasWindow(on:date) { return .xmas }
    if isNewYearWindow(on:date) || isLunarNewYearWindow(on:date) { return .cny }
    return .none
}
func affectionLevel(_ xp:Int) -> Int { 1 + [50,120,220,360].filter { xp >= $0 }.count }
