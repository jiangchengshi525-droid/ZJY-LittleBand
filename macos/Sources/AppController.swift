import AppKit
import SwiftUI
import CoreGraphics
import ServiceManagement

@MainActor final class AppController:NSObject, NSApplicationDelegate, ObservableObject {
    @Published var settings = BandSettings.load() {
        didSet { settings.save(); synth.enabled = settings.sound; layout() }
    }
    @Published var paused = false
    @Published var pass = false
    @Published var permission = false
    @Published var autostart = (SMAppService.mainApp.status == .enabled)
    @Published var forceSleep = false
    let synth = SoundSynth(), preview = SnapPreviewWindow()
    var pets = [PetCanvas]()
    var relay:(target:Int,start:CGFloat)?
    var time:CGFloat = 0, cheer:CGFloat = -10
    private var last = ProcessInfo.processInfo.systemUptime
    private var turn = 0
    private var timer:Timer?, monitors = [Any]()
    private var status:NSStatusItem!
    private let pop = NSPopover()
    private var chooser:NSPanel?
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
        if let m = NSEvent.addGlobalMonitorForEvents(matching:.keyDown,handler:{ [weak self] _ in
            DispatchQueue.main.async { self?.pulse() }
        }) { monitors.append(m) }
        if let m = NSEvent.addLocalMonitorForEvents(matching:.keyDown,handler:{ [weak self] event in
            DispatchQueue.main.async { self?.pulse() }; return event
        }) { monitors.append(m) }
        let clock = Timer(timeInterval:1.0/60,target:self,selector:#selector(tick(_:)),userInfo:nil,repeats:true)
        timer = clock; RunLoop.main.add(clock,forMode:.common)
        permission = CGPreflightListenEventAccess()
        if !permission && !UserDefaults.standard.bool(forKey:"hint") {
            UserDefaults.standard.set(true,forKey:"hint"); toggle()
        }
    }
    func applicationDidChangeScreenParameters(_ notification:Notification) { layout() }
    func applicationWillTerminate(_ notification:Notification) {
        timer?.invalidate()
        for monitor in monitors { NSEvent.removeMonitor(monitor) }
        synth.enabled = false
        for pet in pets { pet.panel.close() }
        preview.close(); chooser?.close()
        NSStatusBar.system.removeStatusItem(status)
    }
    @objc private func toggle() {
        permission = CGPreflightListenEventAccess()
        autostart = (SMAppService.mainApp.status == .enabled)
        if pop.isShown { pop.performClose(nil) }
        else if let button = status.button { pop.show(relativeTo:button.bounds,of:button,preferredEdge:.minY) }
    }
    func toggleAutostart(_ on:Bool) {
        do {
            if on { try SMAppService.mainApp.register() }
            else { try SMAppService.mainApp.unregister() }
        } catch { }
        autostart = (SMAppService.mainApp.status == .enabled)
    }
    func toggleSleep() {
        forceSleep.toggle()
        if !forceSleep { for pet in pets { pet.lastInteract = time } }
    }
    func choose() {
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
        (NSScreen.screens.first { $0.frame.contains(p) } ?? NSScreen.main ?? NSScreen.screens[0]).visibleFrame
    }
    func resize(_ delta:CGFloat) { settings.side = min(360,max(100,settings.side+delta)) }
    func align(_ mode:DockMode = .taskbar,_ count:Int? = nil) {
        overrides.removeAll(); relay = nil
        var s = settings
        s.dockMode = mode; s.point = nil
        if let count = count { s.ensembleCount = count }
        settings = s
    }
    func drop(_ pet:PetCanvas,_ point:CGPoint,_ mode:DockMode) {
        if settings.ensembleCount == 1 {
            var s = settings; s.point = point; s.dockMode = mode; settings = s
        } else { overrides[pet.id] = (point,mode); layout() }
    }
    func layout() {
        let s = settings, count = s.ensembleCount
        let start = s.order.firstIndex(of:s.current)!
        let screen = area(s.point ?? NSEvent.mouseLocation)
        let gap = min(s.side,screen.width/CGFloat(count))
        for (i,pet) in pets.enumerated() {
            guard i < count else { pet.panel.orderOut(nil); continue }
            pet.id = s.order[(start+i)%6]
            var p = CGPoint(x:screen.midX+gap*(CGFloat(i)-CGFloat(count-1)/2),y:screen.midY)
            if count == 1, let saved = s.point, NSScreen.screens.contains(where:{ $0.frame.contains(saved) }) { p = saved }
            var mode = s.dockMode
            if mode == .peekLeft || mode == .peekRight {
                if count > 1 { p.y += min(s.side,screen.height/CGFloat(count))*(CGFloat(i)-CGFloat(count-1)/2) }
            }
            if let custom = overrides[pet.id] { (p,mode) = custom }
            let landing = predictSnap(p,area(p),s.side,force:mode)
            pet.mode = mode
            pet.padding = relay == nil ? 88:s.side*2.1
            pet.panel.place(landing.rect,padding:pet.padding)
            pet.panel.ignoresMouseEvents = pass
            pet.panel.orderFrontRegardless(); pet.needsDisplay = true
        }
    }
    func pick(_ id:Int) { relay = nil; settings.current = id }
    func next(_ random:Bool = false) {
        guard relay == nil else { return }
        let s = settings
        let nextID = random ? s.order.filter { $0 != s.current }.randomElement()! :
            s.order[(s.order.firstIndex(of:s.current)!+1)%6]
        if s.ensembleCount == 6 { cheer = time }
        else if s.ensembleCount > 1 { pick(nextID) }
        else { relay = (nextID,time); layout() }
    }
    private func pulse() {
        guard !paused, relay == nil else { return }
        let count = settings.ensembleCount
        let solo = pets[turn % count]
        guard time - solo.beat > 0.045 else { return }
        forceSleep = false
        for pet in pets.prefix(count) {
            if time - pet.beat > 0.045 {
                pet.beat = time
                pet.direction *= -1
                pet.lastInteract = time
            }
        }
        turn += 1
        solo.notes.append(time)
        synth.play(solo.id)
    }
    @objc private func tick(_ timer:Timer) {
        let now = ProcessInfo.processInfo.systemUptime
        let dt = CGFloat(min(0.05,now-last)); last = now
        if !paused { time += dt }
        if let r = relay, time-r.start >= 5 { pick(r.target) }
        for pet in pets.prefix(settings.ensembleCount) {
            pet.updateDrag(dt)
            let hit = pet.panel.frame.insetBy(dx:pet.padding,dy:pet.padding).contains(NSEvent.mouseLocation)
            pet.panel.ignoresMouseEvents = pass || (pet.down == nil && !hit)
            pet.notes.removeAll { time-$0 > 1 }
            if !paused || pet.lifting || pet.hover { pet.needsDisplay = true }
        }
    }
}
