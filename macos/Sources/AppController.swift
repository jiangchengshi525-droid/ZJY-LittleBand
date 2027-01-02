import AppKit
import SwiftUI
import CoreGraphics
import ServiceManagement

enum PomoState: Equatable { case off, focus, rest }

func isFullscreenWindowRect(_ winRect:CGRect, screenFrame:CGRect, visibleFrame:CGRect) -> Bool {
    guard !screenFrame.isEmpty, !winRect.isEmpty else { return false }
    // AppKit coordinates. A maximized window stops below the menu bar.
    if visibleFrame.maxY < screenFrame.maxY && winRect.maxY <= visibleFrame.maxY { return false }
    return winRect.insetBy(dx:-0.5,dy:-0.5).contains(screenFrame)
}

@MainActor final class AppController:NSObject, NSApplicationDelegate, ObservableObject {
    @Published var settings = BandSettings.load() {
        didSet {
            if !CommandLine.arguments.contains("--test") { settings.save() }
            if settings.sound != oldValue.sound { synth.enabled = settings.sound }
            let s = settings
            if s.accessoryMode != oldValue.accessoryMode {
                companion.refreshAccessory()
                for pet in pets.prefix(s.ensembleCount) { pet.needsDisplay = true }
            }
            if s.current != oldValue.current || s.order != oldValue.order ||
                s.ensembleCount != oldValue.ensembleCount || s.side != oldValue.side ||
                s.dockMode != oldValue.dockMode || s.point != oldValue.point ||
                s.memberForm != oldValue.memberForm || s.memberFacing != oldValue.memberFacing || s.facingMode != oldValue.facingMode ||
                s.nowPlayingEnabled != oldValue.nowPlayingEnabled || s.walkEnabled != oldValue.walkEnabled {
                layout()
            }
        }
    }
    lazy var living = Living(self)
    lazy var utility = Utility(self)
    func closeTray() { pop.performClose(nil) }
    lazy var companion = Companion(self)
    @Published var track = ""
    @Published var reminders = ReminderQueue()
    private var reminderPanel:NSPanel?
    func showReminders() {
        reminderHiddenForDND = false
        pop.performClose(nil)
        if reminderPanel == nil {
            let panel = NSPanel(contentRect:.zero,styleMask:[.titled,.closable],backing:.buffered,defer:false)
            panel.title = "⏰ 提醒我"
            panel.isReleasedWhenClosed = false
            panel.level = .popUpMenu
            panel.contentViewController = NSHostingController(rootView:ReminderView(app:self))
            panel.center()
            reminderPanel = panel
        }
        if #available(macOS 14, *) { NSApp.activate() }
        else { NSApp.activate(ignoringOtherApps:true) }
        reminderPanel?.makeKeyAndOrderFront(nil)
    }
    @Published var paused = false
    @Published var pass = false {
        didSet {
            if pass {
                for pet in pets {
                    pet.circles = Circles()
                    pet.pointerX = .infinity
                    pet.overHead = false
                    pet.shake = -10
                }
            }
        }
    }
    @Published var permission = false
    @Published var autostart = (SMAppService.mainApp.status == .enabled)
    @Published var forceSleep = false
    let synth = SoundSynth()
    private lazy var badge = TimerBadge(frame:.zero)
    lazy var preview = SnapPreviewWindow()
    @Published private(set) var pomoState = PomoState.off
    private(set) var pomoEndUptime:TimeInterval = 0
    private(set) var pomoBanner:String?
    private(set) var pomoBannerUntil:TimeInterval = 0
    private var celebrationStart:TimeInterval?
    private var celebrationCheer:CGFloat?
    private(set) var celebrationAge:CGFloat?
    private(set) var dndHidden = false
    private var nextDND = 0.0, nextAudio = 0.0, nextPulse = 0.0, nextNote = 0.0
    private var audioActive = false, musicTurn = 0
    private var nextInteraction = CGFloat.random(in:32...50)
    private var waveNext = false
    private(set) var pairSeat:Int?
    private(set) var interactionStart:CGFloat = -10
    var pets = [PetCanvas]()
    @Published var relay:(target:Int,start:CGFloat)? = nil
    var time:CGFloat = 0, cheer:CGFloat = -10
    private var last = ProcessInfo.processInfo.systemUptime
    private var turn = 0
    private var lastKeyPulse: CGFloat = -10
    private var timer:Timer?, monitors = [Any]()
    private var listening = false
    func requestKeyboardAccess() {
        _ = CGRequestListenEventAccess()
        refreshKeyboardAccess()
        if !permission {
            NSWorkspace.shared.open(URL(string:"x-apple.systempreferences:com.apple.preference.security?Privacy_ListenEvent")!)
        }
    }
    private func refreshKeyboardAccess() {
        permission = CGPreflightListenEventAccess()
        guard permission && !listening else { return }
        if let monitor = NSEvent.addGlobalMonitorForEvents(matching:.keyDown,handler:{ [weak self] _ in
            DispatchQueue.main.async { self?.pulse() }
        }) {
            listening = true
            monitors.append(monitor)
        }
    }
    private var status:NSStatusItem!
    private let pop = NSPopover()
    private weak var menuPet:PetCanvas?
    private var chooser:NSPanel?
    private var chooserHiddenForDND = false, reminderHiddenForDND = false
    private var overrides = [Int:(CGPoint,DockMode)]()

