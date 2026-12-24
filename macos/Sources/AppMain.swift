import AppKit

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

    static func test() throws {
        precondition(AssetLibrary.shared.verifyAllLoaded())
        let suite = "LittleBand.test."+UUID().uuidString
        let db = UserDefaults(suiteName:suite)!
        defer { db.removePersistentDomain(forName:suite) }
        var s = BandSettings.load(db)
        precondition(s.order == [0,1,3,5,2,4])
        s.order = [4,2,5,3,1,0]; s.save(db)
        precondition(BandSettings.load(db).order == s.order)
        s.order = [1,1,2,3,4,5]; s.save(db)
        precondition(BandSettings.load(db).order == defaultOrder)
        let fm = FileManager.default
        let temp = fm.temporaryDirectory.appendingPathComponent(UUID().uuidString)
        try Data([1]).write(to:temp)
        defer { try? fm.removeItem(at:temp) }
        precondition(canTrashPath(temp))
        let roots = ["/","/System","/Applications","/Library","/Users"].map { URL(fileURLWithPath:$0) }
        for url in roots+[fm.homeDirectoryForCurrentUser,Bundle.main.bundleURL] {
            precondition(!canTrashPath(url) && !canTrashBatch([temp,url]))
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
            precondition(landing.mode == mode)
            var actual = CGPoint(x:r.midX,y:r.midY)
            switch mode {
            case .taskbar: actual.y = r.maxY-r.height*845/1280
            case .peekTop: actual.y = r.maxY
            case .peekLeft: actual.x = r.minX
            default: actual.x = r.maxX
            }
            precondition(hypot(actual.x-p.x,actual.y-p.y)<0.01)
        }
        let stage = CGContext(data:nil,width:440,height:194,bitsPerComponent:8,bytesPerRow:1760,
                              space:CGColorSpaceCreateDeviceRGB(),bitmapInfo:CGImageAlphaInfo.premultipliedLast.rawValue)!
        stage.translateBy(x:0,y:194); stage.scaleBy(x:1,y:-1)
        let seat = CGRect(x:170,y:90,width:100,height:100)
        for i in 0..<6 {
            stage.renderRoleFrame(i,sit:false,rect:seat,elapsed:0.15,angle:14.5,blink:1)
            for frame in 0...150 {
                stage.clear(CGRect(x:0,y:0,width:440,height:194))
                stage.renderRelayFrame(i,(i+1)%6,CGFloat(frame)/30,seat)
            }
        }
        for mode in ["sitbar","ensemble","sleep"] {
            let width = 1920, height = mode == "sitbar" ? 800 : 420
            let g = CGContext(data:nil,width:width,height:height,bitsPerComponent:8,bytesPerRow:width*4,
                              space:CGColorSpaceCreateDeviceRGB(),bitmapInfo:CGImageAlphaInfo.premultipliedLast.rawValue)!
            g.translateBy(x:0,y:CGFloat(height)); g.scaleBy(x:1,y:-1)
            for i in 0..<6 {
                let id = mode == "sitbar" ? i : defaultOrder[i]
                let r = CGRect(x:i*320,y:0,width:320,height:400)
                if mode == "sleep" {
                    g.sprite("sleep\(id)", r)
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
                precondition(opaque > 500)
            }
            let image = NSBitmapImageRep(cgImage:g.makeImage()!)
            let name = "macos_\(mode)_check.png"
            try image.representation(using:.png,properties:[:])!.write(to:URL(fileURLWithPath:name))
        }
    }
}
