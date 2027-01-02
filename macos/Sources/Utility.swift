
import AppKit
import SwiftUI

func cleanNote(_ text:String) -> String {
    let lines = text.trimmingCharacters(in:.whitespacesAndNewlines)
        .replacingOccurrences(of:"\r\n",with:"\n").replacingOccurrences(of:"\r",with:"\n")
        .components(separatedBy:"\n")
    return String(lines.prefix(3).joined(separator:"\n").prefix(80))
}

extension BandSettings {
    mutating func setNote(_ text:String) {
        stickyText = cleanNote(text)
        stickyFolded = false
    }
    mutating func unlock(on day:String) -> [String] {
        var titles = [String]()
        for badge in AchievementDef.all where unlocked[badge.id] == nil && badge.progress(self) >= badge.goal {
            unlocked[badge.id] = day
            titles.append(badge.title)
        }
        return titles
    }
}

struct Countdown {
    private var deadline:Double
    private var paused:Double?
    let label:String
    init(minutes:Int,label:String,now:Double) {
        deadline = now+Double(minutes)*60
        let trimmed = String(cleanLine(label).prefix(16))
        self.label = trimmed.isEmpty ? "\(minutes)分钟":trimmed
    }
    func remaining(_ now:Double) -> Double { paused ?? max(0,deadline-now) }
    mutating func toggle(_ now:Double) {
        if let seconds = paused { deadline = now+seconds; paused = nil }
        else if now < deadline { paused = deadline-now }
    }
    func finished(_ now:Double) -> Bool { paused == nil && now >= deadline }
    func caption(_ now:Double) -> String {
        let n = Int(ceil(max(0,remaining(now)-1e-6)))
        return (paused == nil ? "⏱ ":"▶ ")+String(format:"%02d:%02d",n/60,n%60)+" "+label
    }
}

enum UtilityPage:String { case timer = "倒计时", note = "便利贴", badges = "成就" }

@MainActor extension AppController {
    func progress(_ update:(inout BandSettings)->Void) {
        var s = settings
        update(&s)
        utility.awards += s.unlock(on:dayKey(Date()))
        settings = s
    }
}

@MainActor final class Utility {
    unowned let app:AppController
    private var editor:NSPanel?
    private var editorHiddenForDND = false
    var editorIsKey:Bool { editor?.isKeyWindow == true }
    private let pill = PetWindow(), paper = PetWindow()
    private let toast = TimerBadge(frame:.zero)
    private var activeToast:String?
    private var toastEnd = 0.0
    private var alerts = [String]()
    var awards = [String]()
    var timer:Countdown?
    init(_ owner:AppController) {
        app = owner
        toast.gold = true
        pill.contentView = FloatingCard(self,note:false)
        paper.contentView = FloatingCard(self,note:true)
    }
    func show(_ page:UtilityPage) {
        app.closeTray()
        editor?.close()
        let panel = NSPanel(contentRect:.zero,styleMask:[.titled,.closable],backing:.buffered,defer:false)
        panel.title = page.rawValue
        panel.isReleasedWhenClosed = false
        panel.level = .popUpMenu
        panel.contentViewController = NSHostingController(rootView:UtilityEditor(app:app,page:page,note:app.settings.stickyText))
        panel.center()
        editor = panel
        editorHiddenForDND = app.dndHidden
        if editorHiddenForDND { return }
        if #available(macOS 14, *) { NSApp.activate() }
        else { NSApp.activate(ignoringOtherApps:true) }
        panel.makeKeyAndOrderFront(nil)
    }
    func close() { editorHiddenForDND = false; editor?.close() }

