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
    func show(_ landing:Landing,_ id:Int) {
        if landing.mode == .free { orderOut(nil); return }
        ignoresMouseEvents = true
        let view = contentView as? PreviewCanvas ?? PreviewCanvas(frame:.zero)
        if contentView !== view { contentView = view }
        view.mode = landing.mode; view.id = id
        place(landing.rect,padding:50); orderFrontRegardless(); view.needsDisplay = true
    }
}
class Canvas:NSView {
    override var isFlipped:Bool { true }
    var id = 0, mode = DockMode.free
    func drawRole(_ g:CGContext,_ r:CGRect,_ elapsed:CGFloat = 10,_ angle:CGFloat = 0,_ blink:CGFloat = 0,_ direction:CGFloat = 1) {
        if mode == .free || mode == .taskbar {
            g.renderRoleFrame(id,sit:mode == .taskbar,rect:r,elapsed:elapsed,angle:angle,blink:blink,direction:direction)
        } else { g.sprite(mode.rawValue.lowercased()+String(id),r) }
    }
    func label(_ text:String,_ x:CGFloat,_ y:CGFloat,_ size:CGFloat = 14,_ bubble:Bool = true) {
        let a = NSAttributedString(string:text,attributes:[.font:NSFont.boldSystemFont(ofSize:size),
            .foregroundColor:ink(bubble ? "#7644BF":colors[id])])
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
    var padding:CGFloat = 60, beat:CGFloat = -10, pat:CGFloat = -10, eat:CGFloat = -10, lastInteract:CGFloat = 0
    var notes = [CGFloat]()
    var down:CGPoint?, pressed:CGFloat = 0, lifting = false, hover = false
    var angle:CGFloat = 0, velocity:CGFloat = 0, lastX:CGFloat = 0, direction:CGFloat = 1
    var failed = false, rejected = false
    var sleeping:Bool { !lifting && !hover && app.relay == nil && (app.forceSleep || app.time - lastInteract >= 300) }
    func wake() { lastInteract = app.time; app.forceSleep = false }
    init(_ controller:AppController) {
        app = controller
        super.init(frame:.zero)
        panel.contentView = self
        registerForDraggedTypes([.fileURL])
    }
    required init?(coder:NSCoder) { fatalError() }
    override func acceptsFirstMouse(for event:NSEvent?) -> Bool { true }
    override func mouseDown(with event:NSEvent) {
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
        lifting = true; wake()
        let s = app.settings.side
        let lw = s * 707 / 1254 * 1024 / 495
        let lh = lw * 1.25
        velocity += (p.x-lastX)*1.6-(65*angle+8*velocity)*dt
        angle = min(28,max(-28,angle+velocity*dt)); lastX = p.x
        padding = max(s, lh * 0.5)
        panel.place(CGRect(x:p.x-lw/2,y:p.y-0.87*lh,width:lw,height:lh),padding:padding)
        app.preview.show(predictSnap(p,app.area(p),s),id)
    }
    override func mouseUp(with event:NSEvent) {
        guard down != nil else { return }
        down = nil
        if lifting {
            lifting = false; angle = 0; velocity = 0
            app.preview.orderOut(nil)
            let p = NSEvent.mouseLocation
            let landing = predictSnap(p,app.area(p),app.settings.side)
            app.drop(self,p,landing.mode)
        } else { wake(); pat = app.time; app.synth.play(id) }
    }
    override func rightMouseDown(with event:NSEvent) { app.choose() }
    override func scrollWheel(with event:NSEvent) {
        if event.scrollingDeltaY != 0 { app.resize(event.scrollingDeltaY > 0 ? 5 : -5) }
    }
    override func draggingEntered(_ sender:NSDraggingInfo) -> NSDragOperation {
        wake(); hover = true; needsDisplay = true
        return sender.draggingSourceOperationMask.contains(.move) ? .move:.generic
    }
    override func draggingExited(_ sender:NSDraggingInfo?) { hover = false }
    override func performDragOperation(_ sender:NSDraggingInfo) -> Bool {
        hover = false; wake()
        let items = sender.draggingPasteboard.pasteboardItems ?? []
        let urls = items.compactMap { $0.string(forType:.fileURL).flatMap { URL(string:$0) } }
        guard urls.count == items.count, canTrashBatch(urls) else {
            eat = app.time; failed = true; rejected = true; needsDisplay = true
            return false
        }
        eat = app.time; failed = false; rejected = false
        do {
            for url in urls { try FileManager.default.trashItem(at:url,resultingItemURL:nil) }
            app.synth.playEat(); return true
        } catch { failed = true; rejected = false; return false }
    }
    override func draw(_ dirtyRect:NSRect) {
        let g = NSGraphicsContext.current!.cgContext
        g.clear(bounds)
        let r = bounds.insetBy(dx:padding,dy:padding), t = app.time
        if lifting {
            g.turn(angle,r.midX,r.minY+r.height*0.13); g.sprite("lift\(id)",r); return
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
            let slow = sin(t*1.25 + CGFloat(id)*0.9)
            let pivot = mode == .taskbar ? r.minY+r.height*845/1280:r.midY
            g.layer {
                g.turn((mode == .free ? 4.0 : 1.8) + 1.4*sin(t*0.85 + CGFloat(id)), r.midX, pivot)
                g.translateBy(x:0,y:pivot); g.scaleBy(x:1-0.01*slow,y:1+0.014*slow); g.translateBy(x:0,y:-pivot)
                if mode == .taskbar { g.sprite("sleep\(id)", r) }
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
        let blink = max(1-smooth((happy-0.48)/0.2),1-abs((t+CGFloat(id)).truncatingRemainder(dividingBy:4)-0.13)/0.13)
        let chew = e < 1.25 && e > 0.35 ? abs(sin((e-0.35)*CGFloat.pi/0.3)):0
        let jump = t-app.cheer < 0.6 ? 22*abs(sin((t-app.cheer)*CGFloat.pi/0.3)):0
        g.layer {
            let tilt = (NSEvent.mouseLocation.x-panel.frame.midX)/240
            let pivot = mode == .taskbar ? r.minY+r.height*845/1280:r.midY
            g.translateBy(x:0,y:chew*5-jump-(hover ? 6*abs(sin(t*9)):0))
            g.turn(max(-3,min(3,tilt)),r.midX,pivot)
            g.translateBy(x:0,y:pivot); g.scaleBy(x:1,y:1+0.009*sin(t*3)-0.05*chew); g.translateBy(x:0,y:-pivot)
            let swing = direction*(-13.5+28*smooth(age/0.105))*(1-smooth((age-0.42)/0.4))
            drawRole(g,r,hover ? 0.15:age,swing,blink,direction)
        }
        if hover { label("张嘴接住～ 松手进废纸篓",r.midX,top) }
        if happy < 0.75 { label("♥",r.midX,top-32*happy,24,false) }
        for n in notes {
            let u = t-n
            label(Int(n*10)%2 == 0 ? "♪":"♫",r.midX+sin(n*13)*40,r.midY-100*u,24,false)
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
