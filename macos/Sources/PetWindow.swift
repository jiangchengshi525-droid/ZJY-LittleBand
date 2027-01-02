import AppKit

class PetWindow:NSPanel {
    init(petFrame:NSRect = .zero) {
        super.init(contentRect:petFrame,styleMask:[.borderless,.nonactivatingPanel],backing:.buffered,defer:false)
        isOpaque = false; backgroundColor = .clear; hasShadow = false
        level = .statusBar; collectionBehavior = [.canJoinAllSpaces,.fullScreenAuxiliary]
        hidesOnDeactivate = false; isReleasedWhenClosed = false
    }
    func place(_ rect:CGRect, padding:CGFloat) {
        let target = rect.insetBy(dx:-padding,dy:-padding)
        if frame != target { setFrame(target,display:false) }
    }
    override func constrainFrameRect(_ frameRect:NSRect,to screen:NSScreen?) -> NSRect { frameRect }
}
final class SnapPreviewWindow:PetWindow {
    func show(_ landing:Landing,_ id:Int,_ alt:Bool,_ companion:Companion) {
        if landing.mode == .free { orderOut(nil); return }
        ignoresMouseEvents = true
        let view = contentView as? PreviewCanvas ?? PreviewCanvas(frame:.zero)
        if contentView !== view { contentView = view }
        view.weather = companion.app.living.weather
        view.phase = companion.app.living.phase
        view.accessory = companion.accessory
        view.birthdayId = companion.birthdayId
        view.form = companion.app.settings.memberForm[id]
        view.useAlt = alt; view.mode = landing.mode; view.id = id
        place(landing.rect,padding:50); orderFrontRegardless(); view.needsDisplay = true
    }
}
class Canvas:NSView {
    override var isFlipped:Bool { true }
    var weather = WeatherMode.off, phase = DailyRoutinePhase.none
    var birthdayId = -1
    var accessory = AccessoryMode.none, mood = Emote.none
    var form:RoleForm?
    var useAlt = false
    var id = 0, mode = DockMode.free
    func drawRole(_ g:CGContext,_ r:CGRect,_ elapsed:CGFloat = 10,_ angle:CGFloat = 0,_ blink:CGFloat = 0,_ direction:CGFloat = 1,_ kick:CGFloat = 0) {
        if mode == .free || mode == .taskbar {
            g.renderRoleFrame(id,sit:mode == .taskbar,rect:r,elapsed:elapsed,angle:angle,blink:blink,direction:direction,useAlt:useAlt,legSwing:kick,accessory:accessory,birthdayId:birthdayId,mood:mood,weather:weather,phase:phase,form:form)
        } else {
            g.layer {
                g.turn(0.22*angle,r.midX,r.midY)
                g.sprite(mode.rawValue.lowercased()+String(id),r)
            }
        }
    }
    func label(_ text:String,_ x:CGFloat,_ y:CGFloat,_ size:CGFloat = 14,_ bubble:Bool = true,_ tint:String? = nil) {
        let a = NSAttributedString(string:text,attributes:[.font:NSFont.boldSystemFont(ofSize:size),
            .foregroundColor:ink(tint ?? (bubble ? "#7644BF":colors[id]))])
        let sz = a.size(); let r = CGRect(origin:CGPoint(x:x-sz.width/2,y:y),size:sz)
        if bubble {
            ink("#FFFDFC").setFill()
            NSBezierPath(roundedRect:r.insetBy(dx:-9,dy:-5),xRadius:12,yRadius:12).fill()
        }
        a.draw(in:r)
    }
}
final class PreviewCanvas:Canvas {
    override func draw(_ dirtyRect:NSRect) {
        let g = NSGraphicsContext.current!.cgContext, r = bounds.insetBy(dx:50,dy:50)
        g.clear(bounds)
        g.layer { g.setAlpha(0.5); drawRole(g,r) }
        let violet = ink("#9955ED").cgColor
        g.setShadow(offset:.zero,blur:8,color:violet); g.setStrokeColor(violet); g.setLineWidth(3)
        if mode == .taskbar || mode == .peekTop {
            let y = r.minY+(mode == .taskbar ? r.height*845/1280:0)
            g.move(to:CGPoint(x:r.minX,y:y)); g.addLine(to:CGPoint(x:r.maxX,y:y))
        } else {
            let x = mode == .peekLeft ? r.minX:r.maxX
            g.move(to:CGPoint(x:x,y:r.minY)); g.addLine(to:CGPoint(x:x,y:r.maxY))
        }
        g.strokePath(); label(mode.label,r.midX,mode == .peekTop ? r.maxY+8:20)
    }
}
final class PetCanvas:Canvas {
    unowned let app:AppController
    let panel = PetWindow()
    var fiveAt:CGFloat = -10
    var padding:CGFloat = 60, beat:CGFloat = -10, pat:CGFloat = -10, eat:CGFloat = -10, lastInteract:CGFloat = 0
    var expression = Emote.none
    var expressionEnd:CGFloat = -10, flash:CGFloat = -10, lean:CGFloat = -10, confetti:CGFloat = -10
    var snack = "", fed:CGFloat = -10, dizzyEnd:CGFloat = -10, shake:CGFloat = -10
    var pats = [CGFloat](), circles = Circles(), pointerX = CGFloat.infinity
    var pouted = false, overHead = false
    var nextWalk = CGFloat.random(in:55...95), stroll:Stroll?
    var seatIndex = 0
    var interactionRect:CGRect {
        var rect = panel.frame.insetBy(dx:padding,dy:padding)
        if stroll != nil {
            rect.origin.y = rect.maxY-rect.height*845/1280
            rect.size.height = app.settings.side*1.22
        }
        return rect
    }
    private var kickStart:CGFloat = -10, habitStart:CGFloat = -10
    private var nextKick = CGFloat.random(in:14...26), nextHabit = CGFloat.random(in:18...34)
    var idle:Bool {
        !sleeping && !lifting && !hover && down == nil && app.relay == nil &&
        app.time-max(beat,pat,eat,app.cheer) > 1.8
    }
    func updateIdle() {
        let t = app.time
        guard idle else {
            kickStart = -10
            habitStart = -10
            if nextKick <= t { nextKick = t + CGFloat.random(in:14...26) }
            if nextHabit <= t { nextHabit = t + CGFloat.random(in:18...34) }
            return
        }
        if mode == .taskbar && t >= nextKick {
            kickStart = t
            nextKick = t + CGFloat.random(in:14...26)
        }
        if t >= nextHabit {
            habitStart = t
            nextHabit = t + CGFloat.random(in:18...34)
        }
    }

