import Foundation

struct Landing {
    let mode:DockMode
    let rect:CGRect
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
    return Landing(mode:mode,rect:CGRect(x:center.x-w/2,y:center.y-h/2,width:w,height:h))
}

func canTrashPath(_ url:URL) -> Bool {
    guard url.isFileURL, ["","localhost"].contains(url.host ?? "") else { return false }
    let fm = FileManager.default
    let home = fm.homeDirectoryForCurrentUser
    let real = url.standardizedFileURL.resolvingSymlinksInPath()
    guard fm.fileExists(atPath:real.path),
          (try? real.resourceValues(forKeys:[.volumeIsLocalKey]).volumeIsLocal) == true else { return false }
    let path = real.path.lowercased()
    guard path != "/private/tmp", path != "/private/var", path != "/private/var/folders",
          !path.hasPrefix("/users/") || real.pathComponents.count > 3,
          real.pathComponents.count > 2 else { return false }
    var roots = ["/","/users","/volumes","/private","/usr","/bin","/sbin","/opt","/cores",
                 home.resolvingSymlinksInPath().path.lowercased()]
    for dir in [FileManager.SearchPathDirectory.desktopDirectory,.documentDirectory] {
        roots += fm.urls(for:dir,in:.userDomainMask).map { $0.resolvingSymlinksInPath().path.lowercased() }
    }
    roots.append(home.appendingPathComponent(".Trash").path.lowercased())
    roots.append(home.appendingPathComponent("Library").path.lowercased())
    let app = Bundle.main.bundleURL.resolvingSymlinksInPath().path.lowercased()
    guard !roots.contains(path), !app.hasPrefix(path+"/") else { return false }
    for root in [app,"/system","/applications","/library","/usr","/bin","/sbin","/private/etc","/private/var/db"] {
        if path == root || path.hasPrefix(root+"/") { return false }
    }
    return true
}
func canTrashBatch(_ urls:[URL]) -> Bool {
    !urls.isEmpty && urls.allSatisfy(canTrashPath)
}
