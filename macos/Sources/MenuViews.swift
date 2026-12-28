import SwiftUI
import AppKit

private let purple = Color(nsColor:ink("#7644BF"))
private extension View {
    func card() -> some View {
        padding(15).frame(width:378).background(Color(nsColor:ink("#FFFDFC")))
            .clipShape(RoundedRectangle(cornerRadius:20))
            .overlay(RoundedRectangle(cornerRadius:20).stroke(Color(nsColor:ink("#D9CCE5"))))
            .preferredColorScheme(.light).tint(purple).buttonStyle(.borderless).fixedSize()
    }
    func selected(_ on:Bool) -> some View {
        padding(6).background(on ? Color(nsColor:ink("#E4D6FF")):Color.clear)
            .clipShape(RoundedRectangle(cornerRadius:10)).foregroundColor(purple)
    }
}
private func avatar(_ id:Int,_ size:CGFloat) -> some View {
    Image(decorative:AssetLibrary.shared["pet\(id)"],scale:1)
        .resizable().scaledToFit().frame(width:size,height:size)
        .background(Color(nsColor:ink(tones[id]))).clipShape(RoundedRectangle(cornerRadius:13))
}
private struct Controls:View {
    @ObservedObject var app:AppController
    var body:some View {
        VStack(spacing:10) {
            HStack {
                ForEach([DockMode.taskbar,.peekTop,.peekLeft,.peekRight],id:\.self) { mode in
                    Button(mode == .taskbar ? "坐底栏":mode.label) { app.align(mode) }
                        .selected(app.settings.dockMode == mode)
                }
            }
            HStack {
                ForEach([1,2,3,6],id:\.self) { n in
                    Button(n == 1 ? "单人":n == 6 ? "全员 6 人":"\(n) 人") { app.align(.taskbar,n) }
                        .selected(app.settings.ensembleCount == n)
                }
            }
            HStack {
                Button("－") { app.resize(-10) }
                Text("尺寸 \(Int(app.settings.side))").monospacedDigit()
                Button("＋") { app.resize(10) }
                Spacer()
                Button("排排坐整齐") { app.align() }.selected(true)
            }
            Picker("朝向",selection:$app.settings.facingMode) {
                ForEach(FacingMode.allCases,id:\.self) { mode in
                    Text(mode.label).tag(mode)
                }
            }.pickerStyle(.segmented).labelsHidden()
            HStack {
                if app.pomoState == .off {
                    Button("🍅 专注 25分钟") { app.startPomoFocus() }
                    Spacer()
                    Button("☕ 小休 5分") { app.startPomoBreak() }
                } else {
                    TimelineView(.periodic(from:.now,by:1)) { _ in
                        let title = app.pomoState == .focus ? "🍅 专注 " : "☕ 小休 "
                        Text(title + app.pomoRemainingText(now:ProcessInfo.processInfo.systemUptime))
                            .monospacedDigit()
                    }
                    Spacer()
                    Button("停止") { app.stopPomo() }
                }
            }.selected(true)
            Divider()
            HStack {
                Toggle("听歌跟着演",isOn:$app.settings.musicReact)
                Spacer()
                Toggle("全屏自动勿扰",isOn:$app.settings.dndAuto)
            }.toggleStyle(.switch).controlSize(.small)
            HStack {
                Toggle("声音",isOn:$app.settings.sound)
                Toggle("暂停",isOn:$app.paused)
                Toggle("穿透",isOn:$app.pass)
            }.toggleStyle(.switch).controlSize(.small)
            HStack {
                Toggle("开机自启",isOn:Binding(get:{ app.autostart },set:{ app.toggleAutostart($0) }))
                    .toggleStyle(.switch).controlSize(.small)
                Spacer()
                Button(app.forceSleep ? "☀ 叫醒大家" : "💤 打个瞌睡") { app.toggleSleep() }.selected(app.forceSleep)
            }
        }
    }
}
struct TrayMenuView:View {
    @ObservedObject var app:AppController
    var body:some View {
        VStack(spacing:12) {
            HStack {
                avatar(app.settings.current,44)
                Text("小小乐队 · "+names[app.settings.current]+" 值班").font(.headline)
                Spacer()
                Button("选角") { app.choose() }
            }
            HStack {
                ForEach(app.settings.order,id:\.self) { id in
                    Button { app.pick(id) } label: { avatar(id,49) }.help(names[id])
                }
            }
            HStack {
                Button("下一位 →") { app.next() }
                Spacer()
                Button("随机接唱") { app.next(true) }
            }.selected(true)
            Controls(app:app)
            if app.permission { Text("✓ 键盘联动已授权").foregroundColor(.green) }
            else {
                Button("全局键盘联动需要权限 · 打开输入监控 ↗") {
                    NSWorkspace.shared.open(URL(string:"x-apple.systempreferences:com.apple.preference.security?Privacy_ListenEvent")!)
                }.selected(true)
            }
            HStack {
                Button("打开废纸篓") {
                    NSWorkspace.shared.open(FileManager.default.homeDirectoryForCurrentUser.appendingPathComponent(".Trash"))
                }
                Spacer()
                Button("退出小小乐队") { NSApp.terminate(nil) }
            }
        }.card()
    }
}
struct ChooserView:View {
    @ObservedObject var app:AppController
    @State private var editing = false
    @State private var first:Int?
    private func swap(_ i:Int,_ j:Int) {
        guard (0..<6).contains(j) else { return }
        var order = app.settings.order
        order.swapAt(i,j); first = nil; app.settings.order = order
    }
    private func tile(_ i:Int) -> some View {
        let id = app.settings.order[i]
        return VStack {
            Button {
                if !editing { app.pick(id) }
                else if let a = first { swap(a,i) }
                else { first = i }
            } label: {
                VStack { avatar(id,68); Text(names[id]).bold() }
            }
            if editing {
                HStack {
                    Button("◀") { swap(i,i-1) }.disabled(i == 0)
                    Button("▶") { swap(i,i+1) }.disabled(i == 5)
                }
            }
        }.frame(width:104,height:122).background(Color(nsColor:ink(tones[id])))
            .clipShape(RoundedRectangle(cornerRadius:17))
            .overlay(RoundedRectangle(cornerRadius:17).stroke((editing ? first == i:app.settings.current == id) ? purple:.clear,lineWidth:2))
    }
    var body:some View {
        VStack(spacing:12) {
            HStack {
                Text(editing ? "调整顺序":"今天谁来唱？").font(.headline)
                Spacer()
                if editing { Button("恢复默认") { app.settings.order = defaultOrder; first = nil } }
                Button(editing ? "完成":"调顺序") { editing.toggle(); first = nil }
            }
            LazyVGrid(columns:Array(repeating:GridItem(.fixed(106)),count:3)) {
                ForEach(0..<6,id:\.self) { i in tile(i) }
            }
            Controls(app:app)
            Text(editing ? "点击两位互换，或点 ◀ ▶ 调整":"双击换人 · 长按拎起 · 拖文件进废纸篓").font(.caption)
        }.card()
    }
}
