import AppKit

struct WeatherRetry {
    private var weatherRetried: Bool = false

    mutating func nextDelay() -> Double {
        let isRetry = weatherRetried
        weatherRetried = !isRetry
        return isRetry ? 3600 : 120
    }

    mutating func reset() { weatherRetried = false }
}

let banter:[Int:(String,String)] = [
    1: ("这回音准了吧？","生，你调弦都调出前奏啦！"),
    2: ("亮，借我看一眼谱～","夹在风箱里了，等我拉开！"),
    3: ("我的拨片去哪了？","嘻嘻，在你耳朵上呀！"),
    4: ("独奏前有点紧张…","看着我，慢慢弹就好～"),
    5: ("刚才那个尾音帅吗？","嗯。再帅一次，我没录。"),
    12: ("亮，给我起个调！","咪——别跟着风箱喘气呀。"),
    13: ("糊，说好一起进的呢？","我在等你喊三二一呀！"),
    14: ("这句高音我能行吗？","放心唱，我给你垫和声。"),
    15: ("远，你也来个转音？","刚转过了。心里。"),
    23: ("谁在谱上画了猫？","那是休止符，睡着啦～"),
    24: ("风箱快拉不动了…","歇一拍，我接住你。"),
    25: ("听见手风琴的呼吸吗？","听见了，比我肺活量大。"),
    34: ("虎，我又抢拍啦！","没事，下一拍一起走～"),
    35: ("远，笑一个嘛！","刚笑了。你眨眼了。"),
    45: ("今天也辛苦啦，远。","嗯。最后一首，送给你。"),
]
let mishapLines = [
    ("啪！吉他弦断啦！","换好弦了，接着弹！"),
    ("咦？麦克风没电了！","换好电池，喂喂～"),
    ("哎呀，风箱卡住了！","顺啦，听这段手风琴～"),
    ("糟糕，麦克风拿反啦！","嘿嘿，这头才是对的！"),
    ("蕾丝袖口勾住线了…","解开了，大家继续吧～"),
    ("空调把风衣下摆吹翻了…","整理好了。刚才是特效。"),
]

func dayKey(_ date:Date) -> String {
    let c = localCalendar.dateComponents([.year,.month,.day],from:date)
    return String(format:"%04d-%02d-%02d",c.year!,c.month!,c.day!)
}

func routinePhase(_ date:Date) -> DailyRoutinePhase {
    let c = localCalendar.dateComponents([.hour,.minute,.weekday],from:date)
    switch c.hour! * 60 + c.minute! {
    case 390..<600: return .morning
    case 690..<810: return .noon
    case 900..<990: return .afternoonTea
    case 1350..., 0..<300: return .night
    default: return c.weekday == 1 || c.weekday == 7 ? .weekend : .none
    }
}

extension BandSettings {
    mutating func setOffWorkTime(_ date:Date) {
        let hour = localCalendar.component(.hour,from:date)
        let minute = localCalendar.component(.minute,from:date)
        guard hour != offWorkHour || minute != offWorkMinute else { return }
        offWorkHour = hour
        offWorkMinute = minute
        lastOffWorkDate = ""
    }
    func dueOffWork(_ date:Date) -> Bool {
        let c = localCalendar.dateComponents([.hour,.minute,.weekday],from:date)
        return offWorkAutoEnabled && c.weekday != 1 && c.weekday != 7 &&
            c.hour == offWorkHour && c.minute == offWorkMinute && lastOffWorkDate != dayKey(date)
    }
    mutating func highFive(_ id:Int) {
        affection[id] = min(Int.max-2,affection[id])+2
        highFives += 1
    }
}

struct Forecast {
    let mode:WeatherMode, temperature:Int, description:String
    var summary:String { String((mode.rawValue+" "+description).prefix(64)) }
    var reminder:String {
        switch mode {
        case .rain: return "🌧 外面有雨雪，出门记得带伞呀～"
        case .cold: return "🧣 今天有点冷（\(temperature)°C），多穿点哦～"
        case .hot: return "🍧 天气热（\(temperature)°C），来根冰棍吧～"
        case .off: return "🌤 今天天气不错（\(temperature)°C），适合排练～"
        }
    }
}