    func tick(_ now:Double) {
        if let countdown = timer, countdown.finished(now) {
            timer = nil
            alerts.append("🔔 倒计时结束啦："+countdown.label)
            app.progress { $0.countdowns += 1 }
        }
        if app.dndHidden {
            if editor?.isVisible == true {
                editorHiddenForDND = true
                editor?.orderOut(nil)
            }
        } else if editorHiddenForDND {
            editorHiddenForDND = false
            editor?.orderFront(nil)
        }
        if now >= toastEnd && awards.isEmpty { activeToast = nil }
        guard !app.dndHidden, let pet = app.pets.prefix(app.settings.ensembleCount).last,
              let screen = pet.panel.screen else {
            for panel in [pill,paper] where panel.isVisible { panel.orderOut(nil) }
            toast.hide()
            return
        }
        if !alerts.isEmpty && !app.companion.showingAlert {
            app.living.cancel()
            for member in app.pets.prefix(app.settings.ensembleCount) { member.wake() }
            app.celebrateTimer(now:now)
            app.synth.play(8)
            app.companion.showTimedAlert(alerts.removeFirst(),now:now)
        }
        if now >= toastEnd && !awards.isEmpty {
            toastEnd = now+3
            activeToast = "🏅 解锁成就 · "+awards.removeFirst()
        }
        if now < toastEnd, let msg = activeToast {
            toast.show(msg,rest:true,above:pet,offset:80)
        } else { toast.hide() }
        if timer == nil && app.settings.stickyText.isEmpty {
            if pill.isVisible { pill.orderOut(nil) }
            if paper.isVisible { paper.orderOut(nil) }
            return
        }
        let area = screen.visibleFrame.insetBy(dx:5,dy:5)
        let anchor = pet.interactionRect
        let folded = app.settings.stickyFolded
        let note = app.settings.stickyText
        let clock = timer?.caption(now) ?? ""
        let height:CGFloat = folded ? 34:138
        let total = (note.isEmpty ? 0:height)+(clock.isEmpty ? 0:40)
        var y = min(area.maxY-total,max(area.minY,anchor.midY-total/2))
        func place(_ panel:PetWindow,_ title:String,_ width:CGFloat,_ h:CGFloat) {
            guard !title.isEmpty else {
                if panel.isVisible { panel.orderOut(nil) }
                return
            }
            let x = anchor.maxX+4+width <= area.maxX ? anchor.maxX+4 : max(area.minX,anchor.minX-width-4)
            panel.place(CGRect(x:x,y:y,width:width,height:h),padding:0)
            if let card = panel.contentView as? FloatingCard, card.title != title {
                card.title = title; card.needsDisplay = true
            }
            if !panel.isVisible { panel.orderFrontRegardless() }
            y += h+6
        }
        let font = NSFont.monospacedDigitSystemFont(ofSize:13,weight:.semibold)
        let width = (clock as NSString).size(withAttributes:[.font:font]).width
        place(pill,clock,max(128,ceil(width)+28),34)
        place(paper,note.isEmpty ? "" : folded ? "📝":note,folded ? 40:238,height)
    }
}

