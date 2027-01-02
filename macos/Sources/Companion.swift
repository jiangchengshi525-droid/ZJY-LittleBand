import AppKit
import IOKit.ps
import Network

enum Snack:String, CaseIterable {
    case candy = "🍬 糖果", coffee = "☕ 咖啡", cake = "🍰 蛋糕"
}

struct ReminderItem:Identifiable {
    let id = UUID()
    let dueWallTime:TimeInterval
    let text:String

    func remaining(at wallNow:TimeInterval) -> TimeInterval {
        max(0,dueWallTime-wallNow)
    }
}

struct ReminderQueue {
    private(set) var items = [ReminderItem]()
    mutating func add(_ text:String, minutes:Int, wallNow:TimeInterval) {
        guard (0...10080).contains(minutes) else { return }
        let message = cleanLine(text)
        items.append(ReminderItem(dueWallTime:wallNow+Double(minutes)*60,
                                  text:message.isEmpty ? "时间到啦～" : message))
        items.sort { $0.dueWallTime < $1.dueWallTime }
    }
    mutating func cancel(_ id:UUID) { items.removeAll { $0.id == id } }
    mutating func takeDue(wallNow:TimeInterval, hidden:Bool) -> ReminderItem? {
        guard !hidden, let item = items.first, item.dueWallTime <= wallNow else { return nil }
        return items.removeFirst()
    }
}

func cleanLine(_ value:String) -> String {
    String(value.split(whereSeparator:{ $0.isWhitespace }).joined(separator:" ").prefix(38))
}

struct ActiveClock {
    private(set) var seconds = 0.0
    mutating func advance(dt:Double, idle:Double) -> Bool {
        if idle >= 300 { seconds = 0 }
        else if dt > 0 && dt <= 15 { seconds += dt }
        guard seconds >= 3600 else { return false }
        seconds = 0
        return true
    }
}

struct Circles {
    private var samples = [(Double,CGFloat)]()
    private var previous:CGFloat?
    mutating func sample(angle:CGFloat, now:Double) -> Bool {
        defer { previous = angle }
        samples.removeAll { now-$0.0 > 1.8 }
        if let last = previous, let start = samples.last {
            let delta = angle-last
            samples.append((now,start.1+atan2(sin(delta),cos(delta))))
        } else { samples.append((now,0)) }
        guard let first = samples.first, let end = samples.last,
              abs(end.1-first.1) >= 4 * CGFloat.pi - 0.000001 else { return false }
        samples.removeAll()
        return true
    }
}

private func internalBattery() -> (ac:Bool, low:Bool)? {
    let snapshot:Unmanaged<CFTypeRef>? = IOPSCopyPowerSourcesInfo()
    guard let info = snapshot?.takeRetainedValue() else { return nil }
    let sources:Unmanaged<CFArray>? = IOPSCopyPowerSourcesList(info)
    guard let list = sources?.takeRetainedValue() else { return nil }
    for source in list as NSArray {
        let description:Unmanaged<CFDictionary>? = IOPSGetPowerSourceDescription(info,source as CFTypeRef)
        guard let data = description?.takeUnretainedValue() as? [String:Any],
              data[kIOPSTypeKey] as? String == kIOPSInternalBatteryType,
              let state = data[kIOPSPowerSourceStateKey] as? String,
              let capacity = data[kIOPSCurrentCapacityKey] as? Int,
              let maximum = data[kIOPSMaxCapacityKey] as? Int, maximum > 0 else { continue }
        let ac = state == kIOPSACPowerValue
        return (ac,!ac && capacity*5 < maximum)
    }
    return nil
}

@MainActor final class Companion:NSObject {
    unowned let app:AppController
    private let monitor = NWPathMonitor()
    private var connected:Bool?, plugged:Bool?
    private var player:Notification.Name?
    private var lastAnnouncedTrack = ""
    private var nextPaste = 0.0, nextPower = 0.0, nextClock = 0.0, lastPaste = -10.0
    private var change = 0
    private var active = ActiveClock()
    private var lastClock = ProcessInfo.processInfo.systemUptime
    private var bubble = TimerBadge(frame:.zero)
    private var message = "", until = 0.0
    private var alert:String?
    private var alertEnd = Double.infinity
    var showingAlert:Bool { alert != nil }
    func showTimedAlert(_ title:String,now:Double) {
        alert = title+"    ×"
        alertEnd = now+10
    }
    private(set) var accessory = AccessoryMode.none
    private(set) var birthdayId = -1
    private(set) var night = false, tired = false
    private(set) var stretch:CGFloat = -10
    private var visible:ArraySlice<PetCanvas> { app.pets.prefix(app.settings.ensembleCount) }