func parseWttrJSON(_ data:Data) -> Forecast? {
    struct Report:Decodable {
        struct Condition:Decodable {
            struct Description:Decodable { let value:String }
            let temperature:Int
            let weatherDesc:[Description]
            enum CodingKeys:String,CodingKey { case temp_C, weatherDesc }
            init(from decoder:Decoder) throws {
                let c = try decoder.container(keyedBy:CodingKeys.self)
                weatherDesc = try c.decode([Description].self,forKey:.weatherDesc)
                if let n = try? c.decode(Int.self,forKey:.temp_C) { temperature = n }
                else if let n = Int(try c.decode(String.self,forKey:.temp_C)) { temperature = n }
                else { throw DecodingError.dataCorruptedError(forKey:.temp_C,in:c,debugDescription:"Invalid temperature") }
            }
        }
        let current_condition:[Condition]
    }
    guard data.count <= 128*1024, let report = try? JSONDecoder().decode(Report.self,from:data),
          let current = report.current_condition.first, let raw = current.weatherDesc.first?.value else { return nil }
    let desc = String(raw.prefix(64)).replacingOccurrences(of:"[\r\n\t]",with:" ",options:.regularExpression)
        .trimmingCharacters(in:.whitespacesAndNewlines)
    guard !desc.isEmpty else { return nil }
    let c = current.temperature
    let wet = desc.range(of:"rain|drizzle|snow|storm|thunder|shower|sleet",options:[.regularExpression,.caseInsensitive]) != nil
    return Forecast(mode:wet ? .rain : c <= 10 ? .cold : c >= 29 ? .hot : .off,
                    temperature:c,description:desc)
}

struct HighFiveOffer {
    var hovering:Int?, offered:Int?
    var since:CGFloat = 0, end:CGFloat = 0, next:CGFloat = 0
    mutating func sample(_ id:Int?, at t:CGFloat, quiet:Bool) -> Bool {
        if hovering != id { hovering = id; since = t }
        guard let id, quiet, offered == nil, t >= next, t-since >= 2.4 else { return false }
        offered = id
        end = t+4
        next = t+45
        return true
    }
    func accepts(_ id:Int, at t:CGFloat) -> Bool { offered == id && t < end }
}

@MainActor final class Living {
    unowned let app:AppController
    private final class NoRedirect:NSObject, URLSessionTaskDelegate {
        func urlSession(_ session:URLSession,task:URLSessionTask,
                        willPerformHTTPRedirection response:HTTPURLResponse,newRequest request:URLRequest,
                        completionHandler:@escaping (URLRequest?)->Void) {
            completionHandler(nil)
        }
    }
    private var request:Task<Void,Never>?
    private var pending:Forecast?
    private var weatherRetry = WeatherRetry()
    private var nextWeather = 0.0, nextClock = 0.0
    private(set) var weather:WeatherMode
    private(set) var phase = DailyRoutinePhase.none
    private var nextChat:CGFloat = 0, nextMishap = CGFloat.random(in:90...160)
    private var offer = HighFiveOffer()
    private var previous = NSEvent.mouseLocation
    private var tilt:CGFloat = 0
    private struct Scene {
        let first:Int, second:Int?, start:CGFloat, reply:String, bias:CGFloat
        var replied = false
    }
    private var scene:Scene?
    private var curtain:PetWindow?
    private var started = 0.0
    private(set) var curtainAge:CGFloat = 0
    var busy:Bool { scene != nil || offer.offered != nil || curtain != nil }
    private var members:ArraySlice<PetCanvas> { app.pets.prefix(app.settings.ensembleCount) }
    private var available:Bool {
        !app.paused && !app.dndHidden && app.relay == nil && curtain == nil &&
        members.allSatisfy { !$0.sleeping && !$0.hover && !$0.lifting && $0.down == nil && $0.stroll == nil }
    }

    private var canStartCurtain:Bool {
        !app.paused && !app.forceSleep && !app.dndHidden && app.relay == nil && curtain == nil &&
        members.allSatisfy { !$0.hover && !$0.lifting && $0.down == nil }
    }

    init(_ owner:AppController) {
        app = owner
        weather = owner.settings.autoWeatherEnabled ? .off : owner.settings.manualWeather
    }

    func chooseWeather(_ mode:WeatherMode?) {
        request?.cancel()
        pending = nil
        var s = app.settings
        s.autoWeatherEnabled = mode == nil && !s.autoWeatherEnabled
        if let mode { s.manualWeather = mode }
        app.settings = s
        weather = s.autoWeatherEnabled ? .off : s.manualWeather
        if s.autoWeatherEnabled {
            weatherRetry.reset()
            fetch(force:true)
        }
        redraw()
    }

