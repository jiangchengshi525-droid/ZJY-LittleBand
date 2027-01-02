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
private struct FormControls:View {
    @ObservedObject var app:AppController
    var body:some View {
        VStack(spacing:2) {
            HStack(spacing:2) {
                Button { app.settings.setGlobalForm(.vocal) } label: { cell("全员主唱",90) }
                Button { app.settings.setGlobalForm(.instrument) } label: { cell("全员乐器",90) }
                Button { app.settings.resetDefaultForms() } label: { cell("默认",90) }
            }.background(Color(nsColor:ink("#F6F0FC"))).clipShape(RoundedRectangle(cornerRadius:8))
            HStack(spacing:2) {
                ForEach(app.settings.order,id:\.self) { id in
                    Button { app.settings.toggleMemberForm(id) } label: {
                        cell(names[id] + (app.settings.memberForm[id] == .vocal ? "麦" : instrumentLabels[id]),
                             44,app.settings.isAltForm(id))
                    }
                }
            }
        }.buttonStyle(.plain)
    }
    private func cell(_ text:String,_ width:CGFloat,_ custom:Bool = false) -> some View {
        Text(text).lineLimit(1).frame(width:width,height:24)
            .foregroundColor(custom ? purple : Color(nsColor:ink("#44354F")))
            .background(custom ? Color(nsColor:ink("#E4D6FF")) : Color.clear)
            .clipShape(RoundedRectangle(cornerRadius:8)).contentShape(Rectangle())
    }
}

private struct Controls:View {
    @ObservedObject var app:AppController
    var body:some View {
        VStack(spacing:6) {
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
            if app.settings.memberFacing.contains(where: { $0 != .smart }) {
                // Keep every global choice clickable, including the previous global mode.
                HStack(spacing:2) {
                    ForEach(FacingMode.allCases,id:\.self) { mode in
                        Button { app.setGlobalFacing(mode) } label: {
                            Text(mode.label).frame(maxWidth:.infinity,minHeight:24).contentShape(Rectangle())
                        }
                    }
                }.background(Color(nsColor:ink("#F6F0FC"))).clipShape(RoundedRectangle(cornerRadius:7))
            } else {
                Picker("朝向",selection:Binding(get: { app.settings.facingMode },set: { app.setGlobalFacing($0) })) {
                    ForEach(FacingMode.allCases,id:\.self) { mode in
                        Text(mode.label).lineLimit(1).tag(mode)
                    }
                }.pickerStyle(.segmented).labelsHidden()
            }
            HStack(spacing:2) {
                ForEach(app.settings.order,id:\.self) { id in
                    let custom = app.settings.memberFacing[id] != .smart
                    Button { app.toggleMemberFacing(id) } label: {
                        Text(names[id] + (app.effectiveFacingRight(for:id) ? "→" : "←"))
                            .frame(width:44,height:24)
                            .foregroundColor(custom ? purple : Color(nsColor:ink("#44354F")))
                            .background(custom ? Color(nsColor:ink("#E4D6FF")) : Color.clear)
                            .clipShape(RoundedRectangle(cornerRadius:8))
                            .contentShape(Rectangle())
                    }.buttonStyle(.plain)
                }
            }
            FormControls(app:app)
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
            Picker("配饰",selection:$app.settings.accessoryMode) {
                ForEach(AccessoryMode.allCases,id:\.self) { mode in Text(mode.label).lineLimit(1).minimumScaleFactor(0.85).tag(mode) }
            }.pickerStyle(.segmented).labelsHidden()
            HStack {
                ForEach(Snack.allCases,id:\.self) { snack in
                    Button(snack.rawValue) { app.companion.feed(snack) }
                        .disabled(app.paused || app.relay != nil)
                    Spacer()
                }
                Button("⏰ 提醒我") { app.showReminders() }.selected(true)
            }
            Group {
                UtilityControls(app:app)
                Switches(app:app)
            }
        }
    }
}
private struct UtilityControls:View {
    @ObservedObject var app:AppController
    var body:some View {
        VStack(spacing:6) {
            HStack {
                Text("天气")
                ForEach(0..<5,id:\.self) { i in
                    let mode:WeatherMode? = i == 4 ? nil : WeatherMode.allCases[i]
                    let selected = app.settings.autoWeatherEnabled ? i == 4 : mode == app.settings.manualWeather
                    Button(["无","雨伞","耳罩","冰棍","自动"][i]) { app.living.chooseWeather(mode) }
                        .selected(selected)
                }
            }.help("自动天气每小时向 wttr.in 查询一次，网站会看到你的 IP 地址")
            HStack {
                Button("倒计时") { app.utility.show(.timer) }
                Button("便利贴") { app.utility.show(.note) }
                Button("成就") { app.utility.show(.badges) }
                Button("🎉 下班庆祝") { app.closeTray(); app.living.startCurtain() }
            }
        }
    }
}

