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
    private func formPerformance(_ id:Int,_ sit:Bool,_ elapsed:CGFloat,_ power:CGFloat) {
        let beat = elapsed*10 + CGFloat(id)*1.13
        let tilt:CGFloat, lift:CGFloat
        switch id {
        case 1:
            tilt = 1.8*sin(beat*2)
            let nod = sin(beat*1.6)
            lift = -12*nod*nod*nod*nod
        case 3:
            tilt = 4*sin(beat*1.5)
            lift = 25*abs(sin(beat*1.5))
        case 4:
            tilt = 6*sin(beat*1.25)
            lift = 16+12*cos(beat*2.5)
        case 5:
            tilt = 2.5*sin(beat*0.68)
            lift = -14*(1-cos(beat*0.68))
        default:
            tilt = 3.6*sin(beat)
            lift = 17+10*cos(beat*2)
        }
        translateBy(x:0,y:-power*lift)
        turn(power*tilt,sit ? 512 : 627,sit ? 845 : 1080)
    }
    func renderRoleFrame(_ id:Int, sit:Bool, rect:CGRect, elapsed:CGFloat, angle:CGFloat, blink:CGFloat, direction:CGFloat = 1,
                         useAlt:Bool = false, legSwing:CGFloat = 0, accessory resolved:AccessoryMode = .none, birthdayId:Int = -1,
                         mood:Emote = .none, weather:WeatherMode = .off, phase:DailyRoutinePhase = .none, form:RoleForm? = nil) {
        saveGState()
        defer { restoreGState() }
        let box = CGRect(x:0,y:0,width:sit ? 1024 : 1254,height:sit ? 1280 : 1254)
        translateBy(x:rect.minX,y:rect.minY)
        scaleBy(x:rect.width/box.width,y:rect.height/box.height)
        let alt = sit && useAlt
        let accessory = effectiveAccessory(for:id,resolved:resolved,birthdayRole:birthdayId)
        let isAnimal = accessory == .animal
        let tallFree = accessory == .xmas || accessory == .party || accessory == .birthdayStar || isAnimal
        let custom = !isAnimal && (form ?? defaultMemberForms[id]) != defaultMemberForms[id]
        let baked = !custom && (tallFree || accessory == .cny)
        let suffix = isAnimal ? "animal" : accessory == .birthdayStar ? "bstar" : accessory == .party ? "party" : accessory == .xmas ? "xmas" : accessory == .cny ? "cny" : ""
        let key = (alt ? "sitbaralt" : sit ? "sitbar" : "pet") + (sit ? suffix : "") + String(id)
        let tallBox = CGRect(x:0,y:-146,width:1254,height:1400)
        let bodyBox = !custom && !sit && tallFree ? tallBox : box
        let bodyKey:String
        if custom {
            bodyKey = (alt ? "sitbaraltform" : sit ? "sitbarform" : "petform") + String(id)
        } else {
            bodyKey = !sit && baked ? "pet"+suffix+String(id) : key
        }
        let move = smooth(elapsed/0.105)*(1-smooth((elapsed-0.23)/0.38))
        if custom {
            formPerformance(id,sit,elapsed,move)
        } else if (alt || isAnimal) && elapsed < 0.85 {
            let x: CGFloat = sit ? 512 : 627
            let y: CGFloat = sit ? (id == 2 && !isAnimal ? 650 : 845) : 1080
            if id == 0 {
                translateBy(x:0,y:-14*sin(CGFloat.pi*smooth(elapsed/0.32)))
                turn(angle*0.22,x,y)
            } else if id == 2 {
                let pull = move*direction
                turn(-2*pull,x,y)
                translateBy(x:x,y:0)
                scaleBy(x:1+0.045*pull,y:1)
                translateBy(x:-x,y:0)
            } else {
                let phase = elapsed*10 + CGFloat(id)*1.13
                translateBy(x:0,y:-move*(20+7*cos(2*phase)))
                turn(move*2.8*sin(phase),x,y)
            }
        }
        livingProps(id,sit,alt,false,accessory,weather,phase,front:false)
        saveGState()
        defer {
            restoreGState() // Remove the swinging-leg clip before painting foreground props.
            livingProps(id,sit,alt,false,accessory,weather,phase,front:true)
        }
        if sit && !custom && !isAnimal && abs(legSwing) > 0.004 {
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
            clip(to:CGRect(x:0,y:-220,width:1024,height:1068))
        }
        if custom || alt || isAnimal { sprite(bodyKey,bodyBox) }
        else if id == 0 && elapsed < 0.85 {
            sprite(bodyKey,bodyBox)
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
                mask(prefix+"BellowsClip",excluding:bodyBox); mask(prefix+"RightClip",excluding:bodyBox)
                sprite(bodyKey,bodyBox)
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
            layer { mask(cut,excluding:bodyBox); sprite(bodyKey,bodyBox) }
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
        } else { sprite(bodyKey,bodyBox) }
        if !baked { accessoryArt(id,accessory,sit:sit,alt:alt,custom:custom) }
        expressionArt(id,mood,sit:sit,alt:alt,isAnimal:isAnimal)
        if !isAnimal && blink > 0 && mood != .happy {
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

private typealias Placement = (CGFloat,CGFloat,CGFloat,CGFloat)
private let hats:[Placement] = [(508,128,415,-6),(522,126,425,5),(520,126,410,-4),
                                (585,134,420,-4),(580,126,415,5),(548,122,405,-5)]
private let freeFacesRight:[Bool] = [true,true,true,true,false,true]
private let sleepFacesRight:[Bool] = [true,false,true,true,true,true]
private let xmasSit:[Placement] = [(410,146,570,-16),(522,142,570,11),(456,145,555,-15),
                                   (486,148,585,-14),(482,146,575,-15),(452,142,565,-16)]
private let xmasSitAlt:[Placement] = [(502,142,555,15),(498,146,565,-13),(560,145,535,15),
                                      (546,146,580,14),(540,144,565,14),(564,142,555,16)]
private let xmasFree:[Placement] = [(420,178,795,-17),(419,154,815,-14),(416,173,800,-16),(397,183,835,-15),(841,176,835,11),(442,170,825,-18)]
private let xmasSleep:[Placement] = [(410,146,570,-16),(514,142,550,10),(470,142,535,-15),
                                     (472,144,560,-14),(480,142,550,-15),(444,140,540,-16)]
private let scarfSit:[Placement] = [(448,539,265,-5),(488,531,246,4),(501,529,230,-4),(513,557,215,-3),(535,541,252,-4),(470,513,209,-3)]
private let scarfSitAlt:[Placement] = [(432,548,254,4),(541,534,248,-4),(494,528,230,4),(511,557,215,3),(485,540,252,4),(551,513,209,3)]
private let scarfFree:[Placement] = [(565,701,350,-5),(597,679,338,-5),(584,688,334,-5),(593,727,350,-5),(689,689,356,4),(607,705,346,-6)]
private let scarfSleep:[Placement] = [(450,541,264,-3),(506,578,252,-7),(511,530,229,-3),(536,574,250,-2),(524,545,252,3),(492,543,246,-6)]
private let bstarSleep:[Placement] = [(507,107,578,-5),(395,113,552,-4),(580,108,548,0),(591,112,572,3),(609,130,549,12),(554,110,533,-7)]
private let partySleep:[Placement] = [(386,84,292,-27),(496,97,288,0),(461,85,275,-26),(455,87,293,-24),(495,87,280,-7),(446,91,275,-32)]
private let corrections:[CGFloat] = [-102,48,10,-20,1,14]
private let centers:[CGFloat] = [605,512,600,630,620,625]
private let glint = svg("M0,-38 Q5,-5 30,0 Q5,5 0,38 Q-5,5 -30,0 Q-5,-5 0,-38 Z")
private let anger = svg("M-26,-6 Q-6,-5 -6,-25 M6,-25 Q5,-6 26,-6 M26,6 Q6,5 6,25 M-6,25 Q-5,6 -26,6")
private let surprise = svg("M-13,-50 Q0,-60 13,-50 L6,12 L-6,12 Z")

extension CGContext {
    private func livingProps(_ id:Int,_ sit:Bool,_ alt:Bool,_ asleep:Bool,_ hat:AccessoryMode,
                             _ weather:WeatherMode,_ phase:DailyRoutinePhase,front:Bool) {
        let right = asleep ? sleepFacesRight[id] : !sit ? freeFacesRight[id] :
            (alt ? !defaultFacesRight[id] : defaultFacesRight[id])
        let scale:CGFloat = sit ? 1:1.22
        let edge:CGFloat = sit ? 1024:1254, foot:CGFloat = sit ? 850:1135
        if weather == .cold && (hat == .none || hat == .cny) {
            let earX:[[CGFloat]] = [
                [430,516,479,495,510,485],[478,508,539,532,519,543],
                [575,530,570,596,652,618],[426,516,463,474,486,460]
            ]
            let row = asleep ? 3 : !sit ? 2 : alt ? 1:0
            let size:CGFloat = (id == 3 ? 615:574)*(sit ? 1:1.3)
            let x = earX[row][id], y:CGFloat = asleep ? 20:-18
            let dest = CGRect(x:x-size/2,y:y,width:size,height:size)
            layer {
                if front {
                    clip(to:[CGRect(x:right ? dest.minX:x,y:y,width:size/2,height:size),
                             CGRect(x:dest.minX,y:y,width:size,height:size*0.30)])
                }
                sprite("prop_earmuffs",dest)
            }
        }
        if !front {
            if weather == .rain {
                let cx = right ? edge-124*scale : 124*scale
                layer {
                    turn(right ? -16:16,cx,290*scale)
                    sprite("prop_umbrella",CGRect(x:cx-254*scale,y:-82*scale,width:508*scale,height:508*scale))
                }
            }
            return
        }
        if weather == .hot {
            let w = 236*1.18*scale
            sprite("prop_popsicle",CGRect(x:right ? edge-w*0.78 : -w*0.22,y:foot-w,width:w,height:w))
        }
        if phase == .morning || phase == .night {
            let w = (phase == .morning ? 233:280)*1.18*scale
            sprite(phase == .morning ? "prop_coffee":"prop_lamp",
                   CGRect(x:right ? w*0.08:edge-w*1.08,y:foot-w,width:w,height:w))
        }
    }

    func drawSleep(_ id:Int,_ rect:CGRect,_ accessory:AccessoryMode,
                   weather:WeatherMode = .off,phase:DailyRoutinePhase = .none) {
        layer {
            translateBy(x:rect.minX,y:rect.minY)
            scaleBy(x:rect.width/1024,y:rect.height/1280)
            livingProps(id,true,false,true,accessory,weather,phase,front:false)
            sprite("sleep"+String(id),CGRect(x:0,y:0,width:1024,height:1280))
            accessoryArt(id,accessory,sit:true,alt:false,asleep:true)
            livingProps(id,true,false,true,accessory,weather,phase,front:true)
        }
    }
    private func accessoryArt(_ id:Int,_ mode:AccessoryMode,sit:Bool,alt:Bool,asleep:Bool = false,custom:Bool = false) {
        let image:String, table:[Placement]
        switch mode {
        case .xmas:
            image = "acc_xmas"
            table = asleep ? xmasSleep : !sit ? xmasFree : alt ? xmasSitAlt : xmasSit
        case .cny:
            image = "acc_cny"
            table = asleep ? scarfSleep : !sit ? scarfFree : alt ? scarfSitAlt : scarfSit
        case .birthdayStar:
            guard asleep || custom else { return }
            image = "acc_bstar"
            table = asleep ? bstarSleep : !sit ? xmasFree : alt ? xmasSitAlt : xmasSit
        case .party:
            guard asleep || custom else { return }
            image = "acc_party"
            table = asleep ? partySleep : !sit ? xmasFree : alt ? xmasSitAlt : xmasSit
        default: return
        }
        var (x,y,size,angle) = table[id]
        if !asleep && (mode == .party || mode == .birthdayStar) {
            if mode == .party { size *= 0.51 }
            else {
                x = sit ? (alt ? 1024-bstarSleep[id].0+corrections[id] : bstarSleep[id].0) : centers[id]
                angle *= 0.4
            }
            y *= 0.74
        }
        let facesRight = asleep ? sleepFacesRight[id] : !sit ? freeFacesRight[id] : (alt ? !defaultFacesRight[id] : defaultFacesRight[id])
        layer {
            translateBy(x:x,y:y)
            rotate(by:angle * .pi/180)
            if !facesRight { scaleBy(x:-1,y:1) }
            sprite(image,CGRect(x:-size/2,y:-size/2,width:size,height:size))
        }
    }
    func expressionArt(_ id:Int,_ mood:Emote,sit:Bool,alt:Bool,isAnimal:Bool = false) {
        guard mood != .none else { return }
        let center = !sit ? centers[id] : alt ? 1024-hats[id].0+corrections[id] : hats[id].0
        let eyes = (alt ? sitAltEyeOverlays : sit ? Art.sitEyeOverlays : Art.seatEyeOverlays)[id]
        saveGState()
        defer { restoreGState() }
        setLineCap(.round)
        if !isAnimal {
            for i in 0..<2 {
                let sign:CGFloat = i == 0 ? -1:1
                let fallback:(CGFloat,CGFloat,CGFloat,CGFloat,String) = (center+sign*59,sit ? 360:415,0,0,"#FFDDCE")
                let (x,y,a,b,color) = eyes.isEmpty ? fallback:eyes[i]
                setStrokeColor(ink("#553333").cgColor)
                setLineWidth(7)
                if mood == .happy && !eyes.isEmpty {
                    paint(color)
                    fillEllipse(in:CGRect(x:x-a-3,y:y-b-3,width:2*a+6,height:2*b+6))
                    move(to:CGPoint(x:x-17,y:y+5))
                    addQuadCurve(to:CGPoint(x:x+17,y:y+5),control:CGPoint(x:x,y:y-17))
                    strokePath()
                }
                if mood == .happy || mood == .shy {
                    let cx = x+sign*26
                    setFillColor(ink("#FF8396").withAlphaComponent(0.48).cgColor)
                    fillEllipse(in:CGRect(x:cx-32,y:y+23,width:64,height:30))
                    if mood == .shy {
                        setStrokeColor(ink("#EB6D89").cgColor)
                        setLineWidth(5)
                        for j in -1...1 {
                            let px = cx+CGFloat(j)*13
                            move(to:CGPoint(x:px-5,y:y+47))
                            addLine(to:CGPoint(x:px+5,y:y+29))
                        }
                        strokePath()
                    }
                } else if mood == .pout {
                    move(to:CGPoint(x:x-sign*13,y:y-30))
                    addLine(to:CGPoint(x:x+sign*18,y:y-44))
                    strokePath()
                }
            }
        }
        let offset:CGFloat = sit ? 272:345
        translateBy(x:center+(alt ? -offset:offset),y:sit ? 238:275)
        if isAnimal && mood == .shy {
            paint("#FF8396")
            fillEllipse(in:CGRect(x:-32,y:-15,width:64,height:30))
            return
        }
        if mood == .pout {
            setLineWidth(7)
            setStrokeColor(ink("#DD413A").cgColor)
            addPath(anger)
            strokePath()
        } else if mood != .shy {
            paint(mood == .happy ? "#FFBF26":"#EF4742")
            setStrokeColor(ink("#FFDC76").cgColor)
            setLineWidth(5)
            addPath(mood == .happy ? glint:surprise)
            if mood == .surprised { addEllipse(in:CGRect(x:-10,y:25,width:20,height:20)) }
            drawPath(using:.fillStroke)
        }
    }
    func drawStroll(_ id:Int,_ walk:Stroll,_ time:CGFloat,rect:CGRect,side:CGFloat) {
        let t = time-walk.start
        let scale = side*1.22/Art.heights[id]
        let floorY = rect.minY+rect.height*845/1280+scale*0.018
        saveGState()
        defer { restoreGState() }
        if walk.distance < 0 {
            translateBy(x:2*rect.midX,y:0)
            scaleBy(x:-1,y:1)
        }
        if t < 0.82 || t >= 0.82+walk.duration {
            let q = unit(min(t,walk.duration+1.64-t)/0.82)
            func mix(_ a:[CGFloat],_ b:[CGFloat]) -> CGFloat { a[id]+(b[id]-a[id])*smooth(q) }
            let size = scale*mix(Art.vidScale0,Art.vidScale1)*512/276
            let x = rect.midX+scale*mix(Art.vidShiftX0,Art.vidShiftX1)
            let y = floorY+scale*mix(Art.vidShiftY0,Art.vidShiftY1)
            sprite(String(format:"vid%d_%02d",id,Int((19*q).rounded())),
                   CGRect(x:x-size/2,y:y-size*496/512,width:size,height:size))
        } else {
            layer {
                translateBy(x:rect.midX,y:floorY)
                let h = scale*Art.heights[id]
                sprite(String(format:"wvid%d_%02d",id,Int((t-0.82)*16)%16),
                       CGRect(x:-h*280/720,y:-h*752/720,width:h*560/720,height:h*760/720))
            }
        }
    }
}
