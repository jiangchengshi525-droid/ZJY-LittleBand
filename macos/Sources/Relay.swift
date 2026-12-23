import AppKit

extension CGContext {
    func renderRelayFrame(_ old:Int,_ id:Int,_ t:CGFloat,_ rect:CGRect, pan:CGFloat = 0) {
        saveGState()
        defer { restoreGState() }
        translateBy(x:rect.midX,y:rect.maxY)
        scaleBy(x:rect.width,y:rect.width)
        translateBy(x:-2.2,y:-1.9)
        clip(to:CGRect(x:0,y:0,width:4.4,height:1.94))
        translateBy(x:pan,y:0)
        func travel(_ p:CGFloat) -> CGFloat {
            if p < 0.2 { return p*p/0.32 }
            if p > 0.8 { return 1-(1-p)*(1-p)/0.32 }
            return (p-0.1)/0.8
        }
        func transition(_ r:Int,_ q:CGFloat) {
            func mix(_ a:[CGFloat],_ b:[CGFloat]) -> CGFloat { a[r]+(b[r]-a[r])*smooth(q) }
            let size = mix(Art.vidScale0,Art.vidScale1)*512/276
            let x = 2.2+mix(Art.vidShiftX0,Art.vidShiftX1)-size/2
            let y = 1.9+mix(Art.vidShiftY0,Art.vidShiftY1)-size*496/512
            sprite(String(format:"vid%d_%02d",r,Int((19*q).rounded())),CGRect(x:x,y:y,width:size,height:size))
        }
        func walk(_ r:Int,_ x:CGFloat,_ phase:CGFloat,_ amount:CGFloat,_ lean:CGFloat) {
            let h = Art.heights[r]
            let scale:CGFloat = r == 3 ? 1 : 0.88+0.12*smooth(abs(2*amount-1))
            if r != 3 && amount < 0.5 {
                let key = "stand\(r)", image = AssetLibrary.shared[key]
                let width = h*CGFloat(image.width)/CGFloat(image.height)*scale
                sprite(key,CGRect(x:x-width/2,y:1.9-h,width:width,height:h))
                return
            }
            saveGState()
            defer { restoreGState() }
            turn(lean*0.65,x,1.9)
            let w = h*560/720*scale
            sprite(String(format:"wvid%d_%02d",r,Int(phase*8)%16),
                   CGRect(x:x-w/2,y:1.9-h*752/720,width:w,height:h*760/720))
        }
        if t < 2.22 {
            layer {
                let nod = sin(CGFloat.pi*smooth((t-1.54)/0.34))
                let turned = smooth((t-1.2)/0.26)*(1-smooth((t-1.94)/0.28))
                turn(-2.6*turned-3.6*nod,2.2,1.9)
                sprite((t >= 1.34 && t < 2.08 ? "look":"pet")+String(old),
                       CGRect(x:1.7,y:0.9+0.01*nod,width:1,height:1))
            }
        } else if t < 3.04 { transition(old,(t-2.22)/0.82) }
        else if t < 4.2 {
            let p = unit((t-3.04)/1.16)
            walk(old,2.2+3.65*travel(p),5*p,p/0.1,3.6*sin(p*CGFloat.pi))
        }
        if t >= 4.14 { transition(id,unit(1-(t-4.14)/0.86)); return }
        let enter = unit(t/0.88), advance = unit((t-3.44)/0.7)
        let h = Art.touchHeight[id], hip = Art.hip[id]
        let dx = (Art.tipX[id]-hip)*h, dy = (Art.tipY[id]-0.7)*h
        let theta = asin((Art.shoulderY[old]-1+0.3*h-0.018)/hypot(dx,dy))-atan2(dy,dx)
        let wait = 1.666+Art.shoulderX[old]-dx*cos(theta)+dy*sin(theta)
        let x = wait-(wait+0.7)*(1-travel(enter))+(2.2-wait)*travel(advance)
        let bend = smooth((t-0.78)/0.34)*(1-smooth((t-1.44)/0.38))
        if bend <= 0.26 {
            walk(id,x,4*enter+2*advance,(4.14-t)/0.14,theta*180/CGFloat.pi*bend)
            return
        }
        let u = smooth((bend-0.26)/0.74)
        let tap = sin(unit((t-0.96)/0.64)*2*CGFloat.pi)
        let miss = 1-tap*tap
        let size = h+(Art.heights[id]-h)*(1-u)
        let body = CGRect(x:x-hip*size,y:1.9-size,width:size,height:size)
        layer {
            clip(to:CGRect(x:body.minX,y:1.845-0.3*size,width:size,height:0.31*size+0.055))
            sprite("walk\(id)",body)
        }
        translateBy(x:0,y:0.018*u)
        turn(theta*180/CGFloat.pi*bend-miss*2*u,x,1.9-(0.32-0.02*u)*size)
        translateBy(x:body.minX,y:body.minY); scaleBy(x:size/1254,y:size/1254)
        let sleeve = "reachSleeves\(id)", box = CGRect(x:0,y:0,width:1254,height:1254)
        let ex = Art.elbowX[id]*1254, ey = Art.elbowY[id]*1254
        layer {
            clip(to:CGRect(x:0,y:0,width:1254,height:892))
            mask(sleeve,excluding:box); sprite("walk\(id)",box)
        }
        layer {
            addEllipse(in:CGRect(x:ex-84,y:ey-64,width:168,height:164)); clip()
            sprite("walk\(id)",box)
        }
        turn((1-smooth((bend-0.24)/0.72))*58-miss*4.5*bend,ex,ey)
        mask(sleeve); sprite("walk\(id)",box)
    }
}
