import AppKit

let defaultFacesRight = [true, false, true, true, true, true]
func useAltSit(_ id:Int, wantRight:Bool) -> Bool { wantRight != defaultFacesRight[id] }

private let sitAltEyeOverlays: [[(CGFloat,CGFloat,CGFloat,CGFloat,String)]] = [
    [(329.62,365.24,14.0,20.0,"#FAD4C4"), (423.08,390.82,17.5,22.0,"#FAD4C5")],
    [],
    [(400.69,345.88,14.5,21.0,"#FBD8C5"), (500.79,374.17,17.5,21.5,"#FBD9C8")],
    [(352.55,370.52,13.5,17.5,"#FAD5C1"), (447.79,395.86,17.0,21.0,"#FBD5C3")],
    [(370.21,351.32,12.0,21.5,"#FAD0BC"), (444.18,370.77,14.5,17.5,"#FBD7C4")],
    [(385.21,327.00,15.5,22.5,"#FAD5C9"), (479.19,355.64,18.5,23.0,"#FBD4C7")]
]

func svg(_ source:String) -> CGPath {
    let tokens = source.replacingOccurrences(of:"([A-Z])",with:" $1 ",options:.regularExpression)
        .split { $0 == " " || $0 == "," }
    let path = CGMutablePath()
    var i = 0, op = ""
    func number() -> CGFloat { defer { i += 1 }; return CGFloat(Double(tokens[i])!) }
    func point() -> CGPoint { CGPoint(x:number(),y:number()) }
    while i < tokens.count {
        if tokens[i].first!.isLetter { op = String(tokens[i]); i += 1 }
        switch op {
        case "M": path.move(to:point()); op = "L"
        case "H": path.addLine(to:CGPoint(x:number(),y:path.currentPoint.y))
        case "V": path.addLine(to:CGPoint(x:path.currentPoint.x,y:number()))
        case "L": path.addLine(to:point())
        case "Q":
            let c = point()
            path.addQuadCurve(to:point(),control:c)
        case "C":
            let a = point(), b = point()
            path.addCurve(to:point(),control1:a,control2:b)
        case "Z": path.closeSubpath(); op = ""
        default: fatalError(source)
        }
    }
    return path
}
func unit(_ x:CGFloat) -> CGFloat { min(1,max(0,x)) }
func smooth(_ x:CGFloat) -> CGFloat {
    let u = unit(x)
    return u*u*u*(10+u*(6*u-15))
}
extension CGContext {
    func layer(_ draw:()->Void) { saveGState(); draw(); restoreGState() }
    func turn(_ degrees:CGFloat,_ x:CGFloat,_ y:CGFloat) {
        translateBy(x:x,y:y)
        rotate(by:degrees * .pi / 180)
        translateBy(x:-x,y:-y)
    }
    func sprite(_ key:String,_ rect:CGRect) {
        layer {
            translateBy(x:rect.minX,y:rect.maxY)
            scaleBy(x:1,y:-1)
            draw(AssetLibrary.shared[key],in:CGRect(origin:.zero,size:rect.size))
        }
    }
    func mask(_ key:String, excluding rect:CGRect? = nil) {
        if let rect = rect { addRect(rect) }
        addPath(Art.paths[key]!)
        clip(using:.evenOdd)
    }
    func paint(_ hex:String) { setFillColor(ink(hex).cgColor) }
    func renderRoleFrame(_ id:Int, sit:Bool, rect:CGRect, elapsed:CGFloat, angle:CGFloat, blink:CGFloat, direction:CGFloat = 1,
                         useAlt:Bool = false, legSwing:CGFloat = 0) {
        saveGState()
        defer { restoreGState() }
        let box = CGRect(x:0,y:0,width:sit ? 1024 : 1254,height:sit ? 1280 : 1254)
        translateBy(x:rect.minX,y:rect.minY)
        scaleBy(x:rect.width/box.width,y:rect.height/box.height)
        let alt = sit && useAlt
        let key = (alt ? "sitbaralt" : sit ? "sitbar":"pet")+String(id)
        let move = smooth(elapsed/0.105)*(1-smooth((elapsed-0.23)/0.38))
        if alt && elapsed < 0.85 {
            if id == 0 {
                translateBy(x:0,y:-14*sin(CGFloat.pi*smooth(elapsed/0.32)))
                turn(angle*0.22,512,845)
            } else if id == 2 {
                let pull = move*direction
                turn(-2*pull,512,650)
                translateBy(x:512,y:0)
                scaleBy(x:1+0.045*pull,y:1)
                translateBy(x:-512,y:0)
            } else {
                let phase = elapsed*10 + CGFloat(id)*1.13
                translateBy(x:0,y:-move*(20+7*cos(2*phase)))
                turn(move*2.8*sin(phase),512,845)
            }
        }
        if sit && abs(legSwing) > 0.004 {
            // Overlap the knee seam. Keep the reverse coat and crossed boots together.
            let splits:[CGFloat] = [512,460,540,574,582,534,512,564,512,450,442,800]
            let split = splits[id+(alt ? 6:0)]
            layer {
                clip(to:CGRect(x:0,y:843,width:1024,height:42))
                sprite(key,box)
            }
            for left in [true,false] {
                if !left && alt && id == 5 { continue }
                layer {
                    turn((left ? 6.5 : -6.5)*legSwing,left ? 435:589,845)
                    clip(to:CGRect(x:left ? 0:split,y:843,width:left ? split:1024-split,height:437))
                    sprite(key,box)
                }
            }
            clip(to:CGRect(x:0,y:0,width:1024,height:848))
        }
        if alt { sprite(key,box) }
        else if id == 0 && elapsed < 0.85 {
            sprite(key,box)
            layer {
                mask(sit ? "sitStrumCut":"guitarHandCut")
                paint("#271F1D"); fill(box)
                layer {
                    setAlpha(sit ? 0.45:1)
                    sprite(key,box.offsetBy(dx:sit ? 24:58,dy:sit ? -76 : -172))
                }
                if !sit {
                    layer {
                        setAlpha(0.32); paint("#201815")
                        addPath(Art.paths["guitarBodyUnderPatch"]!); fillPath()
                    }
                }
                turn(sit ? -32 : -34,sit ? 370:414,sit ? 704:907)
                let pickup = sit ? CGRect(x:349,y:670,width:42,height:68):CGRect(x:381,y:851,width:66,height:112)
                paint(sit ? "#DAA768":"#B4915C"); fill(pickup)
                let rim = sit ? CGRect(x:354,y:676,width:32,height:56):CGRect(x:389,y:862,width:50,height:91)
                paint(sit ? "#594336":"#46352A"); fill(rim)
                setStrokeColor(ink("#FFE8BE").cgColor); stroke(rim,width:4)
            }
            saveGState()
            if sit { mask("sitStrumCut") }
            for n in 0..<6 {
                let f = CGFloat(n), z = elapsed-0.032-0.011*f
                let ring:CGFloat = z > 0 ? sin(96*z)*exp(-10.5*z)*(sit ? 3:4.2) : 0
                let x:CGFloat = sit ? 304+5*f : 355+8*f
                let y:CGFloat = sit ? 688+8*f : 900+11*f
                self.move(to:CGPoint(x:x,y:y))
                let mid = CGPoint(x:x+(sit ? 70:132),y:y-(sit ? 43:91)+ring)
                addLine(to:mid); setStrokeColor(ink("#C7A984").cgColor); setLineWidth(2); strokePath()
                self.move(to:mid)
                addLine(to:CGPoint(x:x+(sit ? 122:270),y:y-(sit ? 75:185)))
                setStrokeColor(ink("#EFD8B5").cgColor); setLineWidth(1.8); strokePath()
            }
            if sit { paint("#F8D5C3"); fillEllipse(in:CGRect(x:237,y:614,width:84,height:60)) }
            restoreGState()
            layer {
                turn(angle,sit ? 276:290,sit ? 642:816)
                if !sit { paint("#B91939"); addPath(Art.paths["guitarPickShape"]!); fillPath() }
                mask(sit ? "sitStrumHand":"guitarHandShape"); sprite(key,box)
            }
        } else if id == 2 && move > 0 {
            let prefix = sit ? "sitAcc":"acc"
            let pull = move * (direction >= 0 ? 1.0 : -0.82)
            let dx = (sit ? 54:72)*pull
            paint("#BDCCE4"); addPath(Art.paths[prefix+"Inset"]!); fillPath()
            layer {
                mask(prefix+"BellowsClip",excluding:box); mask(prefix+"RightClip",excluding:box)
                sprite(key,box)
            }
            layer {
                mask(prefix+"MovingSide")
                if dx > 0 { layer { mask(prefix+"Hinge"); sprite(key,box) } }
                turn(-2.2*pull,sit ? 565:672,sit ? 745:1018)
                for part in (dx > 0 ? ["EndFold","BellowsClip","RightClip"] : ["BellowsClip","RightClip"]) {
                    layer {
                        if part == "BellowsClip" {
                            let x:CGFloat = sit ? 518:608
                            translateBy(x:x,y:0); scaleBy(x:1+dx/(sit ? 185:240),y:1)
                            translateBy(x:-x,y:0)
                        } else { translateBy(x:dx,y:0) }
                        mask(prefix+part); sprite(key,box)
                    }
                }
            }
        } else if id != 0 && id != 2 && move > 0 {
            let cut = (sit ? "sitMicHandCut":"micHandCut")+String(id)
            layer {
                mask(cut)
                layer {
                    mask((sit ? "sitTorsoBackClip":"torsoBackClip")+String(id))
                    let cloth = sit ? ["","#382D29","","#EFAE9D","#FAE5D7","#292429"] :
                        ["","#2A2220","","#DFA9A2","#E3D2BE","#29262A"]
                    paint(cloth[id]); fill(box)
                    if sit && id == 3 { setAlpha(0.54); sprite(key,box.offsetBy(dx:149,dy:-28)) }
                }
                layer {
                    mask((sit ? "sitFaceClip":"faceClip")+String(id))
                    paint(["","#FBDBCE","","#FCDBCB","#FDDCCA","#FBDED2"][id]); fill(box)
                }
                if sit, let jaw = Art.paths["sitJaw"+String(id)] {
                    addPath(jaw); setStrokeColor(ink("#773F36").cgColor); setLineWidth(3); strokePath()
                }
            }
            layer { mask(cut,excluding:box); sprite(key,box) }
            let x = (sit ? Art.sitMx:Art.mx)[id], y = (sit ? Art.sitMy:Art.my)[id]
            let w:CGFloat = sit ? 10:14.5, h = (sit ? 10:13)*move
            paint("#762D39"); fillEllipse(in:CGRect(x:x-w,y:y-h,width:2*w,height:2*h))
            layer {
                translateBy(x:(sit ? Art.sitMicShiftX:Art.micShiftX)[id]*move,
                            y:(sit ? Art.sitMicShiftY:Art.micShiftY)[id]*move)
                turn((sit ? Art.sitMicAngle:Art.micAngle)[id]*move,
                     (sit ? Art.sitMicPivotX:Art.micPivotX)[id],(sit ? Art.sitMicPivotY:Art.micPivotY)[id])
                mask(cut); sprite(key,box)
            }
        } else { sprite(key,box) }
        if blink > 0 {
            let eyes = (alt ? sitAltEyeOverlays : sit ? Art.sitEyeOverlays:Art.seatEyeOverlays)[id]
            guard eyes.count == 2 else { return }
            let slope = atan2(eyes[1].1-eyes[0].1,eyes[1].0-eyes[0].0)
            let tilt = max(-14,min(14,slope*99/CGFloat.pi))
            for (x,y,a,b,color) in eyes {
                layer {
                    let pad = CGRect(x:x-1.4*a,y:y-1.32*b,width:2.8*a,height:2.64*b)
                    clip(to:CGRect(x:pad.minX,y:pad.minY,width:pad.width,height:pad.height*1.02*unit(blink*1.38)))
                    paint(color); fillEllipse(in:pad)
                }
                let lash = y+b*(1.32*blink-0.8), width = a*(0.98+0.24*blink)
                let arch = blink < 0.68 ? 3.5*(1-blink/0.68) : -b*0.6*smooth((blink-0.68)/0.32)
                let end = lash+max(0,-arch*0.35)
                saveGState(); turn(tilt,x,y)
                self.move(to:CGPoint(x:x-width,y:end))
                addQuadCurve(to:CGPoint(x:x+width,y:end),control:CGPoint(x:x,y:lash+arch))
                setStrokeColor(ink("#2B1A16").cgColor); setLineWidth(6.2); setLineCap(.round); strokePath()
                restoreGState()
            }
        }
    }
}