    private func redraw() { for pet in members { pet.needsDisplay = true } }

    private func fetch(force:Bool) {
        nextWeather = ProcessInfo.processInfo.systemUptime + weatherRetry.nextDelay()
        request = Task { [weak self] in
            let url = URL(string:"https://wttr.in/?format=j1")!
            let config = URLSessionConfiguration.ephemeral
            config.timeoutIntervalForResource = 6
            let session = URLSession(configuration:config,delegate:NoRedirect(),delegateQueue:nil)
            defer { session.invalidateAndCancel() }
            guard !Task.isCancelled,
                  let (data,response) = try? await session.data(for:URLRequest(url:url,timeoutInterval:6)),
                  (response as? HTTPURLResponse)?.statusCode == 200,
                  let forecast = parseWttrJSON(data), !Task.isCancelled,
                  let self, self.app.settings.autoWeatherEnabled else { return }
            self.weatherRetry.reset()
            self.nextWeather = ProcessInfo.processInfo.systemUptime + 3600
            self.weather = forecast.mode
            self.redraw()
            let s = self.app.settings
            if force || s.lastWeatherDate != dayKey(Date()) ||
                s.lastWeatherSummary != forecast.summary {
                self.pending = forecast
            }
        }
    }

    func cancel() {
        if scene != nil || offer.offered != nil { app.companion.clearLine() }
        scene = nil
        offer.hovering = nil
        offer.offered = nil
        tilt = 0
    }

    func consume(_ pet:PetCanvas) -> Bool {
        let r = pet.interactionRect, p = NSEvent.mouseLocation
        let distance = hypot(p.x-r.midX,p.y-(r.maxY-r.height*0.28))
        guard available, !app.pass, distance <= app.settings.side*0.69,
              offer.accepts(pet.id,at:app.time) else { return false }
        cancel()
        pet.wake()
        pet.fiveAt = app.time
        app.progress { $0.highFive(pet.id) }
        app.synth.play(7)
        app.companion.say("耶！击掌成功 ✋✨",seconds:2.6,by:pet)
        pet.express(.happy,2.6)
        return true
    }

    private func speak(_ pet:PetCanvas,_ text:String,_ duration:Double,_ mood:Emote) {
        app.companion.say(text,seconds:duration,by:pet)
        pet.express(mood,CGFloat(duration))
    }

    private func proximity(_ t:CGFloat,_ dt:CGFloat) {
        let p = NSEvent.mouseLocation, side = app.settings.side
        let speed = hypot(p.x-previous.x,p.y-previous.y)/max(1,dt*1000)
        previous = p
        var target:PetCanvas?, dx:CGFloat = 0, best = side*0.41
        if !app.pass && speed < 0.65 {
            for pet in members {
                let r = pet.interactionRect
                let x = p.x-r.midX, y = r.maxY-r.height*0.28-p.y
                let distance = hypot(x,y)
                if distance < best && y < side*0.22 && r.contains(p) && t-pet.shake > 0.85 {
                    best = distance; target = pet; dx = x
                }
            }
        }
        let desired:CGFloat = target == nil ? 0 : 3*tanh(dx*6/side+0.25)
        tilt += (desired-tilt)*(1-exp(-dt*7))
        if offer.sample(target?.id,at:t,quiet:app.companion.quiet), let target {
            speak(target,"✋ 击个掌！",4,.happy)
        }
    }

    func pose(_ pet:PetCanvas, rotation:inout CGFloat, lift:inout CGFloat) {
        let t = app.time, side = app.settings.side
        if pet.id == offer.hovering { rotation += tilt }
        if let s = scene {
            let age = t-s.start
            if pet.id == s.first {
                rotation += s.bias
                if s.second == nil && !s.replied { rotation += 6*sin(age*32)*exp(-age*2) }
            } else if pet.id == s.second { rotation -= s.bias }
        }
        if t-pet.fiveAt < 0.65 { lift -= side*0.16*sin(.pi*(t-pet.fiveAt)/0.65) }
        if curtain != nil {
            let bow = sin(CGFloat.pi*unit((curtainAge-0.45)/1.85))
            rotation += 13*bow
            lift += side*(0.08*bow-0.17*sin(CGFloat.pi*unit((curtainAge-2.45)/0.8)))
        }
    }