    private struct Pose {
        var tilt:CGFloat = 0, dip:CGFloat = 0, lids:CGFloat = 0, kick:CGFloat = 0
        var stretch:CGFloat = 1, strum:CGFloat?
    }
    private func idlePose(_ r:CGRect) -> Pose {
        var pose = Pose()
        guard idle else { return pose }
        let t = app.time, age = t-lastInteract
        let u = unit((t-kickStart)/2.6)
        pose.kick = sin(u * CGFloat.pi)*sin(u * CGFloat.pi * 5)
        let social = t-app.interactionStart
        if app.settings.ensembleCount > 1 && social < 2.4 {
            if let left = app.pairSeat {
                if seatIndex == left || seatIndex == left+1 {
                    let lean = sin(CGFloat.pi*unit(social/2))
                    let sign:CGFloat = seatIndex == left ? 1 : -1
                    pose.tilt = sign*7*lean
                    if lean > 0.01 {
                        label(sign > 0 ? "♥":"✦",r.midX+sign*r.width*0.31,r.minY-22*lean,22*lean,false)
                    }
                    return pose
                }
            } else {
                let wave = sin(CGFloat.pi*unit((social-CGFloat(seatIndex)*0.21)/0.8))
                pose.tilt = 6*wave
                pose.dip = 9*wave
                return pose
            }
        }
        if age >= 240 {
            let phase = (age-240).truncatingRemainder(dividingBy:10)
            let heavy = smooth(phase/6)*(1-smooth((phase-7)/0.32))
            let jerk = smooth((phase-7)/0.32)*(1-smooth((phase-7.32)/0.65))
            pose.lids = heavy
            pose.tilt = 8.5*heavy-2*jerk
            pose.dip = 7*heavy-3*jerk
            return pose
        }
        let h = t-habitStart
        guard h < 2 else { return pose }
        let ease = sin(h * CGFloat.pi / 2)
        switch id {
        case 0:
            pose.tilt = 3*sin(h * CGFloat.pi)*ease
            if h < 1.4 { pose.strum = h*0.6 }
        case 1:
            let nod = sin(CGFloat.pi*unit(h/0.58)) + sin(CGFloat.pi*unit((h-0.69)/0.58))
            pose.tilt = 4*nod
            pose.dip = 6*nod
        case 2:
            pose.stretch += 0.038*ease
        default:
            pose.tilt = (id == 4 ? -6:6)*ease
            pose.lids = max(0,1-min(abs(h-0.76),abs(h-1.08))/0.13)
        }
        return pose
    }
    var notes = [(start:CGFloat,color:String)]()
    private var secondNote = Array(repeating:false,count:6)
    func spawnNote(_ time:CGFloat) {
        notes.append((time,noteColor(id,second:secondNote[id])))
        secondNote[id].toggle()
    }
    var down:CGPoint?, pressed:CGFloat = 0, lifting = false, hover = false
    var angle:CGFloat = 0, velocity:CGFloat = 0, lastX:CGFloat = 0, direction:CGFloat = 1
    var failed = false, rejected = false
    var sleeping:Bool {
        !lifting && !hover && app.relay == nil &&
            (app.forceSleep || ((mode == .taskbar || mode == .free) &&
                app.time - lastInteract >= (app.companion.night ? 150:300)))
    }
    func wake() { cancelWalk(commit:true); lastInteract = app.time; app.forceSleep = false; needsDisplay = true }
    init(_ controller:AppController) {
        app = controller
        super.init(frame:.zero)
        panel.contentView = self
        registerForDraggedTypes([.fileURL])
    }
    required init?(coder:NSCoder) { fatalError() }
    override func acceptsFirstMouse(for event:NSEvent?) -> Bool { true }
    override func mouseDown(with event:NSEvent) {
        if app.living.consume(self) { return }
        app.living.cancel()
        wake()
        if app.relay != nil { return }
        if event.clickCount == 2 { app.next(); return }
        down = NSEvent.mouseLocation; pressed = app.time; lastX = down!.x
    }
    override func mouseDragged(with event:NSEvent) { updateDrag(0) }
    func updateDrag(_ dt:CGFloat) {
        guard let start = down else { return }
        let p = NSEvent.mouseLocation
        guard lifting || app.time-pressed >= 0.22 || hypot(p.x-start.x,p.y-start.y)>5 else { return }
        lifting = true; pat = -10; wake()
        let s = app.settings.side
        let lw = s * 707 / 1254 * 1024 / 495
        let lh = lw * 1.25
        velocity += (p.x-lastX)*1.6-(65*angle+8*velocity)*dt
        angle = min(28,max(-28,angle+velocity*dt)); lastX = p.x
        padding = max(s, lh * 0.5)
        panel.place(CGRect(x:p.x-lw/2,y:p.y-0.87*lh,width:lw,height:lh),padding:padding)
        let landing = predictSnap(p,app.area(p),s)
        app.preview.show(landing,id,app.alternate(self,at:landing.rect),app.companion)
    }
    override func mouseUp(with event:NSEvent) {
        guard down != nil else { return }
        down = nil
        if lifting {
            lifting = false; angle = 0; velocity = 0; pat = -10
            app.preview.orderOut(nil)
            let p = NSEvent.mouseLocation
            let landing = predictSnap(p,app.area(p),app.settings.side)
            app.drop(self,p,landing.mode)
        } else { headPat(); app.synth.play(id,form:app.settings.memberForm[id]) }
    }
    override func rightMouseDown(with event:NSEvent) {
        guard down == nil, !lifting else { return }
        app.living.cancel(); cancelWalk(commit:true)
        app.showMenu(from:self, at:convert(event.locationInWindow, from:nil))
    }
    override func scrollWheel(with event:NSEvent) {
        if event.scrollingDeltaY != 0 { app.resize(event.scrollingDeltaY > 0 ? 5 : -5) }
    }
    override func draggingEntered(_ sender:NSDraggingInfo) -> NSDragOperation {
        guard !app.paused, app.relay == nil else { return [] }
        app.living.cancel()
        wake(); hover = true; needsDisplay = true
        return sender.draggingSourceOperationMask.contains(.move) ? .move:.generic
    }
    override func draggingExited(_ sender:NSDraggingInfo?) { hover = false; needsDisplay = true }
    override func performDragOperation(_ sender:NSDraggingInfo) -> Bool {
        hover = false
        defer { needsDisplay = true }
        guard !app.paused, app.relay == nil else { return false }
        wake()
        let items = sender.draggingPasteboard.pasteboardItems ?? []
        let urls = items.compactMap { $0.string(forType:.fileURL).flatMap { URL(string:$0) } }
        guard urls.count == items.count, canTrashBatch(urls) else {
            eat = app.time; failed = true; rejected = true
            return false
        }
        eat = app.time; failed = false; rejected = false
        do {
            for url in urls { try FileManager.default.trashItem(at:url,resultingItemURL:nil) }
            app.progress { $0.trashTotal += 1 }
            app.synth.playEat(); return true
        } catch { failed = true; rejected = false; return false }
    }
    override func draw(_ dirtyRect:NSRect) {
        let g = NSGraphicsContext.current!.cgContext
        g.clear(bounds)
        let r = bounds.insetBy(dx:padding,dy:padding), t = app.time
        weather = app.living.weather
        phase = app.living.phase
        birthdayId = app.companion.birthdayId
        accessory = app.companion.accessory
        mood = t < expressionEnd ? expression : .none
        if lifting {
            g.turn(angle,r.midX,r.minY+r.height*0.13)
            g.sprite("lift\(id)",r)
            if pouted {
                g.translateBy(x:r.minX,y:r.minY)
                g.scaleBy(x:r.width/1024,y:r.height/1280)
                g.translateBy(x:32,y:-5)
                g.expressionArt(id,.pout,sit:true,alt:false)
            }
            return
        }
        if let walk = stroll {
            g.drawStroll(id,walk,t,rect:r,side:app.settings.side)
            return
        }
        if let relay = app.relay {
            let age = t-relay.start, area = app.area(CGPoint(x:panel.frame.midX,y:panel.frame.midY))
            let right = (area.maxX-panel.frame.midX)/app.settings.side
            let left = (panel.frame.midX-area.minX)/app.settings.side
            let push = min(1.15,max(0,1.65-left))*smooth(age/0.8)*(1-smooth((age-3.9)/0.95))
            let pull = min(0.87,max(0,1.5-right))*smooth((age-2.6)/0.8)*(1-smooth((age-3.95)/0.9))
            g.renderRelayFrame(id,relay.target,age,CGRect(x:r.midX-app.settings.side/2,
                y:r.minY+(mode == .taskbar ? r.height*845/1280:r.height)-app.settings.side,
                width:app.settings.side,height:app.settings.side),pan:push-pull); return
        }
        let e = t-eat, happy = t-pat, age = t-beat
        let top = mode == .peekTop ? r.maxY+8:r.minY-24
        if sleeping && (mode == .taskbar || mode == .free) {
            mood = .none
            let slow = sin(t*1.25 + CGFloat(id)*0.9)
            let pivot = mode == .taskbar ? r.minY+r.height*845/1280:r.midY
            g.layer {
                g.turn((mode == .free ? 4.0 : 1.8) + 1.4*sin(t*0.85 + CGFloat(id)), r.midX, pivot)
                g.translateBy(x:0,y:pivot); g.scaleBy(x:1-0.01*slow,y:1+0.014*slow); g.translateBy(x:0,y:-pivot)
                if mode == .taskbar {
                    let effective = effectiveAccessory(for:id,resolved:accessory,birthdayRole:birthdayId)
                    g.drawSleep(id,r,effective,weather:weather,phase:phase)
                }
                else { drawRole(g, r, 10, 0, 1.0, 1) }
            }
            for k in 0..<3 {
                let p = (t*0.42 + CGFloat(k)/3.0 + CGFloat(id)*0.17).truncatingRemainder(dividingBy:1.0)
                let alpha = sin(p * CGFloat.pi)
                let zx = r.midX + r.width*0.18 + sin(p*5 + CGFloat(k))*8 + p*18
                let zy = r.minY + r.height*0.08 - p*44
                let sz:CGFloat = [13, 17, 21][k] * (0.85 + 0.25*p)
                let attrs:[NSAttributedString.Key:Any] = [
                    .font: NSFont.boldSystemFont(ofSize:sz),
                    .foregroundColor: ink("#8B69C8").withAlphaComponent(alpha * 0.85)
                ]
                NSAttributedString(string: k == 1 ? "Z" : "z", attributes:attrs).draw(at:CGPoint(x:zx,y:zy))
            }
            return
        }
        var pose = idlePose(r)
        app.living.pose(self,rotation:&pose.tilt,lift:&pose.dip)
        if t-fiveAt < 0.8 {
            let u = (t-fiveAt)/0.8
            for i in 0..<7 {
                let a = CGFloat(i)*2*CGFloat.pi/7
                let radius = r.width*(0.28+0.4*u)
                label("✨",r.midX+cos(a)*radius,r.midY+sin(a)*radius-30,22*(1-u)+4,false)
            }
        }
        if app.companion.tired { pose.lids = max(0.64,pose.lids); pose.dip += 6 }
        pose.tilt += 7*sin(CGFloat.pi*unit((t-lean)/1.4))
        if t < dizzyEnd { pose.tilt += 12*sin(t*11) }
        if t-shake < 0.85 { pose.tilt += 9*sin(t*18)*(1-(t-shake)/0.85) }
        let stretch = sin(CGFloat.pi*unit((t-app.companion.stretch)/2))
        let snackAge = t-fed
        let blink = max(1-smooth((happy-0.48)/0.2),1-abs((t+CGFloat(id)).truncatingRemainder(dividingBy:4)-0.13)/0.13)
        let eating = e < 1.25 && e > 0.35 ? abs(sin((e-0.35)*CGFloat.pi/0.3)):0
        let chew = snackAge > 0.55 && snackAge < 1.8 ? abs(sin((snackAge-0.55)*10)):eating
        let cheerAge = app.celebrationAge ?? (t-app.cheer)
        let jump:CGFloat = cheerAge < 0.6 ? 22*abs(sin(cheerAge*CGFloat.pi/0.3)):0
        g.layer {
            let tilt = (NSEvent.mouseLocation.x-panel.frame.midX)/240
            let pivot = mode == .taskbar ? r.minY+r.height*845/1280:r.midY
            g.translateBy(x:0,y:pose.dip+chew*5-jump-(hover ? 6*abs(sin(t*9)):0))
            g.turn(max(-3,min(3,tilt))+pose.tilt,r.midX,pivot)
            g.translateBy(x:r.midX,y:0)
            g.scaleBy(x:pose.stretch,y:1)
            g.translateBy(x:-r.midX,y:0)
            g.translateBy(x:0,y:pivot); g.scaleBy(x:1,y:1+0.09*stretch+0.009*sin(t*3)-0.05*chew); g.translateBy(x:0,y:-pivot)
            let swing = direction*(-13.5+28*smooth(age/0.105))*(1-smooth((age-0.42)/0.4))
            let elapsed = pose.strum ?? (hover ? 0.15:age)
            let strum = pose.strum == nil ? swing : 8*sin(elapsed*9)*(1-smooth((elapsed-0.45)/0.38))
            drawRole(g,r,elapsed,strum,max(blink,pose.lids),direction,pose.kick)
        }
        if t < dizzyEnd {
            label("💫",r.midX+cos(t*7)*r.width*0.32,r.minY+sin(t*7)*14,27,false)
        }
        if t-flash < 0.28 {
            g.setFillColor(NSColor.white.withAlphaComponent(0.8*(1-(t-flash)/0.28)).cgColor)
            g.fillEllipse(in:r)
        }
        if snackAge < 0.55 {
            let u = unit(snackAge/0.55)
            let y = r.minY+r.height*(0.48-0.16*u)-sin(u*CGFloat.pi)*r.width*0.47
            label(snack,r.midX+r.width*0.68*(1-u),y,34-20*u,false)
        }
        if t-confetti < 1.8 {
            let u = (t-confetti)/1.8
            for i in 0..<24 {
                let x = r.midX+sin(CGFloat(i)*2.4)*r.width*0.66*u
                let y = r.minY+r.height*(0.25+u*u)-sin(u*CGFloat.pi)*CGFloat(45+i%6*12)
                g.paint(colors[i%6])
                g.fill(CGRect(x:x,y:y,width:5,height:8))
            }
        }
        if hover { label("张嘴接住～ 松手进废纸篓",r.midX,top) }
        if happy < 0.75 { label("♥",r.midX,top-32*happy,24,false) }
        if let celebration = app.celebrationAge {
            for i in 0..<3 {
                let u = celebration-CGFloat(i)*0.12
                guard u >= 0 && u < 1 else { continue }
                let tint = ink(noteColor(id,second:i%2 == 1)).withAlphaComponent(1-u*u)
                let note = NSAttributedString(string:i == 1 ? "♫":"♪",attributes:[
                    .foregroundColor:tint,.font:NSFont.boldSystemFont(ofSize:22)])
                let x = r.midX-8 + CGFloat(i-1)*(18+42*u)
                note.draw(at:CGPoint(x:x,y:r.minY+26-100*u))
            }
        }
        for (n,color) in notes where n <= t {
            let u = t-n
            label(Int(n*10)%2 == 0 ? "♪":"♫",r.midX+sin(n*13)*40,r.midY-100*u,24,false,color)
        }
        if e < 1.75 {
            label(rejected ? "这个吃不动呀…" : (failed ? "部分项目未能移入，请检查废纸篓":"咔嚓吃掉啦～已放进废纸篓"),r.midX,top)
            if failed { return }
            let u = smooth(e/0.4)
            if u < 1 { label("📄",r.midX+65*(1-u),r.minY+r.height*0.36*u,30-22*u,false) }
            else {
                for i in 0..<9 {
                    let a = CGFloat(i)*0.7
                    label(i%3 == 0 ? "♥":"▪",r.midX+cos(a)*60*e,r.midY+sin(a)*55*e,15,false)
                }
            }
        }
    }
}

