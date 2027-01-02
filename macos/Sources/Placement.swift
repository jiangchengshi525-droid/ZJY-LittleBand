import Foundation

struct Landing {
    let mode:DockMode
    let rect:CGRect
}
func clamp(_ v:CGFloat,_ lo:CGFloat,_ hi:CGFloat) -> CGFloat {
    lo <= hi ? min(hi,max(lo,v)) : (lo+hi)/2
}

func ensembleOffsets(count:Int, step:CGFloat, availableSpan:CGFloat, spriteSize:CGFloat) -> [CGFloat] {
    guard count > 1 else { return count == 1 ? [0] : [] }
    let gap = min(step, max(0, availableSpan - spriteSize) / CGFloat(count - 1))
    return (0..<count).map { gap * (CGFloat($0) - CGFloat(count - 1) / 2) }
}

func predictSnap(_ p:CGPoint,_ area:CGRect,_ side:CGFloat, force:DockMode? = nil) -> Landing {
    let distances:[(DockMode,CGFloat)] = [(.taskbar,p.y-area.minY),(.peekTop,area.maxY-p.y),
                                        (.peekLeft,p.x-area.minX),(.peekRight,area.maxX-p.x)]
    let nearest = distances.min { $0.1 < $1.1 }!
    let mode = force ?? (nearest.1 < 48 ? nearest.0 : .free)
    let head = side*707/1254
    var w = side, h = side, center = p
    switch mode {
    case .taskbar:
        w = head*1024/495; h = w*1.25
        center.y = area.minY+h*(845.0/1280-0.5)
    case .peekTop:
        w = head*1024/731; h = w*0.75; center.y = area.maxY-h/2
    case .peekLeft,.peekRight:
        w = head*768/(mode == .peekLeft ? 629:615); h = w*4/3
        center.x = mode == .peekLeft ? area.minX+w/2 : area.maxX-w/2
    case .free: break
    }
    if mode != .peekLeft && mode != .peekRight {
        center.x = clamp(center.x,area.minX+w/2,area.maxX-w/2)
    }
    if mode == .peekLeft || mode == .peekRight || mode == .free {
        center.y = clamp(center.y,area.minY+h/2,area.maxY-h/2)
    }
    return Landing(mode:mode,rect:CGRect(x:center.x-w/2,y:center.y-h/2,width:w,height:h))
}

func canTrashPath(_ url:URL) -> Bool {
    guard url.isFileURL, ["","localhost"].contains(url.host ?? "") else { return false }
    let fm = FileManager.default
    let real = url.standardizedFileURL.resolvingSymlinksInPath()
    guard fm.fileExists(atPath:real.path),
          (try? real.resourceValues(forKeys:[.volumeIsLocalKey]).volumeIsLocal) == true else { return false }
    return !isProtectedPath(real)
}

// The caller supplies a standardized, symlink-resolved file URL.
func isProtectedPath(_ real:URL) -> Bool {
    let fm = FileManager.default
    let home = fm.homeDirectoryForCurrentUser
    let path = real.path.lowercased()
    guard path != "/private/tmp", path != "/private/var", path != "/private/var/folders",
          !path.hasPrefix("/users/") || real.pathComponents.count > 3,
          real.pathComponents.count > 2 else { return true }
    var roots = ["/","/users","/volumes","/private","/usr","/bin","/sbin","/opt","/cores",
                 home.resolvingSymlinksInPath().path.lowercased()]
    for dir in [FileManager.SearchPathDirectory.desktopDirectory,.documentDirectory] {
        roots += fm.urls(for:dir,in:.userDomainMask).map { $0.resolvingSymlinksInPath().path.lowercased() }
    }
    let app = Bundle.main.bundleURL.resolvingSymlinksInPath().path.lowercased()
    guard !roots.contains(path), !app.hasPrefix(path+"/") else { return true }
    for root in [home.appendingPathComponent(".Trash").resolvingSymlinksInPath().path.lowercased(),
                 app,"/system","/applications","/library","/usr","/bin","/sbin","/private/etc","/private/var/db"] {
        if path == root || path.hasPrefix(root+"/") { return true }
    }
    let library = home.appendingPathComponent("Library").resolvingSymlinksInPath().path.lowercased()
    if path == library { return true }
    guard path.hasPrefix(library+"/") else { return false }
    let parts = path.dropFirst(library.count+1).split(separator:"/")
    // Keep the cloud container and each provider root protected.
    guard parts.count >= 3 else { return true }
    if parts[0] == "cloudstorage" { return false }
    return parts[0] != "mobile documents" || parts[1] != "com~apple~clouddocs"
}
func canTrashBatch(_ urls:[URL]) -> Bool {
    !urls.isEmpty && urls.allSatisfy(canTrashPath)
}
