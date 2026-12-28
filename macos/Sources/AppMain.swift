import AppKit
import Foundation

private func stage(_ label:String) {
    fputs("[test] \(label)\n",stderr)
    fflush(stderr)
}
private func expect(_ condition:Bool,_ message:String,line:Int = #line) {
    if !condition {
        fputs("TEST_FAIL line \(line): \(message)\n",stderr)
        fflush(stderr)
        exit(1)
    }
}

@main struct LittleBandAppEntry {
    @MainActor static func main() throws {
        if CommandLine.arguments.contains("--test") {
            try test()
            print("LittleBand tests passed")
            return
        }
        let app = NSApplication.shared
        let controller = AppController()
        app.setActivationPolicy(.accessory)
        app.delegate = controller
        withExtendedLifetime(controller) { app.run() }
    }

    @MainActor static func test() throws {
        _ = NSApplication.shared
        stage("settings")
        let legacy = Data(#"{"current":3,"side":155,"sound":false,"dockMode":"taskbar","ensembleCount":2,"order":[5,4,3,2,1,0],"point":[100,200]}"#.utf8)
        var decoded = try JSONDecoder().decode(BandSettings.self,from:legacy)
        expect(decoded.current == 3 && !decoded.sound && decoded.side == 155,"legacy core fields")
        expect(decoded.order.first == 5 && decoded.point == CGPoint(x:100,y:200),"legacy order/point")
        expect(decoded.facingMode == .smart && decoded.dndAuto && !decoded.musicReact,"legacy v634 defaults")
        expect(decoded.accessoryMode == .auto && decoded.affection == [0,0,0,0,0,0],"legacy v635 accessory/affection")
        expect(decoded.walkEnabled && decoded.sedentaryEnabled && decoded.nowPlayingEnabled,"legacy v635 toggles")
        decoded.accessoryMode = .cny
        decoded.affection[4] = 50
        decoded.walkEnabled = false
        decoded.sedentaryEnabled = false
        decoded.nowPlayingEnabled = false
        decoded.facingMode = .left
        decoded.musicReact = true
        decoded.dndAuto = false
        let saved = try JSONDecoder().decode(BandSettings.self,from:JSONEncoder().encode(decoded))
        expect(saved.accessoryMode == .cny && saved.affection[4] == 50,"saved accessory/affection")
        expect(!saved.walkEnabled && !saved.sedentaryEnabled && !saved.nowPlayingEnabled,"saved v635 toggles")
        stage("companion")
        checkCompanion()
        expect(saved.facingMode == .left && saved.musicReact && !saved.dndAuto,"saved v634 fields")
        expect(FacingMode.allCases.map(\.rawValue) == [0,1,2],"facing rawValues")
        for mode in FacingMode.allCases {
            for x in [CGFloat(99),100,101] {
                let right = mode.facesRight(seat:0,count:1,midX:x,screenMidX:100)
                expect(right == (mode == .right || (mode == .smart && x < 100)),"facing rule \(mode) x=\(x)")
            }
        }
        for i in 0..<6 {
            expect(useAltSit(i,wantRight:true) == (i == 1),"useAltSit right \(i)")
            expect(useAltSit(i,wantRight:false) == (i != 1),"useAltSit left \(i)")
        }
        stage("pomo")
        let app = AppController()
        app.synth.enabled = false
        app.paused = true
        app.forceSleep = true
        app.startPomoFocus()
        let end = app.pomoEndUptime
        expect(app.pomoState == .focus && app.pomoRemainingText(now:end-1499) == "24:59","pomo focus 24:59")
        app.tickPomodoro(now:end-0.1)
        expect(app.pomoRemainingText(now:end-0.1) == "00:01","pomo 00:01")
        app.tickPomodoro(now:end)
        expect(app.pomoState == .rest && app.pomoRemainingText(now:end) == "05:00","pomo rest 05:00")
        expect(!app.forceSleep && app.cheer == app.time && app.pomoBanner != nil,"pomo focus celebrate")
        app.tickPomodoro(now:end+5)
        expect(app.pomoBanner == nil,"pomo focus banner clear")
        app.tickPomodoro(now:end+300)
        expect(app.pomoState == .off && app.pomoBanner != nil,"pomo rest done")
        app.tickPomodoro(now:end+304.5)
        expect(app.pomoBanner == nil,"pomo rest banner clear")
        app.startPomoBreak()
        app.stopPomo()
        expect(app.pomoState == .off && app.pomoEndUptime == 0,"pomo stop")
        let screen = CGRect(x:-1440,y:80,width:1440,height:900)
        let visible = CGRect(x:-1440,y:130,width:1440,height:826)
        expect(isFullscreenWindowRect(screen,screenFrame:screen,visibleFrame:visible),"fs true")
        expect(isFullscreenWindowRect(screen,screenFrame:screen,visibleFrame:screen),"fs equal true")
        expect(!isFullscreenWindowRect(visible,screenFrame:screen,visibleFrame:visible),"fs visible false")
        expect(!isFullscreenWindowRect(screen.offsetBy(dx:0,dy:-24),screenFrame:screen,visibleFrame:visible),"fs offset false")
        expect(!isFullscreenWindowRect(screen.insetBy(dx:30,dy:0),screenFrame:screen,visibleFrame:visible),"fs inset false")

        stage("assets")
        expect(AssetLibrary.shared.verifyAllLoaded(),"verifyAllLoaded 297")
        let suite = "LittleBand.test."+UUID().uuidString
        let db = UserDefaults(suiteName:suite)!
        defer { db.removePersistentDomain(forName:suite) }
        var s = BandSettings.load(db)
        expect(s.order == [0,1,3,5,2,4],"default order")
        s.order = [4,2,5,3,1,0]; s.save(db)
        expect(BandSettings.load(db).order == s.order,"save order")
        s.order = [1,1,2,3,4,5]; s.save(db)
        expect(BandSettings.load(db).order == defaultOrder,"invalid order fallback")
        let fm = FileManager.default
        let temp = fm.temporaryDirectory.appendingPathComponent(UUID().uuidString)
        try Data([1]).write(to:temp)
        defer { try? fm.removeItem(at:temp) }
        expect(canTrashPath(temp),"canTrashPath temp")
        let roots = ["/","/System","/Applications","/Library","/Users"].map { URL(fileURLWithPath:$0) }
        for url in roots+[fm.homeDirectoryForCurrentUser,Bundle.main.bundleURL] {
            expect(!canTrashPath(url) && !canTrashBatch([temp,url]),"reject root \(url.path)")
        }
        let area = CGRect(x:-1300,y:70,width:1200,height:800)
        for mode in DockMode.allCases where mode != .free {
            var p = CGPoint(x:area.midX,y:area.midY)
            switch mode {
            case .taskbar: p.y = area.minY
            case .peekTop: p.y = area.maxY
            case .peekLeft: p.x = area.minX
            default: p.x = area.maxX
            }
            let landing = predictSnap(p,area,180), r = landing.rect
            expect(landing.mode == mode,"snap mode \(mode)")
            var actual = CGPoint(x:r.midX,y:r.midY)
            switch mode {
            case .taskbar: actual.y = r.maxY-r.height*845/1280
            case .peekTop: actual.y = r.maxY
            case .peekLeft: actual.x = r.minX
            default: actual.x = r.maxX
            }
            expect(hypot(actual.x-p.x,actual.y-p.y)<0.01,"snap drift \(mode)")
        }
        stage("stroll_relay")
        let stageCtx = CGContext(data:nil,width:440,height:194,bitsPerComponent:8,bytesPerRow:1760,
                                 space:CGColorSpaceCreateDeviceRGB(),bitmapInfo:CGImageAlphaInfo.premultipliedLast.rawValue)!
        stageCtx.translateBy(x:0,y:194); stageCtx.scaleBy(x:1,y:-1)
        let seat = CGRect(x:170,y:90,width:100,height:100)
        for i in 0..<6 {
            for direction in [CGFloat(-1),1] {
                let walk = Stroll(start:0,origin:0,distance:direction*200)
                for frame in 0...125 {
                    stageCtx.drawStroll(i,walk,CGFloat(frame)/30,rect:seat,side:100)
                }
                stageCtx.renderRoleFrame(i,sit:true,rect:seat,elapsed:0.15,angle:14.5,blink:1,
                                         direction:direction,useAlt:true,legSwing:direction)
            }
            stageCtx.renderRoleFrame(i,sit:false,rect:seat,elapsed:0.15,angle:14.5,blink:1)
            for frame in 0...150 {
                stageCtx.clear(CGRect(x:0,y:0,width:440,height:194))
                stageCtx.renderRelayFrame(i,(i+1)%6,CGFloat(frame)/30,seat)
            }
        }
        stage("facingCheck")
        try facingCheck()
        stage("companionCheck")
        try companionCheck()
        stage("sheets")
        for mode in ["sitbar","ensemble","sleep"] {
            let width = 1920, height = mode == "sitbar" ? 800 : 420
            let g = CGContext(data:nil,width:width,height:height,bitsPerComponent:8,bytesPerRow:width*4,
                              space:CGColorSpaceCreateDeviceRGB(),bitmapInfo:CGImageAlphaInfo.premultipliedLast.rawValue)!
            g.translateBy(x:0,y:CGFloat(height)); g.scaleBy(x:1,y:-1)
            for i in 0..<6 {
                let id = mode == "sitbar" ? i : defaultOrder[i]
                let r = CGRect(x:i*320,y:0,width:320,height:400)
                if mode == "sleep" {
                    g.drawSleep(id,r,[AccessoryMode.xmas,.cny,.party][i%3])
                } else {
                    g.renderRoleFrame(id,sit:true,rect:r,elapsed:0.14,angle:14.5,blink:mode == "sitbar" ? 1:0,direction:1)
                    if mode == "sitbar" {
                        g.renderRoleFrame(id,sit:true,rect:r.offsetBy(dx:0,dy:400),elapsed:0.2,angle:-13.5,blink:0,direction:-1)
                    }
                }
                let bytes = g.data!.assumingMemoryBound(to:UInt8.self)
                var opaque = 0
                for y in 0..<height {
                    for x in (i*320)..<(i*320+320) where bytes[(y*width+x)*4+3] > 0 { opaque += 1 }
                }
                expect(opaque > 500,"sheet \(mode) role \(i) opaque=\(opaque)")
            }
            let image = NSBitmapImageRep(cgImage:g.makeImage()!)
            let name = "macos_\(mode)_check.png"
            try image.representation(using:.png,properties:[:])!.write(to:URL(fileURLWithPath:name))
        }
        stage("done")
    }

    private static func checkCompanion() {
        func date(_ md:Int,_ hour:Int = 12) -> Date {
            localCalendar.date(from:DateComponents(year:2026,month:md/100,day:md%100,hour:hour))!
        }
        expect(names == ["生","醒","亮","糊","虎","远"],"names table")
        for (role,md) in [725,305,1130,919,424,602].enumerated() {
            expect(birthdayRole(on:date(md)) == role,"birthdayRole \(md) -> \(role)")
            expect(resolveAccessory(.auto,on:date(md)) == .party,"birthday party hat \(md)")
            expect(resolveAccessory(.xmas,on:date(md)) == .xmas,"override xmas \(md)")
            expect(resolveAccessory(.none,on:date(md)) == .none,"override none \(md)")
        }
        for md in [1220,1225,1228] { expect(resolveAccessory(.auto,on:date(md)) == .xmas,"xmas \(md)") }
        for md in [101,120,131,201,220] { expect(resolveAccessory(.auto,on:date(md)) == .cny,"cny \(md)") }
        for md in [102,119,221,815,1219,1229] {
            expect(birthdayRole(on:date(md)) == -1 && resolveAccessory(.auto,on:date(md)) == .none,"regular \(md)")
        }
        expect(isLateNight(date(101,4)) && !isLateNight(date(101,5)),"isLateNight boundary")
        expect([0,49,50,119,120,219,220,359,360].map(affectionLevel) == [1,1,2,2,3,3,4,4,5],"affectionLevel")
        for sign in [CGFloat(1),-1] {
            var fast = Circles(), slow = Circles()
            for i in 0...80 {
                let a = sign*CGFloat(i)*CGFloat.pi/20
                let angle = atan2(sin(a),cos(a))
                let gotFast = fast.sample(angle:angle,now:Double(i)*0.02)
                expect(gotFast == (i == 80),"circles fast sign=\(sign) i=\(i) got=\(gotFast)")
                expect(!slow.sample(angle:angle,now:Double(i)*0.04),"circles slow sign=\(sign) i=\(i)")
            }
        }
        var active = ActiveClock()
        expect(!active.advance(dt:15,idle:0),"active dt=15")
        expect(!active.advance(dt:3600,idle:0) && active.seconds == 15,"active skip suspend dt=3600")
        expect(!active.advance(dt:1,idle:300) && active.seconds == 0,"active idle reset")
        for i in 1...3600 { expect(active.advance(dt:1,idle:0) == (i == 3600),"active 3600 i=\(i)") }
        var queue = ReminderQueue()
        queue.add("取消",minutes:15,wallNow:20)
        queue.add("喝水\n休息",minutes:5,wallNow:20)
        queue.cancel(queue.items[1].id)
        expect(queue.items[0].remaining(at:319) == 1,"reminder remaining 1s")
        expect(queue.takeDue(wallNow:319,hidden:false) == nil,"reminder not due")
        // Simulate waking after the deadline while fullscreen DND is still active.
        expect(queue.items[0].remaining(at:3920) == 0,"reminder remaining 0s")
        expect(queue.takeDue(wallNow:3920,hidden:true) == nil,"reminder deferred while DND")
        expect(queue.takeDue(wallNow:3921,hidden:false)?.text == "喝水 休息","reminder delivered after DND")
        expect(queue.items.isEmpty && cleanLine(String(repeating:"歌",count:50)).count == 38,"reminder cleanLine")
    }

    @MainActor private static func companionCheck() throws {
        let g = CGContext(data:nil,width:1600,height:760,bitsPerComponent:8,bytesPerRow:6400,
                          space:CGColorSpaceCreateDeviceRGB(),bitmapInfo:CGImageAlphaInfo.premultipliedLast.rawValue)!
        g.translateBy(x:0,y:760)
        g.scaleBy(x:1,y:-1)
        NSGraphicsContext.saveGraphicsState()
        defer { NSGraphicsContext.restoreGraphicsState() }
        NSGraphicsContext.current = NSGraphicsContext(cgContext:g,flipped:true)
        g.paint("#FFFDFC")
        g.fill(CGRect(x:0,y:0,width:1600,height:760))
        g.paint("#F4EAF9")
        g.fill(CGRect(x:0,y:370,width:1600,height:390))
        for y in [248,628] {
            g.paint("#DFD1E9")
            g.fill(CGRect(x:20,y:y,width:1560,height:5))
        }
        let modes:[AccessoryMode] = [.xmas,.cny,.party]
        let moods:[Emote] = [.happy,.shy,.pout,.surprised,.none,.none]
        for i in 0..<6 {
            let r = CGRect(x:30+i*260,y:50,width:240,height:300)
            g.renderRoleFrame(i,sit:true,rect:r,elapsed:10,angle:0,blink:0,accessory:modes[i/2])
            let accessory:AccessoryMode = i == 4 ? .xmas : i == 5 ? .cny : .none
            g.renderRoleFrame(i,sit:true,rect:r.offsetBy(dx:0,dy:380),elapsed:10,angle:0,blink:0,
                              useAlt:i >= 4,accessory:accessory,mood:moods[i])
        }
        drawPomoBadge("⏰ 喝水休息一下吧    ×",rest:true,in:CGRect(x:555,y:380,width:220,height:32))
        drawPomoBadge("🎵 下一首：《小小乐队》 - 全员",rest:true,in:CGRect(x:800,y:380,width:280,height:32))
        let image = NSBitmapImageRep(cgImage:g.makeImage()!)
        try image.representation(using:.png,properties:[:])!.write(to:URL(fileURLWithPath:"macos_v635_check.png"))
    }

    @MainActor private static func facingCheck() throws {
        let g = CGContext(data:nil,width:1600,height:720,bitsPerComponent:8,bytesPerRow:6400,
                          space:CGColorSpaceCreateDeviceRGB(),bitmapInfo:CGImageAlphaInfo.premultipliedLast.rawValue)!
        g.translateBy(x:0,y:720)
        g.scaleBy(x:1,y:-1)
        NSGraphicsContext.saveGraphicsState()
        defer { NSGraphicsContext.restoreGraphicsState() }
        NSGraphicsContext.current = NSGraphicsContext(cgContext:g,flipped:true)
        g.paint("#FFFDFC")
        g.fill(CGRect(x:0,y:0,width:1600,height:720))
        g.paint("#F4EAF9")
        g.fill(CGRect(x:0,y:360,width:1600,height:360))
        for y in [CGFloat(245),580] {
            g.paint("#DFD1E9")
            g.fill(CGRect(x:20,y:y,width:1560,height:5))
        }
        for i in 0..<6 {
            let id = defaultOrder[i]
            let right = FacingMode.smart.facesRight(seat:i,count:6,midX:0,screenMidX:0)
            expect(right == (i < 3),"facingCheck inward \(i)")
            let rect = CGRect(x:30+260*i,y:47,width:240,height:300)
            g.layer {
                if i == 2 || i == 3 { g.turn(i == 2 ? 7 : -7,rect.midX,245) }
                g.renderRoleFrame(id,sit:true,rect:rect,elapsed:10,angle:0,blink:0,
                                  useAlt:useAltSit(id,wantRight:right),legSwing:i%2 == 0 ? 1 : -1)
            }
            g.renderRoleFrame(i,sit:true,rect:rect.offsetBy(dx:0,dy:335),elapsed:10,angle:0,blink:1.0,useAlt:true)
        }
        drawPomoBadge("🍅 24:59",rest:false,in:CGRect(x:753,y:10,width:94,height:32))
        let heart = NSAttributedString(string:"♥",attributes:[.font:NSFont.boldSystemFont(ofSize:30),
                                                               .foregroundColor:ink("#EF3952")])
        heart.draw(at:CGPoint(x:800-heart.size().width/2,y:65))
        let image = NSBitmapImageRep(cgImage:g.makeImage()!)
        try image.representation(using:.png,properties:[:])!.write(to:URL(fileURLWithPath:"macos_facing_features_check.png"))
    }
}
