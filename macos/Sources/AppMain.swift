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
        let future = Data(#"{"dockMode":"future","accessoryMode":99,"point":"invalid","sound":42,"affection":[1,2,3,4,5,6],"unlocked":{"pat":"2026-01-05"},"order":[2,3,4,5,0,1],"stickyText":"keep me"}"#.utf8)
        let recovered = try JSONDecoder().decode(BandSettings.self,from:future)
        expect(recovered.dockMode == .taskbar && recovered.accessoryMode == .auto &&
               recovered.point == nil && recovered.sound,"invalid fields use defaults")
        expect(recovered.affection == [1,2,3,4,5,6] && recovered.unlocked == ["pat":"2026-01-05"] &&
               recovered.order == [2,3,4,5,0,1] && recovered.stickyText == "keep me","preserve valid fields")
        try checkLiving(decoded)
        try checkForms(decoded)
        decoded.accessoryMode = .cny
        decoded.affection[4] = 50
        decoded.walkEnabled = false
        decoded.sedentaryEnabled = false
        decoded.nowPlayingEnabled = false
        expect(decoded.memberFacing == Array(repeating:.smart,count:6),"legacy member facing")
        let short = try JSONDecoder().decode(BandSettings.self,from:Data(#"{"memberFacing":[2]}"#.utf8))
        expect(short.memberFacing == decoded.memberFacing,"invalid member count")
        decoded.facingMode = .left
        decoded.memberFacing[2] = .right
        decoded.musicReact = true
        decoded.dndAuto = false
        let saved = try JSONDecoder().decode(BandSettings.self,from:JSONEncoder().encode(decoded))
        expect(saved.accessoryMode == .cny && saved.affection[4] == 50,"saved accessory/affection")
        expect(!saved.walkEnabled && !saved.sedentaryEnabled && !saved.nowPlayingEnabled,"saved v635 toggles")
        stage("companion")
        checkCompanion()
        expect(saved.facingMode == .left && saved.musicReact && !saved.dndAuto,"saved v634 fields")
        expect(saved.memberFacing == decoded.memberFacing,"saved member facing")
        expect(saved.effectiveFacing(for:2) == .right && saved.effectiveFacing(for:1) == .left,"override global")
        var mixed = saved
        mixed.facingMode = .smart
        mixed.memberFacing[0] = .left
        mixed.memberFacing[5] = .right
        for i in 0..<6 {
            let right = mixed.effectiveFacing(for:i).facesRight(seat:i,count:6,midX:0,screenMidX:0)
            expect(right == [false,true,true,false,false,true][i],"mixed facing")
        }
        mixed.setGlobalFacing(.right)
        expect(mixed.facingMode == .right && mixed.memberFacing.allSatisfy { $0 == .smart },"global reset")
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
        expect(AssetLibrary.shared.verifyAllLoaded(),"verifyAllLoaded 411")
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
        let libraryRoot = fm.homeDirectoryForCurrentUser.appendingPathComponent("Library").resolvingSymlinksInPath()
        for folder in ["Mobile Documents/com~apple~CloudDocs","CloudStorage/OneDrive-Personal"] {
            let container = libraryRoot.appendingPathComponent(folder)
            expect(isProtectedPath(container),"protect cloud root \(folder)")
            expect(!isProtectedPath(container.appendingPathComponent("doc.txt")),"allow cloud file \(folder)")
        }
        for item in ["CloudStorage","Preferences/test.plist","Keychains/test","Application Support/test"] {
            expect(isProtectedPath(libraryRoot.appendingPathComponent(item)),"protect \(item)")
        }
        let trashRoot = fm.homeDirectoryForCurrentUser.appendingPathComponent(".Trash").resolvingSymlinksInPath()
        expect(isProtectedPath(trashRoot.appendingPathComponent("item.txt")),"protect trash item")
        for dir in ["Library",".Trash"] {
            let root = fm.homeDirectoryForCurrentUser.appendingPathComponent(dir).resolvingSymlinksInPath()
            expect(isProtectedPath(root.appendingPathComponent("nested/file.txt")),"protect descendants of \(dir)")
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
        for mode in DockMode.allCases {
            for high in [false,true] {
                let p = CGPoint(x:high ? area.maxX+100 : area.minX-100,y:high ? area.maxY+100 : area.minY-100)
                let r = predictSnap(p,area,180,force:mode).rect
                if mode == .taskbar || mode == .peekTop || mode == .free {
                    let x = high ? area.maxX-r.width/2 : area.minX+r.width/2
                    expect(abs(r.midX-x) < 0.01,"horizontal clamp \(mode)")
                }
                if mode == .peekLeft || mode == .peekRight || mode == .free {
                    let y = high ? area.maxY-r.height/2 : area.minY+r.height/2
                    expect(abs(r.midY-y) < 0.01,"vertical clamp \(mode)")
                }
            }
        }
        let compact = CGRect(x:0,y:0,width:1200,height:600)
        let side: CGFloat = 360
        let sample = predictSnap(CGPoint(x:compact.midX,y:compact.midY),compact,side,force:.peekLeft).rect
        let offsets = ensembleOffsets(count:6, step:side, availableSpan:compact.height, spriteSize:sample.height)
        let centers = offsets.map { offset -> CGFloat in
            let p = CGPoint(x:compact.midX,y:compact.midY+offset)
            return predictSnap(p,compact,side,force:.peekLeft).rect.midY
        }
        expect(centers.count == 6,"six left-edge pets")
        for (i,y) in centers.enumerated() {
            expect(y >= sample.height/2 && y <= compact.height-sample.height/2,"left-edge center in bounds")
            if i > 0 { expect(y > centers[i-1],"distinct increasing left-edge centers") }
        }
        let tiny = CGRect(x:0,y:0,width:60,height:40)
        let oversized = predictSnap(.zero,tiny,180,force:.free).rect
        expect(oversized.midX == tiny.midX && oversized.midY == tiny.midY,"oversized centered")
        stage("stroll_relay")
        let stageCtx = CGContext(data:nil,width:440,height:194,bitsPerComponent:8,bytesPerRow:1760,
                                 space:CGColorSpaceCreateDeviceRGB(),bitmapInfo:CGImageAlphaInfo.premultipliedLast.rawValue)!
        stageCtx.translateBy(x:0,y:194); stageCtx.scaleBy(x:1,y:-1)
        let seat = CGRect(x:170,y:90,width:100,height:100)
        expect(AssetLibrary.shared["acc_bstar"].width == 512,"sleep crown asset")
        func propPixels(_ id:Int,_ row:Int,_ weather:WeatherMode,_ phase:DailyRoutinePhase,
                        _ hat:AccessoryMode = .none,form:RoleForm? = nil,elapsed:CGFloat = 2,mood:Emote = .none) -> Data {
            stageCtx.clear(CGRect(x:0,y:0,width:440,height:194))
            if row == 3 {
                stageCtx.drawSleep(id,seat,hat,weather:weather,phase:phase)
            } else {
                stageCtx.renderRoleFrame(id,sit:row != 2,rect:seat,elapsed:elapsed,angle:0,blink:0,
                                         useAlt:row == 1,accessory:hat,mood:mood,weather:weather,phase:phase,form:form)
            }
            return Data(bytes:stageCtx.data!,count:stageCtx.bytesPerRow * stageCtx.height)
        }
        // Free pose 0 at this scale has its face near x=218 and side badge near x=246.
        let neutralAnimal = propPixels(0,2,.off,.none,.animal)
        for mood in [Emote.happy,.shy,.pout,.surprised] {
            let expressive = propPixels(0,2,.off,.none,.animal,mood:mood)
            var badgeChanged = false
            for y in 0..<stageCtx.height {
                let row = y*stageCtx.bytesPerRow
                let face = (row+200*4)..<(row+237*4)
                let badge = (row+239*4)..<(row+254*4)
                expect(expressive[face] == neutralAnimal[face],"animal face unchanged \(mood)")
                if expressive[badge] != neutralAnimal[badge] { badgeChanged = true }
            }
            expect(badgeChanged,"animal side badge \(mood)")
        }
        for id in 0..<6 {
            for row in 0..<4 {
                let plain = propPixels(id,row,.off,.none)
                if row < 3 {
                    let form:RoleForm = defaultMemberForms[id] == .vocal ? .instrument : .vocal
                    let body = propPixels(id,row,.off,.none,form:form)
                    expect(body != plain && body.contains(where:{ $0 != 0 }),"alternate body")
                    expect(body != propPixels(id,row,.off,.none,form:form,elapsed:0.14),"form motion")
                    for hat in [AccessoryMode.party,.birthdayStar,.xmas,.cny] {
                        let decorated = propPixels(id,row,.off,.none,hat,form:form)
                        expect(decorated != body && decorated != propPixels(id,row,.off,.none,hat),"form overlay")
                    }
                    let animal = propPixels(id,row,.off,.none,.animal)
                    expect(animal == propPixels(id,row,.off,.none,.animal,form:form),"animal priority")
                }
                for weather in [WeatherMode.rain,.cold,.hot] {
                    expect(propPixels(id,row,weather,.none) != plain,"weather prop")
                }
                for phase in [DailyRoutinePhase.morning,.night] {
                    expect(propPixels(id,row,.off,phase) != plain,"routine prop")
                }
                for hat in [AccessoryMode.party,.birthdayStar,.xmas,.cny,.animal] {
                    let bare = propPixels(id,row,.off,.none,hat)
                    if hat == .animal { expect((bare == plain) == (row == 3),"animal hood only when awake") }
                    let cold = propPixels(id,row,.cold,.none,hat)
                    expect((bare != cold) == (hat == .cny),"earmuff priority")
                }
            }
        }
        func sleepPixels(_ id:Int,_ mode:AccessoryMode,_ birthday:Int) -> Data {
            stageCtx.clear(CGRect(x:0,y:0,width:440,height:194))
            let effective = effectiveAccessory(for:id,resolved:mode,birthdayRole:birthday)
            stageCtx.drawSleep(id,seat,effective)
            return Data(bytes:stageCtx.data!,count:stageCtx.bytesPerRow * stageCtx.height)
        }
        for id in 0..<6 {
            let auto = sleepPixels(id,.party,id)
            expect(auto == sleepPixels(id,.birthdayStar,-1),"manual sleep crown")
            expect(auto != sleepPixels(id,.party,-1),"birthday sleep crown differs from party")
        }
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
            for (sit,alt) in [(true,false),(true,true),(false,false)] {
                stageCtx.renderRoleFrame(i,sit:sit,rect:seat,elapsed:0.15,angle:14.5,blink:0,
                                         useAlt:alt,accessory:.cny)
            }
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

    @MainActor private static func checkForms(_ legacy:BandSettings) throws {
        stage("dual forms")
        var settings = legacy
        expect(settings.memberForm == [.instrument,.vocal,.instrument,.vocal,.vocal,.vocal],"legacy forms")
        for json in [#"{"memberForm":[0]}"#,#"{"memberForm":[0,1,2,0,0,0]}"#] {
            let invalid = try JSONDecoder().decode(BandSettings.self,from:Data(json.utf8))
            expect(invalid.memberForm == defaultMemberForms,"invalid forms")
        }
        let synth = SoundSynth()
        for form in RoleForm.allCases {
            settings.setGlobalForm(form)
            let slots = form == .vocal ? [1,1,1,1,1,5] : [0,9,2,10,11,12]
            for id in 0..<6 {
                expect(settings.memberForm[id] == form,"global form")
                expect(synth.soundSlot(for:id,form:form) == slots[id],"role voice")
            }
        }
        settings.resetDefaultForms()
        expect(settings.memberForm == defaultMemberForms,"form reset")
        for id in 0..<6 {
            settings.toggleMemberForm(id)
            expect(settings.isAltForm(id),"individual form")
        }
        let saved = try JSONDecoder().decode(BandSettings.self,from:JSONEncoder().encode(settings))
        expect(saved.memberForm == settings.memberForm,"saved forms")
        for slot in 0...12 {
            if slot >= 6 { expect(synth.soundSlot(for:slot,form:.vocal) == slot,"effect slot") }
            for k in 0..<(slot >= 9 ? 5 : 1) {
                let data = synth.wave(slot,k:k)
                let frames = slot == 6 || slot == 8 ? 33075 : 11025
                expect(data.count == 44+2*frames && data.starts(with:"RIFF".utf8),"wave header")
                expect(data.dropFirst(44).contains(where:{ $0 != 0 }) && NSSound(data:data) != nil,"wave samples")
            }
        }
    }

    @MainActor private static func checkLiving(_ legacy:BandSettings) throws {
        var retry = WeatherRetry()
        for delay in [120.0,3600,120,3600] {
            expect(retry.nextDelay() == delay,"weather retry cycle")
        }
        expect(retry.nextDelay() == 120,"weather first request")
        retry.reset()
        expect(retry.nextDelay() == 120,"weather success reset")
        stage("pet menu anchors")
        let bounds = CGRect(x:10,y:20,width:200,height:160)
        let anchors:[(DockMode,NSRectEdge)] = [
            (.taskbar,.minY),(.peekTop,.maxY),(.peekLeft,.maxX),(.peekRight,.minX),(.free,.minY)
        ]
        for (mode,expected) in anchors {
            let (rect,edge) = AppController.menuAnchor(mode:mode,bounds:bounds,padding:20)
            expect(rect == CGRect(x:30,y:40,width:160,height:120) && edge == expected,"menu anchor \(mode)")
        }
        let fallback = AppController.menuAnchor(mode:.free,bounds:bounds,padding:80)
        expect(fallback.0 == bounds,"empty menu inset")
        stage("living and utilities 6.36.1")
        var s = legacy
        expect(!s.autoWeatherEnabled && s.manualWeather == .off && s.stickyText.isEmpty,"private defaults")
        expect(s.highFives == 0 && s.daysSeen.isEmpty && s.unlocked.isEmpty,"legacy progress")
        let samples:[(String,String,WeatherMode)] = [
            ("32","Light rain",.rain),("-2","Snow",.rain),("10","Clear",.cold),
            ("29","Sunny",.hot),("18","Cloudy",.off)
        ]
        for (temp,desc,mode) in samples {
            let json = #"{"current_condition":[{"temp_C":"\#(temp)","weatherDesc":[{"value":"\#(desc)"}]}]}"#
            let f = parseWttrJSON(Data(json.utf8))
            expect(f?.mode == mode && f?.temperature == Int(temp) && f?.description == desc,"forecast "+desc)
        }
        let longSky = "Rain"+String(repeating:"x",count:40001)
        let longJSON = #"{"current_condition":[{"temp_C":20,"weatherDesc":[{"value":"\#(longSky)"}]}]}"#
        let bounded = parseWttrJSON(Data(longJSON.utf8))
        expect(bounded?.description.count == 64 && bounded?.summary.count == 64,"forecast limits")
        expect(parseWttrJSON(Data("{}".utf8)) == nil && parseWttrJSON(Data("oops".utf8)) == nil,"bad forecast")
        expect(banter.count == 15 && mishapLines.count == 6,"scene counts")
        for a in 0..<6 {
            expect(!mishapLines[a].0.isEmpty && !mishapLines[a].1.isEmpty,"mishap and recovery")
            for b in (a+1)..<6 {
                let pair = banter[a*10+b]
                expect(pair?.0.isEmpty == false && pair?.1.isEmpty == false,"banter \(a) \(b)")
            }
        }
        func date(_ minute:Int,_ day:Int = 5) -> Date {
            localCalendar.date(from:DateComponents(year:2026,month:1,day:day,hour:minute/60,minute:minute%60))!
        }
        let phases:[(Int,DailyRoutinePhase)] = [
            (0,.night),(299,.night),(300,.none),(389,.none),(390,.morning),(599,.morning),
            (600,.none),(690,.noon),(809,.noon),(810,.none),(900,.afternoonTea),
            (989,.afternoonTea),(990,.none),(1349,.none),(1350,.night)
        ]
        for (m,p) in phases { expect(routinePhase(date(m)) == p,"routine \(m)") }
        expect(routinePhase(date(600,4)) == .weekend,"Sunday")
        expect(s.dueOffWork(date(1080)) && !s.dueOffWork(date(1080,3)) && !s.dueOffWork(date(1079)),"weekday")
        s.lastOffWorkDate = dayKey(date(1080))
        expect(!s.dueOffWork(date(1080)),"once per day")
        s.setOffWorkTime(date(1080))
        expect(!s.dueOffWork(date(1080)),"unchanged schedule remains fired")
        s.setOffWorkTime(date(1081))
        expect(s.lastOffWorkDate.isEmpty && s.dueOffWork(date(1081)),"minute edit re-arms today")
        s.lastOffWorkDate = dayKey(date(1081))
        s.setOffWorkTime(date(1141))
        expect(s.lastOffWorkDate.isEmpty && s.dueOffWork(date(1141)),"hour edit re-arms today")
        s.setOffWorkTime(date(1040))
        expect(s.dueOffWork(date(1040,6)),"custom curtain time")
        s.offWorkAutoEnabled = false
        expect(!s.dueOffWork(date(1040,6)),"manual only")
        var offer = HighFiveOffer()
        expect(!offer.sample(3,at:0,quiet:true) && !offer.sample(3,at:2.39,quiet:true),"hover delay")
        expect(offer.sample(3,at:2.4,quiet:true) && offer.accepts(3,at:3),"high-five offer")
        expect(!offer.accepts(2,at:3) && !offer.accepts(3,at:offer.end),"wrong seat or expired")
        s.highFive(3)
        expect(s.affection[3] == 2 && s.highFives == 1,"high-five reward")
        var timer = Countdown(minutes:3,label:"休息",now:10)
        timer.toggle(20)
        expect(timer.remaining(500) == 170 && !timer.finished(500),"paused countdown")
        timer.toggle(500)
        expect(!timer.finished(669.9) && timer.finished(670) && timer.caption(670).contains("00:00"),"deadline")
        expect(cleanNote(String(repeating:"🎸",count:81)).count == 80,"note clamp")
        s.setNote(" A\r\nB\rC\nD ")
        s.stickyFolded.toggle()
        expect(s.stickyText == "A\nB\nC" && s.stickyFolded,"note fold")
        expect(AchievementDef.all.count == 12 && s.unlock(on:"2026-01-05") == ["初次击掌"],"first unlock")
        s.highFives = 10; s.patsTotal = 20; s.feedsTotal = 15; s.trashTotal = 10
        s.focusDone = 3; s.countdowns = 3; s.ensemble6Seen = true; s.mishaps = 5
        s.curtainCalls = 1; s.nightSeen = true; s.daysSeen = (1...7).map { dayKey(date(0,$0)) }
        expect(s.unlock(on:"2026-01-07").count == 11 && s.unlock(on:"2026-01-08").isEmpty,"unlock once")
        s.autoWeatherEnabled = true; s.manualWeather = .cold
        let encoder = JSONEncoder()
        encoder.outputFormatting = [.sortedKeys]
        s.accessoryMode = .animal
        let data = try encoder.encode(s)
        let copy = try JSONDecoder().decode(BandSettings.self,from:data)
        let encoded = try encoder.encode(copy)
        expect(copy.accessoryMode == .animal && copy.accessoryMode.rawValue == 6,"animal preference")
        expect(encoded == data && copy.unlocked["first_five"] == "2026-01-05","v636 round trip")
    }

    private static func checkCompanion() {
        func date(_ md:Int,_ hour:Int = 12) -> Date {
            localCalendar.date(from:DateComponents(year:2026,month:md/100,day:md%100,hour:hour))!
        }
        func checkWindow(_ center:Date,_ mode:AccessoryMode) {
            for offset in -2...2 {
                let day = localCalendar.date(byAdding:.day,value:offset,to:center)!
                expect(resolveAccessory(.auto,on:day) == (abs(offset) <= 1 ? mode : .none),"holiday boundary \(day)")
                if mode == .party {
                    for id in 0..<6 {
                        let birthday = birthdayRole(on:day)
                        let expected:AccessoryMode = offset == 0 && id == birthdayRole(on:center) ? .birthdayStar : .party
                        expect(effectiveAccessory(for:id,resolved:.party,birthdayRole:birthday) == expected,"birthday team")
                        expect(effectiveAccessory(for:id,resolved:.birthdayStar,birthdayRole:birthday) == .birthdayStar,"crown preview")
                    }
                    expect(birthdayRole(on:day) == (offset == 0 ? birthdayRole(on:center) : -1),"birthday greeting \(day)")
                }
            }
        }
        expect(names == ["生","醒","亮","糊","虎","远"],"names table")
        for (role,md) in [725,305,1130,919,424,602].enumerated() {
            checkWindow(date(md),.party)
            expect(birthdayRole(on:date(md)) == role,"birthdayRole \(md) -> \(role)")
            expect(resolveAccessory(.auto,on:date(md)) == .party,"birthday party hat \(md)")
            expect(resolveAccessory(.xmas,on:date(md)) == .xmas,"override xmas \(md)")
            expect(resolveAccessory(.none,on:date(md)) == .none,"override none \(md)")
        }
        checkWindow(date(1225),.xmas)
        checkWindow(date(217),.cny)
        checkWindow(localCalendar.date(from:DateComponents(year:2027,month:1,day:1,hour:12))!,.cny)
        checkWindow(localCalendar.date(from:DateComponents(year:2027,month:2,day:6,hour:12))!,.cny)
        for md in [119,125,221,815,1219,1228,1229] {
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
        for id in 0..<6 {
            for prefix in ["petform","sitbarform","sitbaraltform","petxmas","sitbarxmas","sitbaraltxmas","petcny","sitbarcny","sitbaraltcny","petparty","sitbarparty","sitbaraltparty","petbstar","sitbarbstar","sitbaraltbstar","petanimal","sitbaranimal","sitbaraltanimal"] {
                let image = AssetLibrary.shared[prefix+String(id)]
                let free = prefix.hasPrefix("pet")
                let tall = ["petxmas","petparty","petbstar","petanimal"].contains(prefix)
                expect(image.width == (free ? 1254 : 1024) && image.height == (tall ? 1400 : free ? 1254 : 1280),prefix+String(id))
            }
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
        drawPomoBadge("🎵 正在播放：《小小乐队》 - 全员",rest:true,in:CGRect(x:800,y:380,width:280,height:32))
        let image = NSBitmapImageRep(cgImage:g.makeImage()!)
        try image.representation(using:.png,properties:[:])!.write(to:URL(fileURLWithPath:"macos_v635_check.png"))
    }

    @MainActor private static func facingCheck() throws {
        let g = CGContext(data:nil,width:1600,height:1080,bitsPerComponent:8,bytesPerRow:6400,
                          space:CGColorSpaceCreateDeviceRGB(),bitmapInfo:CGImageAlphaInfo.premultipliedLast.rawValue)!
        g.translateBy(x:0,y:1080)
        g.scaleBy(x:1,y:-1)
        NSGraphicsContext.saveGraphicsState()
        defer { NSGraphicsContext.restoreGraphicsState() }
        NSGraphicsContext.current = NSGraphicsContext(cgContext:g,flipped:true)
        g.paint("#FFFDFC")
        g.fill(CGRect(x:0,y:0,width:1600,height:1080))
        g.paint("#F4EAF9")
        g.fill(CGRect(x:0,y:360,width:1600,height:360))
        g.paint("#EEEAF9")
        g.fill(CGRect(x:0,y:720,width:1600,height:245))
        g.paint("#302C43")
        g.fill(CGRect(x:0,y:965,width:1600,height:115))
        for y in [CGFloat(245),580] {
            g.paint("#DFD1E9")
            g.fill(CGRect(x:20,y:y,width:1560,height:5))
        }
        for i in 0..<6 {
            let form:RoleForm = defaultMemberForms[i] == .vocal ? .instrument : .vocal
            g.renderRoleFrame(i,sit:true,rect:CGRect(x:30+260*i,y:767,width:240,height:300),
                              elapsed:0.14,angle:0,blink:0,form:form)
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