    init(_ owner:AppController) { app = owner; super.init() }

    func start() {
        change = NSPasteboard.general.changeCount
        monitor.pathUpdateHandler = { [weak self] path in
            let online = path.status == .satisfied
            DispatchQueue.main.async { [weak self] in self?.network(online) }
        }
        monitor.start(queue:DispatchQueue(label:"LittleBand.path"))
        for name in ["com.apple.Music.playerInfo","com.spotify.client.PlaybackStateChanged"] {
            DistributedNotificationCenter.default().addObserver(self,selector:#selector(playback(_:)),
                name:Notification.Name(name),object:nil)
        }
    }
    func stop() {
        monitor.cancel()
        DistributedNotificationCenter.default().removeObserver(self)
        bubble.hide()
    }
    private func network(_ online:Bool) {
        defer { connected = online }
        if connected != online && (connected != nil || !online) {
            say(online ? "网络回来啦 ✨" : "咦？好像断网啦 ❓")
        }
    }
    func resetNowPlaying() {
        lastAnnouncedTrack = ""
        if !app.track.isEmpty { app.track = "" }
    }
    @objc private func playback(_ note:Notification) {
        guard app.settings.nowPlayingEnabled else { resetNowPlaying(); return }
        guard let info = note.userInfo,
              let state = info["Player State"] as? String else { return }
        guard state == "Playing" else {
            if player == note.name { app.track = "" }
            return
        }
        let name = cleanLine(info["Name"] as? String ?? "")
        guard !name.isEmpty else { return }
        let artist = cleanLine(info["Artist"] as? String ?? "")
        let title = cleanLine("《"+name+"》"+(artist.isEmpty ? "" : " - "+artist))
        player = note.name
        if title != app.track {
            app.track = title
            if title != lastAnnouncedTrack {
                say(cleanLine("🎵 正在播放："+title))
                lastAnnouncedTrack = title
            }
        }
    }
    private weak var speaker:PetCanvas?
    var quiet:Bool { alert == nil && ProcessInfo.processInfo.systemUptime >= until }
    func clearLine() {
        speaker = nil
        until = 0
        if alert == nil { bubble.hide() }
        for pet in visible { pet.expressionEnd = -10; pet.needsDisplay = true }
    }
    func say(_ title:String, seconds:Double = 4, by pet:PetCanvas? = nil) {
        if pet == nil { app.living.cancel() }
        speaker = pet
        message = title
        until = ProcessInfo.processInfo.systemUptime + seconds
    }
    private func celebrate() {
        app.forceSleep = false
        app.cheer = app.time
        for pet in visible { pet.cancelWalk(); pet.lastInteract = app.time; pet.confetti = app.time }
        if !app.dndHidden { app.synth.play(7) }
    }
    func feed(_ snack:Snack) {
        guard app.relay == nil else { return }
        app.forceSleep = false
        var xp = app.settings.affection
        var levels = [String]()
        for pet in visible {
            pet.cancelWalk()
            pet.lastInteract = app.time
            pet.snack = String(snack.rawValue.prefix(1))
            pet.fed = app.time
            pet.express(.happy,2.8)
            let id = pet.id, before = affectionLevel(xp[id])
            xp[id] = min(Int.max-10,xp[id]) + (visible.count == 1 ? 10:6)
            let level = affectionLevel(xp[id])
            if level > before { levels.append(names[id]+" Lv."+String(level)) }
        }
        app.progress { $0.affection = xp; $0.feedsTotal += 1 }
        if levels.isEmpty {
            say("好吃！♥ +"+(visible.count == 1 ? "10" : "6"))
            if !app.dndHidden { app.synth.playEat() }
        } else {
            celebrate()
            say("♥ 好感升级！"+levels.joined(separator:" · "))
        }
    }
    private func daily(_ date:Date) {
        let cal = localCalendar
        let day = String(format:"%04d-%02d-%02d",cal.component(.year,from:date),
                         cal.component(.month,from:date),cal.component(.day,from:date))
        let m = cal.component(.hour,from:date)*60 + cal.component(.minute,from:date)
        func once(_ key:String) -> Bool {
            let db = UserDefaults.standard
            guard db.string(forKey:key) != day else { return false }
            db.set(day,forKey:key)
            return true
        }
        let phase = routinePhase(date)
        let role = birthdayRole(on:date)
        if role >= 0 && once("birthday") {
            celebrate()
            say("🎂 今天是"+names[role]+"的生日（"+String(day.suffix(5))+"）！生日快乐呀 🎉",seconds:7)
        } else if phase == .morning && once("morning") {
            stretch = app.time
            for pet in visible { pet.lastInteract = app.time }
            say("☕ 早安～喝口咖啡，一起开嗓吧！")
        } else if phase == .noon && once("lunch") {
            say("🍚 午饭时间到啦，记得好好吃饭休息～")
        } else if phase == .afternoonTea && once("tea") {
            say("🍰 下午茶时间！充好电，再来一曲～")
        } else if (1080..<1125).contains(m) && once("dinner") {
            say("🍜 晚饭时间到啦，辛苦啦，去吃点好吃的吧～")
        } else if cal.component(.weekday,from:date) == 6 && (1050..<1140).contains(m) && once("friday") {
            celebrate()
            say("周五啦！下班快乐 🎉")
        } else if phase == .night && once("night") {
            say("🌙 给你留盏小灯，早点休息呀～")
        } else if phase == .weekend && once("weekend") {
            say(cal.component(.weekday,from:date) == 7 ? "周六慢半拍，今天准许赖床～":"周日休止符，和我一起发会儿呆吧～")
        }
    }
    private func paste(_ now:Double) {
        let board = NSPasteboard.general
        guard change != board.changeCount else { return }
        change = board.changeCount
        guard !app.dndHidden, !app.paused, now-lastPaste >= 4, let types = board.types else { return }
        if types.contains(.png) || types.contains(.tiff) {
            for pet in visible {
                pet.wake()
                pet.flash = app.time
                pet.express(.surprised,1.6)
            }
            say("✌",seconds:1.6)
        } else if types.contains(.string) {
            for pet in visible { pet.lean = app.time }
            say("记下来啦 ✍️")
        } else { return }
        lastPaste = now
    }
    private func power() {
        guard let battery = internalBattery() else { plugged = nil; tired = false; return }
        if battery.ac && plugged == false { app.cheer = app.time; say("满血复活 ⚡") }
        if battery.low && !tired { say("🪫 电量不多啦，记得充电～") }
        plugged = battery.ac
        tired = battery.low
    }
    func refreshAccessory(_ date:Date = Date()) {
        birthdayId = birthdayRole(on:date)
        accessory = resolveAccessory(app.settings.accessoryMode,on:date)
    }
    func tick(_ now:Double, hasBadge:Bool) {
        // Deadlines include sleep. ActiveClock and animation intervals use uptime.
        let date = Date()
        let wallNow = date.timeIntervalSinceReferenceDate
        let hidden = app.dndHidden
        if now >= nextPaste { nextPaste = now+0.6; paste(now) }
        if now >= nextPower { nextPower = now+10; power() }
        if now >= nextClock {
            nextClock = now+1
            night = isLateNight(date)
            refreshAccessory(date)
            if !app.settings.sedentaryEnabled { active = ActiveClock() }
            else {
                let events:[CGEventType] = [.keyDown,.mouseMoved,.leftMouseDown,.rightMouseDown,.scrollWheel,.leftMouseDragged]
                let idle = events.map {
                    CGEventSource.secondsSinceLastEventType(.combinedSessionState,eventType:$0)
                }.min() ?? 0
                if active.advance(dt:now-lastClock,idle:idle) {
                    app.reminders.add("坐了一小时啦，起来走走、喝杯水吧 💧",minutes:0,wallNow:wallNow)
                }
            }
            lastClock = now
            if !hidden && !app.paused && !app.living.busy && alert == nil && now >= until { daily(date) }
        }
        guard !hidden else { bubble.hide(); return }
        if now >= alertEnd { alert = nil; alertEnd = .infinity }
        if alert == nil, let first = app.reminders.items.first, first.dueWallTime <= wallNow,
           let item = app.reminders.takeDue(wallNow:wallNow,hidden:hidden) {
            app.living.cancel()
            alertEnd = .infinity
            alert = "⏰ "+item.text+"    ×"
            app.synth.play(7)
        }
        if let title = alert ?? (now < until ? message:nil) {
            if alert == nil { bubble.dismiss = nil }
            else if bubble.dismiss == nil { bubble.dismiss = { [weak self] in self?.alert = nil } }
            let anchor = visible.first { $0 === speaker }
            let middle = app.pets[app.settings.ensembleCount/2]
            bubble.show(title,rest:true,above:alert == nil ? (anchor ?? middle) : middle,offset:hasBadge ? 38:0)
        } else { bubble.hide() }
    }
}