@MainActor func drawPomoBadge(_ text:String, rest:Bool, gold:Bool = false, in rect:CGRect) {
    let font = NSFont.monospacedDigitSystemFont(ofSize:13,weight:.semibold)
    let title = NSAttributedString(string:text,attributes:[
        .font:font, .foregroundColor:ink(rest ? "#16584B":"#922F33")])
    let size = title.size()
    let pill = NSBezierPath(roundedRect:rect.insetBy(dx:1,dy:1),xRadius:15,yRadius:15)
    ink(gold ? "#FFF4CE" : rest ? "#CAF5E7":"#FFE0DA").setFill()
    pill.fill()
    pill.lineWidth = gold ? 2:1
    ink(gold ? "#DBA024" : rest ? "#63C8AF":"#FF9181").setStroke()
    pill.stroke()
    title.draw(at:CGPoint(x:rect.midX-size.width/2,y:rect.midY-size.height/2))
}

final class TimerBadge:Canvas {
    private let panel = PetWindow()
    private var text = "", rest = false
    private var desiredWidth:CGFloat = 94
    func hide() { if panel.isVisible { panel.orderOut(nil) } }
    var gold = false
    var dismiss:(()->Void)?
    override func acceptsFirstMouse(for event:NSEvent?) -> Bool { true }
    override func mouseDown(with event:NSEvent) { dismiss?() }
    func show(_ title:String, rest isRest:Bool, above pet:PetCanvas,offset:CGFloat = 0) {
        guard let screen = pet.panel.screen else { hide(); return }
        if panel.contentView !== self {
            panel.contentView = self
            panel.ignoresMouseEvents = true
        }
        panel.ignoresMouseEvents = dismiss == nil
        let area = screen.visibleFrame.insetBy(dx:4,dy:4)
        let anchor = pet.interactionRect
        if title != text || rest != isRest {
            text = title
            rest = isRest
            let font = NSFont.monospacedDigitSystemFont(ofSize:13,weight:.semibold)
            let measured = (title as NSString).size(withAttributes:[.font:font]).width
            desiredWidth = max(94,ceil(measured)+28)
            needsDisplay = true
        }
        let width = min(area.width,desiredWidth)
        let x = min(area.maxX-width,max(area.minX,anchor.midX-width/2))
        let base = min(area.maxY-32,max(area.minY,anchor.maxY+max(3,anchor.height*0.09)))
        let y = base+offset > area.maxY-32 ? max(area.minY,base-offset) : base+offset
        panel.place(CGRect(x:x,y:y,width:width,height:32),padding:0)
        if !panel.isVisible { panel.orderFrontRegardless() }
    }
    override func draw(_ dirtyRect:NSRect) {
        NSGraphicsContext.current?.cgContext.clear(bounds)
        drawPomoBadge(text,rest:rest,gold:gold,in:bounds)
    }
}