    func startCurtain(automatic:Bool = false) {
        guard curtain == nil, !app.dndHidden, let first = members.first else { return }
        cancel()
        app.paused = false
        if app.relay != nil { app.relay = nil; app.layout() }
        for pet in members { pet.wake() }
        let window = PetWindow(petFrame:first.panel.screen?.visibleFrame ?? app.area(NSEvent.mouseLocation))
        window.alphaValue = 0
        window.ignoresMouseEvents = true
        window.contentView = CurtainView(frame:CGRect(origin:.zero,size:window.frame.size))
        started = ProcessInfo.processInfo.systemUptime
        curtainAge = 0
        curtain = window
        window.orderFrontRegardless()
        app.progress {
            if automatic { $0.lastOffWorkDate = dayKey(Date()) }
            $0.curtainCalls += 1
        }
        app.synth.play(7)
    }

    func tick(_ now:Double,_ dt:CGFloat) {
        if let window = curtain {
            curtainAge = CGFloat(now-started)
            if app.dndHidden || curtainAge >= 5.2 {
                window.close(); curtain = nil
            } else if let view = window.contentView as? CurtainView {
                view.age = curtainAge; view.needsDisplay = true
                window.alphaValue = unit(min(curtainAge,5.2-curtainAge)*3)
            }
        }
        guard !app.dndHidden else { cancel(); return }
        if now >= nextClock {
            nextClock = now+1
            let date = Date(), current = routinePhase(date)
            if current != phase { phase = current; redraw() }
            let s = app.settings
            if s.autoWeatherEnabled && now >= nextWeather { fetch(force:false) }
            let day = dayKey(date)
            if !s.daysSeen.contains(day) || (!s.nightSeen && phase == .night) ||
                (!s.ensemble6Seen && members.count == 6) {
                app.progress {
                    if !$0.daysSeen.contains(day) { $0.daysSeen = Array(($0.daysSeen+[day]).suffix(30)) }
                    if phase == .night { $0.nightSeen = true }
                    if members.count == 6 { $0.ensemble6Seen = true }
                }
            }
            if canStartCurtain && s.dueOffWork(date) { startCurtain(automatic:true); return }
        }
        guard available else { cancel(); return }
        let t = app.time
        if let s = scene {
            let age = t-s.start, mishap = s.second == nil
            if age >= (mishap ? 3.8:4.6) { cancel() }
            else if !s.replied && age >= (mishap ? 2:2.3),
                    let speaker = members.first(where:{ $0.id == (s.second ?? s.first) }) {
                scene?.replied = true
                speak(speaker,s.reply,mishap ? 1.8:2.3,.happy)
                if mishap { app.progress { $0.mishaps += 1 } }
            }
            return
        }
        if offer.offered != nil && (app.pass || t >= offer.end) { cancel() }
        proximity(t,dt)
        if members.count < 2 { nextChat = 0 }
        else if nextChat == 0 { nextChat = t+CGFloat.random(in:55...95) }
        guard app.companion.quiet, offer.offered == nil, members.allSatisfy({ $0.idle }) else { return }
        if let forecast = pending {
            pending = nil
            app.companion.say(forecast.reminder)
            var s = app.settings
            s.lastWeatherDate = dayKey(Date())
            s.lastWeatherSummary = forecast.summary
            app.settings = s
        } else if t >= nextMishap, let a = members.randomElement() {
            nextMishap = t+CGFloat.random(in:90...160)
            let lines = mishapLines[a.id]
            cancel()
            scene = Scene(first:a.id,second:nil,start:t,reply:lines.1,bias:0)
            speak(a,lines.0,2.1,a.id.isMultiple(of:2) ? .surprised:.pout)
        } else if nextChat > 0 && t >= nextChat {
            nextChat = t+CGFloat.random(in:55...95)
            let pair = members.shuffled().prefix(2).sorted { $0.id < $1.id }
            let a = pair[0], b = pair[1]
            guard let lines = banter[a.id*10+b.id] else { return }
            cancel()
            scene = Scene(first:a.id,second:b.id,start:t,reply:lines.1,
                          bias:b.panel.frame.midX > a.panel.frame.midX ? 3:-3)
            b.express(.surprised,2.3)
            speak(a,lines.0,2.4,.happy)
        }
    }
}