private final class FloatingCard:NSView {
    unowned let owner:Utility
    let note:Bool
    var title = ""
    init(_ utility:Utility,note:Bool) {
        self.note = note; owner = utility
        super.init(frame:.zero)
        toolTip = note ? "单击折叠或展开 · 右键编辑或清空":"单击暂停或继续 · 右键取消"
    }
    required init?(coder:NSCoder) { fatalError() }
    override func acceptsFirstMouse(for event:NSEvent?) -> Bool { true }
    override func mouseDown(with event:NSEvent) {
        if note { owner.app.settings.stickyFolded.toggle() }
        else { owner.timer?.toggle(ProcessInfo.processInfo.systemUptime) }
    }
    override func rightMouseDown(with event:NSEvent) {
        guard note else { owner.timer = nil; return }
        let menu = NSMenu()
        menu.addItem(withTitle:"编辑",action:#selector(editNote),keyEquivalent:"").target = self
        menu.addItem(withTitle:"清空",action:#selector(clearNote),keyEquivalent:"").target = self
        NSMenu.popUpContextMenu(menu,with:event,for:self)
    }
    @objc private func editNote() { owner.show(.note) }
    @objc private func clearNote() { owner.app.settings.setNote("") }
    override func draw(_ dirtyRect:NSRect) {
        NSGraphicsContext.current?.cgContext.clear(bounds)
        if !note { drawPomoBadge(title,rest:false,in:bounds); return }
        ink("#FFF0AC").setFill()
        NSBezierPath(roundedRect:bounds,xRadius:7,yRadius:7).fill()
        ink("#E6BF60").setFill()
        NSBezierPath(rect:CGRect(x:0,y:bounds.maxY-6,width:bounds.width,height:4)).fill()
        (title as NSString).draw(in:bounds.insetBy(dx:10,dy:8),
            withAttributes:[.font:NSFont.systemFont(ofSize:13),.foregroundColor:ink("#614621")])
    }
}

@MainActor struct UtilityEditor:View {
    @ObservedObject var app:AppController
    let page:UtilityPage
    @State var note:String
    @State private var minutes = "5"
    @State private var label = ""

    init(app:AppController,page:UtilityPage,note:String) {
        self.app = app
        self.page = page
        _note = State(initialValue:note)
    }

    private var schedule:Binding<Date> {
        Binding(get:{
            localCalendar.date(bySettingHour:app.settings.offWorkHour,minute:app.settings.offWorkMinute,
                               second:0,of:Date()) ?? Date()
        },set:{ date in
            var s = app.settings
            s.setOffWorkTime(date)
            app.settings = s
        })
    }
    private var duration:Int? {
        guard minutes.count <= 9, let value = Int(minutes), value > 0 else { return nil }
        return value
    }
    private func start(_ value:Int) {
        app.utility.timer = Countdown(minutes:value,label:label,now:ProcessInfo.processInfo.systemUptime)
        app.utility.close()
    }
    var body:some View {
        VStack(alignment:.leading,spacing:12) {
            switch page {
            case .timer:
                TextField("标签（可选，最多 16 字）",text:$label)
                HStack {
                    ForEach([3,5,10,15],id:\.self) { n in Button("\(n) 分钟") { start(n) } }
                }
                HStack {
                    TextField("分钟",text:$minutes)
                    Button("开始倒计时") { if let n = duration { start(n) } }
                        .disabled(duration == nil)
                }
            case .note:
                Text("最多 80 字 · 3 行").font(.caption)
                TextEditor(text:$note).frame(height:88)
                    .onChange(of:note) { value in
                        note = String(value.split(omittingEmptySubsequences:false,whereSeparator:{ $0.isNewline })
                            .prefix(3).joined(separator:"\n").prefix(80))
                    }
                Button("保存") { app.settings.setNote(note); app.utility.close() }
            case .badges:
                LazyVGrid(columns:[GridItem(.flexible()),GridItem(.flexible())],spacing:8) {
                    ForEach(AchievementDef.all) { badge in
                        let date = app.settings.unlocked[badge.id]
                        let n = min(badge.goal,badge.progress(app.settings))
                        VStack(alignment:.leading,spacing:4) {
                            Text((date == nil ? "🔒 ":"🏅 ")+badge.title).bold()
                            Text(badge.hint).font(.caption)
                            ProgressView(value:Double(n),total:Double(badge.goal)).tint(.orange)
                            Text(date ?? "\(n) / \(badge.goal)").font(.caption.monospacedDigit())
                        }.padding(8).background(Color.orange.opacity(date == nil ? 0.04:0.15)).cornerRadius(8)
                    }
                }
                HStack {
                    Toggle("工作日自动谢幕",isOn:$app.settings.offWorkAutoEnabled)
                    DatePicker("时间",selection:schedule,displayedComponents:.hourAndMinute)
                }
            }
        }.padding(16).frame(width:page == .badges ? 462:340)
    }
}

final class CurtainView:NSView {
    override var isFlipped:Bool { true }
    var age:CGFloat = 0
    private let velvet = NSGradient(colors:[ink("#420619"),ink("#B31C33"),ink("#D73440"),ink("#590517")])!
    private let beam = NSGradient(colors:[NSColor.clear,ink("#FFE08B").withAlphaComponent(0.42),.clear])!
    private let confetti = (0..<145).map { _ in
        (CGFloat.random(in:0...1),CGFloat.random(in:0...1),CGFloat.random(in:0.12...0.28))
    }
    override func draw(_ dirtyRect:NSRect) {
        guard let g = NSGraphicsContext.current?.cgContext else { return }
        g.clear(bounds)
        let w = bounds.width, h = bounds.height
        let edge = w*(0.44-0.33*smooth(min(age,5.2-age)/1.25))
        for mirrored in [false,true] {
            g.layer {
                if mirrored { g.translateBy(x:w,y:0); g.scaleBy(x:-1,y:1) }
                let cone = NSBezierPath()
                cone.move(to:CGPoint(x:w*0.25,y:0))
                cone.line(to:CGPoint(x:w*0.82,y:h))
                cone.line(to:CGPoint(x:w*0.26,y:h))
                cone.close()
                beam.draw(in:cone,angle:-16)
                for j in 0..<9 {
                    let x = edge*CGFloat(j)/9, end = x+edge/9
                    let fold = NSBezierPath()
                    fold.move(to:CGPoint(x:x*1.6,y:0))
                    fold.line(to:CGPoint(x:end*1.6,y:0))
                    fold.curve(to:CGPoint(x:end*1.1,y:h),controlPoint1:CGPoint(x:end*0.67,y:h*0.48),
                               controlPoint2:CGPoint(x:end*0.45,y:h*0.81))
                    fold.line(to:CGPoint(x:x*1.1,y:h))
                    fold.curve(to:CGPoint(x:x*1.6,y:0),controlPoint1:CGPoint(x:x*0.45,y:h*0.81),
                               controlPoint2:CGPoint(x:x*0.67,y:h*0.48))
                    fold.close()
                    velvet.draw(in:fold,angle:0)
                }
                let gold = ink("#E5B358").cgColor
                g.setStrokeColor(gold); g.setFillColor(gold); g.setLineWidth(4)
                g.move(to:CGPoint(x:0,y:h*0.59))
                g.addLine(to:CGPoint(x:edge*0.78,y:h*0.62))
                g.addLine(to:CGPoint(x:edge*0.94,y:h*0.71))
                g.strokePath()
                g.fillEllipse(in:CGRect(x:edge*0.78-8,y:h*0.62-11,width:16,height:22))
                g.fillEllipse(in:CGRect(x:edge*0.94-5,y:h*0.71-12,width:10,height:24))
            }
        }
        for (i,p) in confetti.enumerated() {
            g.layer {
                let x = p.0*w+25*sin(age*2+CGFloat(i))
                let y = (p.1+age*p.2).truncatingRemainder(dividingBy:1)*h
                g.turn(CGFloat(i)*27+age*124,x,y)
                g.paint(["#FFD547","#FF8055","#48D1CC","#FF69B4","#FFA500","#DDA0DD"][i%6])
                g.fill(CGRect(x:x,y:y,width:3+4*abs(cos(CGFloat(i)+age*4)),height:12))
            }
        }
        let title = NSAttributedString(string:"🎪 今日演出圆满落幕 · 辛苦啦！",
            attributes:[.font:NSFont.boldSystemFont(ofSize:min(38,w/29)),.foregroundColor:ink("#FFE4A0")])
        let rect = CGRect(x:(w-title.size().width)/2,y:h*0.16,width:title.size().width,height:title.size().height)
        let banner = NSBezierPath(roundedRect:rect.insetBy(dx:-36,dy:-18),xRadius:32,yRadius:32)
        ink("#84152D").setFill(); banner.fill()
        ink("#E6AF53").setStroke(); banner.lineWidth = 3; banner.stroke()
        title.draw(at:rect.origin)
    }
}