private struct Switches:View {
    @ObservedObject var app:AppController
    var body:some View {
        LazyVGrid(columns:[GridItem(.flexible()),GridItem(.flexible())],spacing:6) {
            Toggle("声音",isOn:$app.settings.sound)
            Toggle("听歌律动",isOn:$app.settings.musicReact)
            Toggle("暂停",isOn:$app.paused)
            Toggle("穿透",isOn:$app.pass)
            Toggle("打个瞌睡",isOn:Binding(get:{ app.forceSleep },set:{ _ in app.toggleSleep() }))
            Toggle("任务栏散步",isOn:$app.settings.walkEnabled)
            Toggle("全屏勿扰",isOn:$app.settings.dndAuto)
            Toggle("喝水提醒",isOn:$app.settings.sedentaryEnabled)
            Toggle("识别歌曲",isOn:$app.settings.nowPlayingEnabled)
            Toggle("开机自启",isOn:Binding(get:{ app.autostart },set:{ app.toggleAutostart($0) }))
        }.toggleStyle(.switch).controlSize(.small)
    }
}

struct TrayMenuView:View {
    @ObservedObject var app:AppController
    var body:some View {
        VStack(spacing:7) {
            HStack {
                avatar(app.settings.current,44)
                VStack(alignment:.leading,spacing:3) {
                    Text("小小乐队 · "+names[app.settings.current]+" 值班").font(.headline)
                    if !app.track.isEmpty {
                        Text("♪ "+app.track).font(.caption).foregroundColor(purple).lineLimit(1).help(app.track)
                    }
                }
                Spacer()
                Button("选角") { app.closeTray(); app.choose() }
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
            ScrollView { Controls(app:app).padding(.horizontal,3) }
                .frame(height:min(480,(NSScreen.main?.visibleFrame.height ?? 800)-260))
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
                VStack(spacing:2) {
                    avatar(id,editing ? 47:64)
                    Text(names[id]).bold()
                    Text("♥ Lv.\(affectionLevel(app.settings.affection[id]))").font(.caption).foregroundColor(purple)
                }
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
        VStack(spacing:7) {
            HStack {
                Text(editing ? "调整顺序":"今天谁来唱？").font(.headline)
                Spacer()
                if editing { Button("恢复默认") { app.settings.order = defaultOrder; first = nil } }
                Button(editing ? "完成":"调顺序") { editing.toggle(); first = nil }
            }
            LazyVGrid(columns:Array(repeating:GridItem(.fixed(106)),count:3)) {
                ForEach(0..<6,id:\.self) { i in tile(i) }
            }
            ScrollView { Controls(app:app).padding(.horizontal,4) }
                .frame(height:320)
            Text(editing ? "点击两位互换，或点 ◀ ▶ 调整":"双击换人 · 长按拎起 · 拖文件进废纸篓").font(.caption)
        }.card()
    }
}

struct ReminderView:View {
    @ObservedObject var app:AppController
    @State private var minutes = "15"
    @State private var message = ""
    private var duration:Int { Int(minutes) ?? 0 }
    var body:some View {
        VStack(alignment:.leading,spacing:12) {
            TextField("提醒内容 · 留空则提示时间到了",text:$message)
            HStack {
                ForEach([5,15,30,60],id:\.self) { n in
                    Button("\(n)分") { minutes = String(n) }.selected(duration == n)
                }
                TextField("自定义",text:$minutes).frame(width:60)
                Text("分")
            }
            HStack {
                Text("1–10080 分钟 · 退出应用后清空").font(.caption).foregroundColor(.secondary)
                Spacer()
                Button("添加提醒") {
                    app.reminders.add(message,minutes:duration,wallNow:Date().timeIntervalSinceReferenceDate)
                    message = ""
                }.selected(true).disabled(!(1...10080).contains(duration))
            }
            Divider()
            Text("待提醒").font(.headline)
            ScrollView {
                TimelineView(.periodic(from:.now,by:1)) { _ in
                    VStack {
                        ForEach(app.reminders.items) { item in
                            let left = item.remaining(at:Date().timeIntervalSinceReferenceDate)
                            HStack {
                                Text("\(Int(ceil(left/60)))分").monospacedDigit().foregroundColor(purple)
                                Text(item.text).lineLimit(1).help(item.text)
                                Spacer()
                                Button("取消") { app.reminders.cancel(item.id) }
                            }
                        }
                    }
                }
            }.frame(height:140)
        }.card()
    }
}