struct Stroll {
    let start:CGFloat, origin:CGFloat, distance:CGFloat
    var duration:CGFloat { 1.6+(abs(distance)-140)/120 }
}

@MainActor extension PetCanvas {
    func express(_ mood:Emote,_ seconds:CGFloat) {
        expression = mood
        expressionEnd = app.time+seconds
    }
    func headPat() {
        app.living.cancel()
        app.progress { $0.patsTotal += 1 }
        wake()
        pat = app.time
        pats.removeAll { app.time-$0 > 8 }
        pats.append(app.time)
        if pats.count >= 5 { express(.shy,2.6); pats.removeAll() }
    }
    func cancelWalk(commit:Bool = true) {
        nextWalk = app.time + CGFloat.random(in:55...95)
        guard stroll != nil else { return }
        // Committing the point can synchronously re-enter layout().
        stroll = nil
        let current = panel.frame.insetBy(dx:padding,dy:padding)
        let area = app.area(CGPoint(x:current.midX,y:current.midY))
        let x = clamp(current.midX,area.minX+current.width/2,area.maxX-current.width/2)
        let rect = current.offsetBy(dx:x-current.midX,dy:0)
        panel.place(rect,padding:padding)
        useAlt = app.alternate(self,at:rect)
        needsDisplay = true
        if commit && app.settings.ensembleCount == 1 && !CommandLine.arguments.contains("--test") {
            let p = CGPoint(x:rect.midX,y:rect.midY)
            if app.settings.point != p { app.settings.point = p }
        }
    }
    func updateCompanion(_ now:Double, allowWalk:Bool) {
        let t = app.time
        if lifting && !pouted && t-pressed > 4 {
            pouted = true
            express(.pout,2.6)
            app.companion.say("快放我下来！")
        }
        if !lifting { pouted = false }
        let rect = panel.frame.insetBy(dx:padding,dy:padding)
        let p = NSEvent.mouseLocation
        let head = interactionRect
        let dx = p.x-head.midX, dy = p.y-(head.maxY-head.height*0.28)
        let radius = hypot(dx,dy)
        let over = !app.pass && radius < app.settings.side*0.26
        if !app.pass && !app.paused && !lifting && down == nil && app.relay == nil {
            if over && !overHead && !sleeping && !app.living.busy { headPat() }
            if !app.forceSleep && radius < app.settings.side*0.85 && radius > 8 && t >= dizzyEnd {
                if circles.sample(angle:atan2(dy,dx),now:now) {
                    wake()
                    dizzyEnd = t+2.2
                    app.companion.say("呜哇…转晕啦 💫",seconds:2.2)
                }
                if abs(p.x-pointerX) > 9 && pointerX.isFinite && !app.living.busy { shake = t }
            } else { circles = Circles() }
        }
        pointerX = app.pass ? .infinity : p.x
        overHead = over
        guard allowWalk && mode == .taskbar && !sleeping && !lifting && !hover &&
              down == nil && !over && t >= dizzyEnd else {
            if stroll != nil || nextWalk <= t { cancelWalk() }
            return
        }
        if stroll == nil && t >= nextWalk && t-lastInteract > 8 {
            let area = app.area(CGPoint(x:rect.midX,y:rect.midY))
            let left = rect.minX-area.minX, right = area.maxX-rect.maxX
            guard left >= 0 && right >= 0 else { cancelWalk(); return }
            guard max(left,right) >= 140 else { cancelWalk(); return }
            let forward = left < 140 || (right >= 140 && Bool.random())
            let length = CGFloat.random(in:140...min(260,forward ? right:left))
            stroll = Stroll(start:t,origin:rect.midX,distance:forward ? length : -length)
        }
        guard let walk = stroll else { return }
        let age = t-walk.start
        let progress = unit((age-0.82)/walk.duration)
        let x = walk.origin + walk.distance*(0.5-0.5*cos(CGFloat.pi*progress))
        panel.place(rect.offsetBy(dx:x-rect.midX,dy:0),padding:padding)
        if age >= walk.duration+1.64 {
            stroll = nil
            app.drop(self,CGPoint(x:x,y:rect.midY),.taskbar)
        }
    }
}