    func applicationDidFinishLaunching(_ notification:Notification) {
        _ = AssetLibrary.shared
        synth.enabled = settings.sound
        status = NSStatusBar.system.statusItem(withLength:NSStatusItem.variableLength)
        status.button?.title = "♫ 乐队"; status.button?.target = self
        status.button?.action = #selector(toggle)
        pop.behavior = .transient
        pop.contentViewController = NSHostingController(rootView:TrayMenuView(app:self))
        pets = (0..<6).map { _ in PetCanvas(self) }
        layout()
        if let m = NSEvent.addLocalMonitorForEvents(matching:.keyDown,handler:{ [weak self] event in
            DispatchQueue.main.async { self?.pulse() }; return event
        }) { monitors.append(m) }
        companion.start()
        let clock = Timer(timeInterval:1.0/60,target:self,selector:#selector(tick(_:)),userInfo:nil,repeats:true)
        timer = clock; RunLoop.main.add(clock,forMode:.common)
        refreshKeyboardAccess()
        if !permission && !UserDefaults.standard.bool(forKey:"hint") {
            UserDefaults.standard.set(true,forKey:"hint"); toggle()
        }
    }
    func applicationDidChangeScreenParameters(_ notification:Notification) { layout() }
    func applicationWillTerminate(_ notification:Notification) {
        companion.stop()
        reminderPanel?.close()
        timer?.invalidate()
        for monitor in monitors { NSEvent.removeMonitor(monitor) }
        synth.enabled = false
        for pet in pets { pet.panel.close() }
        badge.hide(); preview.close(); chooser?.close()
        NSStatusBar.system.removeStatusItem(status)
    }
    static func menuAnchor(mode:DockMode, bounds:CGRect, padding:CGFloat) -> (CGRect, NSRectEdge) {
        let inset = bounds.insetBy(dx:padding, dy:padding)
        let rect = (inset.width > 1 && inset.height > 1) ? inset : bounds
        let edge:NSRectEdge
        switch mode {
        case .peekTop: edge = .maxY
        case .peekLeft: edge = .maxX
        case .peekRight: edge = .minX
        case .taskbar, .free: edge = .minY
        }
        return (rect, edge)
    }
    func showMenu(from pet:PetCanvas, at point:CGPoint) {
        refreshKeyboardAccess()
        autostart = (SMAppService.mainApp.status == .enabled)
        chooser?.orderOut(nil)
        pop.close()
        menuPet = pet
        let (rect, edge) = AppController.menuAnchor(mode:pet.mode, bounds:pet.bounds, padding:pet.padding)
        if #available(macOS 14, *) { NSApp.activate() }
        else { NSApp.activate(ignoringOtherApps:true) }
        pop.show(relativeTo:rect, of:pet, preferredEdge:edge)
    }
    @objc private func toggle() {
        refreshKeyboardAccess()
        autostart = (SMAppService.mainApp.status == .enabled)
        if pop.isShown { pop.close(); menuPet = nil }
        else if let button = status.button {
            if #available(macOS 14, *) { NSApp.activate() }
            else { NSApp.activate(ignoringOtherApps:true) }
            menuPet = nil
            pop.show(relativeTo:button.bounds,of:button,preferredEdge:.minY)
        }
    }
    func toggleAutostart(_ on:Bool) {
        do {
            if on { try SMAppService.mainApp.register() }
            else { try SMAppService.mainApp.unregister() }
        } catch {
            companion.say(on ? "开启登录启动失败，请检查登录项设置" : "关闭登录启动失败，请检查登录项设置")
        }
        let status = SMAppService.mainApp.status
        autostart = status == .enabled
        if status == .requiresApproval { companion.say("请在系统设置的「登录项」中允许启动") }
    }
    func toggleSleep() {
        forceSleep.toggle()
        for pet in pets.prefix(settings.ensembleCount) { pet.needsDisplay = true }
        if !forceSleep { for pet in pets { pet.lastInteract = time } }
    }
    func choose() {
        chooserHiddenForDND = false
        if chooser == nil {
            let panel = NSPanel(contentRect:.zero,styleMask:[.titled,.closable],backing:.buffered,defer:false)
            panel.title = "小小乐队"; panel.isReleasedWhenClosed = false; panel.level = .popUpMenu
            panel.contentViewController = NSHostingController(rootView:ChooserView(app:self))
            panel.center(); chooser = panel
        }
        if #available(macOS 14, *) { NSApp.activate() }
        else { NSApp.activate(ignoringOtherApps:true) }
        chooser?.makeKeyAndOrderFront(nil)
    }
    func area(_ p:CGPoint) -> CGRect {
        (NSScreen.screens.first { $0.frame.contains(p) } ?? NSScreen.main ?? NSScreen.screens.first)?.visibleFrame
            ?? CGRect(x:0,y:0,width:1280,height:800)
    }
    func resize(_ delta:CGFloat) { settings.side = min(360,max(100,settings.side+delta)) }
    func align(_ mode:DockMode = .taskbar,_ count:Int? = nil) {
        overrides.removeAll(); relay = nil
        var s = settings
        s.dockMode = mode; s.point = nil
        if let count = count { s.ensembleCount = count }
        let needsLayout = s.dockMode == settings.dockMode && s.point == settings.point &&
            s.ensembleCount == settings.ensembleCount
        settings = s
        if needsLayout { layout() }
        if s.ensembleCount == 6 && !s.ensemble6Seen { progress { $0.ensemble6Seen = true } }
    }
    func drop(_ pet:PetCanvas,_ point:CGPoint,_ mode:DockMode) {
        if settings.ensembleCount == 1 {
            if settings.point == point && settings.dockMode == mode { layout(); return }
            var s = settings; s.point = point; s.dockMode = mode; settings = s
        } else { overrides[pet.id] = (point,mode); layout() }
    }
    func layout() {
        living.cancel()
        if !settings.nowPlayingEnabled { companion.resetNowPlaying() }
        let s = settings, count = s.ensembleCount
        let screens = NSScreen.screens
        guard !screens.isEmpty else {
            pop.close()
            menuPet = nil
            preview.orderOut(nil)
            return
        }
        if pop.isShown, let anchor = menuPet,
           !anchor.panel.isVisible || !pets.prefix(count).contains(where:{ $0 === anchor }) {
            pop.close()
            menuPet = nil
        }
        let start = s.order.firstIndex(of:s.current)!
        let screen = area(s.point ?? NSEvent.mouseLocation)
        let sample = predictSnap(CGPoint(x:screen.midX,y:screen.midY),screen,s.side,force:s.dockMode).rect
        let xOffsets = ensembleOffsets(count:count, step:s.side, availableSpan:screen.width, spriteSize:sample.width)
        let yOffsets = ensembleOffsets(count:count, step:s.side, availableSpan:screen.height, spriteSize:sample.height)
        for (i,pet) in pets.enumerated() {
            pet.cancelWalk(commit:false)
            guard i < count else { pet.panel.orderOut(nil); continue }
            let role = s.order[(start+i)%6]
            if pet.id != role {
                pet.pats.removeAll()
                pet.expressionEnd = -10
                pet.fiveAt = -10
                pet.fed = -10
                pet.dizzyEnd = -10
                pet.notes.removeAll()
                pet.eat = -10
                pet.confetti = -10
                pet.flash = -10
                pet.lean = -10
                pet.shake = -10
                pet.pouted = false
                pet.lastInteract = time
                pet.circles = Circles()
            }
            pet.id = role
            pet.form = settings.memberForm[role]
            var p = CGPoint(x:screen.midX+xOffsets[i], y:screen.midY)
            if count == 1, let saved = s.point, NSScreen.screens.contains(where:{ $0.frame.contains(saved) }) { p = saved }
            var mode = s.dockMode
            if mode == .peekLeft || mode == .peekRight {
                if count > 1 { p.y += yOffsets[i] }
            }
            if let custom = overrides[pet.id] {
                if screens.contains(where:{ $0.frame.contains(custom.0) }) { (p,mode) = custom }
                else { overrides[pet.id] = nil }
            }
            if pop.isShown, menuPet === pet, pet.mode != mode {
                pop.close()
                menuPet = nil
            }
            let frame = area(p)
            let landing = predictSnap(p,frame,s.side,force:mode)
            var landingRect = landing.rect
            if relay != nil && mode == .peekTop {
                landingRect.origin.y = max(frame.minY,min(landingRect.origin.y,frame.maxY-1.65*s.side))
            }
            pet.seatIndex = i
            pet.mode = mode
            pet.useAlt = alternate(pet, at:landingRect)
            pet.padding = relay == nil ? max(88,s.side*0.48):s.side*2.1
            pet.panel.place(landingRect,padding:pet.padding)
            pet.panel.alphaValue = dndHidden ? 0:1
            pet.panel.ignoresMouseEvents = dndHidden || pass
            pet.panel.orderFrontRegardless(); pet.needsDisplay = !dndHidden
        }
    }
    func setGlobalFacing(_ mode:FacingMode) {
        settings.setGlobalFacing(mode)
    }
    func toggleMemberFacing(_ id:Int) {
        let right = effectiveFacingRight(for:id)
        settings.memberFacing[id] = right ? .left : .right
    }
    func effectiveFacingRight(for id:Int) -> Bool {
        let pet = pets.prefix(settings.ensembleCount).first { $0.id == id }
        let seat = pet?.seatIndex ?? settings.order.firstIndex(of:id) ?? 0
        return facingRight(id,seat:seat,at:pet?.panel.frame ?? pets.first?.panel.frame ?? .zero)
    }
    private func facingRight(_ id:Int,seat:Int,at rect:CGRect) -> Bool {
        let center = CGPoint(x:rect.midX,y:rect.midY)
        let screen = NSScreen.screens.first { $0.frame.contains(center) } ?? NSScreen.main
        return settings.effectiveFacing(for:id).facesRight(seat:seat,count:settings.ensembleCount,
            midX:rect.midX,screenMidX:screen?.frame.midX ?? rect.midX)
    }
    func alternate(_ pet:PetCanvas, at rect:CGRect) -> Bool {
        useAltSit(pet.id,wantRight:facingRight(pet.id,seat:pet.seatIndex,at:rect))
    }

    func pick(_ id:Int) {
        let same = id == settings.current
        relay = nil; settings.current = id
        if same { layout() }
    }
    func next(_ random:Bool = false) {
        living.cancel()
        guard relay == nil else { return }
        let s = settings
        let nextID = random ? s.order.filter { $0 != s.current }.randomElement()! :
            s.order[(s.order.firstIndex(of:s.current)!+1)%6]
        if s.ensembleCount == 6 { cheer = time }
        else if s.ensembleCount > 1 { pick(nextID) }
        else { paused = false; relay = (nextID,time); layout() }
    }
    private func pulse() {
        living.cancel()
        guard !paused, !dndHidden, relay == nil else { return }
        guard time - lastKeyPulse > 0.045 else { return }
        pets.first?.cancelWalk(commit:true)
        lastKeyPulse = time
        let count = settings.ensembleCount
        let solo = pets[turn % count]
        forceSleep = false
        for pet in pets.prefix(count) {
            pet.beat = time
            pet.direction *= -1
            pet.lastInteract = time
        }
        turn += 1
        solo.spawnNote(time)
        synth.play(solo.id,form:settings.memberForm[solo.id])
    }
    func startPomoFocus(minutes:Int = 25) {
        startTimer(.focus,minutes,ProcessInfo.processInfo.systemUptime)
    }
    func startPomoBreak(minutes:Int = 5) {
        startTimer(.rest,minutes,ProcessInfo.processInfo.systemUptime)
    }
    private func startTimer(_ state:PomoState,_ minutes:Int,_ now:TimeInterval) {
        pomoBanner = nil
        pomoBannerUntil = 0
        pomoEndUptime = now + Double(minutes)*60
        pomoState = state
    }
    func stopPomo() { startTimer(.off,0,0) }
    func pomoRemainingText(now:TimeInterval) -> String {
        let seconds = Int(ceil(max(0,pomoEndUptime-now-1e-6)))
        return String(format:"%02d:%02d",seconds/60,seconds%60)
    }
    func celebrateTimer(now:TimeInterval) {
        cheer = time
        celebrationStart = now
        celebrationCheer = cheer
    }
    func tickPomodoro(now:TimeInterval) {
        if now >= pomoBannerUntil { pomoBanner = nil }
        guard pomoState != .off, now >= pomoEndUptime else { return }
        if pomoState == .focus {
            progress { $0.focusDone += 1 }
            startTimer(.rest,5,now)
            forceSleep = false
            celebrateTimer(now:now)
            for pet in pets.prefix(settings.ensembleCount) { pet.lastInteract = time }
            if settings.sound && !dndHidden { synth.play(7) }
            pomoBanner = "🍅 专注完成！休息 5 分钟伸个懒腰吧～"
            pomoBannerUntil = now+5
        } else {
            stopPomo()
            pomoBanner = "☕ 休息结束～ 随时开启下一轮专注！"
            pomoBannerUntil = now+4.5
        }
    }

    private func fullscreen() -> Bool {
        guard let front = NSWorkspace.shared.frontmostApplication,
              front.processIdentifier != ProcessInfo.processInfo.processIdentifier,
              !["com.apple.dock","com.apple.finder","com.apple.windowserver"].contains(front.bundleIdentifier?.lowercased() ?? ""),
              let top = NSScreen.screens.first?.frame.maxY,
              let windows = CGWindowListCopyWindowInfo([.optionOnScreenOnly,.excludeDesktopElements],
                  kCGNullWindowID) as? [[String:Any]] else { return false }
        for info in windows {
            guard info[kCGWindowOwnerPID as String] as? pid_t == front.processIdentifier,
                  info[kCGWindowLayer as String] as? Int == 0,
                  !["Dock","Finder","WindowServer"].contains(info[kCGWindowOwnerName as String] as? String ?? ""),
                  let bounds = info[kCGWindowBounds as String] as? NSDictionary,
                  var rect = CGRect(dictionaryRepresentation:bounds as CFDictionary) else { continue }
            rect.origin.y = top-rect.maxY
            if NSScreen.screens.contains(where:{
                isFullscreenWindowRect(rect,screenFrame:$0.frame,visibleFrame:$0.visibleFrame)
            }) { return true }
        }
        return false
    }
    private func checkDND(_ now:TimeInterval) {
        guard now >= nextDND, !pop.isShown, chooser?.isKeyWindow != true,
              reminderPanel?.isKeyWindow != true, !utility.editorIsKey else { return }
        nextDND = now+0.5
        let hidden = settings.dndAuto && fullscreen()
        guard hidden != dndHidden else { return }
        dndHidden = hidden
        if hidden {
            pets.first?.cancelWalk()
            chooserHiddenForDND = chooser?.isVisible == true
            reminderHiddenForDND = reminderPanel?.isVisible == true
            if chooserHiddenForDND { chooser?.orderOut(nil) }
            if reminderHiddenForDND { reminderPanel?.orderOut(nil) }
        } else {
            if chooserHiddenForDND { chooser?.orderFront(nil) }
            if reminderHiddenForDND { reminderPanel?.orderFront(nil) }
            chooserHiddenForDND = false
            reminderHiddenForDND = false
        }
        if hidden && pets.contains(where:{ $0.lifting || $0.down != nil || $0.hover }) {
            preview.orderOut(nil)
            for pet in pets {
                pet.lifting = false
                pet.angle = 0
                pet.velocity = 0
                pet.hover = false
                pet.down = nil
            }
            layout()
        }
        for pet in pets {
            pet.panel.alphaValue = hidden ? 0:1
            pet.panel.ignoresMouseEvents = hidden || pass
            pet.needsDisplay = !hidden
        }
    }

    private func reactToMusic(_ now:TimeInterval) {
        guard settings.musicReact, !paused, !forceSleep, !dndHidden, relay == nil,
              now-synth.lastSelfSound >= 0.45, !synth.playing else {
            audioActive = false
            return
        }
        if now >= nextAudio {
            nextAudio = now+0.25
            audioActive = isSystemAudioPlaying()
        }
        guard audioActive else { return }
        if now >= nextPulse {
            nextPulse = now + Double.random(in:0.24...0.38)
            for pet in pets.prefix(settings.ensembleCount) {
                if pet.stroll != nil { pet.cancelWalk(commit:true) }
                pet.beat = time
                pet.direction *= -1
                pet.lastInteract = time
            }
        }
        if now >= nextNote {
            nextNote = now+0.45
            pets[musicTurn % settings.ensembleCount].spawnNote(time)
            musicTurn += 1
        }
    }

    private func interact() {
        let count = settings.ensembleCount
        guard count > 1, time >= nextInteraction,
              pets.prefix(count).allSatisfy({ $0.idle }) else { return }
        interactionStart = time
        pairSeat = waveNext ? nil : Int.random(in:0..<(count-1))
        waveNext.toggle()
        nextInteraction = time + CGFloat.random(in:32...50)
    }

    @objc private func tick(_ timer:Timer) {
        let now = ProcessInfo.processInfo.systemUptime
        let dt = CGFloat(min(0.05,now-last)); last = now
        checkDND(now)
        tickPomodoro(now:now)
        // Keep the celebration on the timer clock even if ordinary animation is paused.
        let wasCelebrating = celebrationAge != nil
        if let start = celebrationStart {
            celebrationAge = CGFloat(now-start)
            if now-start >= 1.25 {
                celebrationStart = nil
                celebrationAge = nil
                if celebrationCheer == cheer { cheer = -10 }
                celebrationCheer = nil
            }
        }
        if !paused { time += dt }
        reactToMusic(now)
        if !dndHidden && (pomoState != .off || pomoBanner != nil) {
            let icon = pomoState == .focus ? "🍅 " : "☕ "
            let title = pomoBanner ?? (icon+pomoRemainingText(now:now))
            badge.show(title,rest:title.hasPrefix("☕"),above:pets[settings.ensembleCount/2])
        } else { badge.hide() }
        let previousAccessory = companion.accessory
        let previousBirthday = companion.birthdayId
        living.tick(now,dt)
        utility.tick(now)
        companion.tick(now,hasBadge:pomoState != .off || pomoBanner != nil)
        let wardrobeChanged = previousAccessory != companion.accessory || previousBirthday != companion.birthdayId
        guard !dndHidden else { return }
        if !paused && !living.busy { interact() }
        if let r = relay, time-r.start >= 5 { pick(r.target) }
        for pet in pets.prefix(settings.ensembleCount) {
            pet.updateDrag(dt)
            let canWalk = !living.busy && settings.walkEnabled && settings.ensembleCount == 1 && !paused &&
                relay == nil && !pop.isShown && chooser?.isKeyWindow != true && reminderPanel?.isKeyWindow != true &&
                !utility.editorIsKey && companion.accessory != .animal
            pet.updateCompanion(now,allowWalk:canWalk)
            pet.updateIdle()
            let hit = pet.interactionRect.contains(NSEvent.mouseLocation)
            pet.panel.ignoresMouseEvents = pass || (pet.down == nil && !hit)
            pet.notes.removeAll { time-$0.start > 1 }
            if wardrobeChanged || !paused || wasCelebrating || celebrationAge != nil || pet.lifting || pet.hover { pet.needsDisplay = true }
        }
    }
}
