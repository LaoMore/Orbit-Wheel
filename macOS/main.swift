import Cocoa
import ImageIO
import SwiftUI
import ServiceManagement
import UniformTypeIdentifiers

let directions = ["上","右上","右","右下","下","左下","左","左上"]
struct AppFolder: Codable {
    var title = "应用夹"
    var symbol = "folder.fill"
    var picture: Data?
    var apps = Array(repeating:"",count:5)
    var rgb:[Double]?
    var color:Color {
        guard let c = rgb, c.count == 3 else {return .cyan}
        return Color(.sRGB,red:c[0],green:c[1],blue:c[2],opacity:1)
    }
}
extension Config {
    func members(_ key:Int) -> [Int] {
        guard let f = folders?[key] else {return []}
        return f.apps.indices.filter{!f.apps[$0].isEmpty}
    }
    mutating func migrate() {
        for key in 0..<8 {
            guard var f = folders?[key], f.apps.count == 8 else {continue}
            let extras = Array(f.apps.dropFirst(5))
            f.apps = Array(f.apps.prefix(5))
            for item in extras where !item.isEmpty {
                if let free = f.apps.firstIndex(of:"") {f.apps[free] = item}
                else {recovered = (recovered ?? []) + [item]}
            }
            folders?[key] = f
        }
    }
    func path(_ index:Int, in parent:Int?) -> String {
        if let p = parent {return (0..<5).contains(index) ? (folders?[p]?.apps[index] ?? "") : ""}
        return paths[index]
    }
    mutating func assign(_ path:String, at index:Int, in parent:Int?) {
        if let p = parent {folders?[p]?.apps[index] = path}
        else if folders?[index] == nil {paths[index] = path}
    }
    mutating func createFolder(_ i:Int) {
        guard folders?[i] == nil else {return}
        var group = AppFolder()
        group.apps[0] = paths[i]
        paths[i] = ""
        if folders == nil {folders = [:]}
        folders?[i] = group
    }
    mutating func swap(_ i:Int,_ j:Int,in parent:Int?) {
        if let p = parent {folders?[p]?.apps.swapAt(i,j);return}
        paths.swapAt(i,j)
        let left = folders?[i], right = folders?[j]
        folders?[i] = right
        folders?[j] = left
    }
    // Preserve the previous release's eight-cell JSON layout for rollback.
    var onDisk:Config {
        var copy = self
        for i in 0..<8 where folders?[i]?.apps.count == 5 {
            copy.folders?[i]?.apps.append(contentsOf:["","",""])
        }
        return copy
    }
    var validFolders:Bool {
        guard paths.count == 8 else {return false}
        for (i,f) in folders ?? [:] {
            guard paths.indices.contains(i), paths[i].isEmpty, f.apps.count == 5 else {return false}
        }
        return true
    }
}
struct Config: Codable {
    var folders:[Int:AppFolder]?
    var recovered:[String]?
    var wheelScale:Double?
    var delay = 280.0
    var radius: Double?
    var zoom: Bool?
    var extra: Int?
    var tolerance: Double?
    var paths = ["Safari","Notes","Calendar","Music","Utilities/Terminal","Calculator","Preview","System Settings"].map {
        $0 == "Safari" ? "/Applications/Safari.app" : "/System/Applications/\($0).app"
    }
}
let file = FileManager.default.homeDirectoryForCurrentUser
    .appendingPathComponent("Library/Application Support/Orbit/config.json")
final class Model: ObservableObject {
    @Published var config = Config() { didSet { save() } }
    @Published var parent:Int?
    @Published var lastFolder = 0
    @Published var fanHeading = 0.0
    @Published var displayScale = 1.0
    @Published var expanded = false
    @Published var selected = -1
    @Published var quitSlot = -1
    @Published var quitHot = false
    @Published var paused = false
    @Published var active = false
    @Published var error = ""
    @Published var testing = false
    @Published var report = "尚未检测。标准右键始终可用，其他按键需手动绑定。"
    @Published var candidate: Int?
    var timeout: Timer?
    func stopTest() {
        timeout?.invalidate()
        timeout = nil
        if testing {report = "检测已停止。"}
        testing = false
    }
    func arm() {
        stopTest()
        candidate = nil
        testing = true
        report = "请在 10 秒内按下右键、中键或侧键。"
        let t = Timer(fire:Date(timeIntervalSinceNow:10),interval:0,repeats:false) { [weak self] _ in
            self?.stopTest()
            self?.report = "未收到右键或其他按钮事件。请检查辅助功能权限和鼠标按键映射。"
        }
        timeout = t
        RunLoop.main.add(t,forMode:.common)
    }
    var icons = [String:NSImage]()
    init() {
        if FileManager.default.fileExists(atPath:file.path) {
            do {
                var c = try JSONDecoder().decode(Config.self,from:Data(contentsOf:file))
                c.migrate()
                guard (0.60...1.50).contains(c.wheelScale ?? 1), (2...31).contains(c.extra ?? 2), (4...100).contains(c.tolerance ?? 16), (20...64).contains(c.radius ?? 40), c.validFolders, (80...800).contains(c.delay) else {throw CocoaError(.fileReadCorruptFile)}
                config = c
            } catch { self.error = "配置读取失败，暂用默认值。修改前请备份 config.json。" }
        }
    }
    func save() {
        do {
            try FileManager.default.createDirectory(at:file.deletingLastPathComponent(),withIntermediateDirectories:true)
            let encoder = JSONEncoder()
            encoder.outputFormatting = [.prettyPrinted,.withoutEscapingSlashes]
            try encoder.encode(config.onDisk).write(to:file,options:.atomic)
            error = ""
        } catch {self.error = error.localizedDescription}
    }
    private let pictures = NSCache<NSData,NSImage>()
    func picture(_ data:Data?) -> NSImage? {
        guard let data = data else {return nil}
        if let cached = pictures.object(forKey:data as NSData) {return cached}
        guard let image = NSImage(data:data) else {return nil}
        pictures.setObject(image,forKey:data as NSData)
        return image
    }
    func importPicture(_ i:Int) {
        let dialog = NSOpenPanel()
        dialog.allowedContentTypes = [.image]
        dialog.prompt = "用作应用夹图标"
        guard dialog.runModal() == .OK, let url = dialog.url else {return}
        let options:[CFString:Any] = [kCGImageSourceCreateThumbnailFromImageAlways:true,
            kCGImageSourceCreateThumbnailWithTransform:true,kCGImageSourceThumbnailMaxPixelSize:192]
        guard let source = CGImageSourceCreateWithURL(url as CFURL,nil),
              let thumb = CGImageSourceCreateThumbnailAtIndex(source,0,options as CFDictionary),
              let png = NSBitmapImageRep(cgImage:thumb).representation(using:.png,properties:[:])
        else {error = "无法读取图片，请换用 PNG 或 JPEG。";return}
        config.folders?[i]?.picture = png
    }
    func name(_ i:Int,in parent:Int?) -> String {
        if parent == nil, let f = config.folders?[i] {return f.title.isEmpty ? "应用夹" : f.title}
        let p = config.path(i,in:parent)
        if p.isEmpty { return "空位" }
        if !FileManager.default.fileExists(atPath:p) { return "应用已移走" }
        return (FileManager.default.displayName(atPath:p) as NSString).deletingPathExtension
    }
    func icon(_ i:Int,in parent:Int?) -> NSImage {
        let p = config.path(i,in:parent)
        if let image = icons[p] { return image }
        let image = NSWorkspace.shared.icon(forFile:p)
        icons[p] = image
        return image
    }
    func uninstall() {
        let bundle = Bundle.main
        let expected = FileManager.default.homeDirectoryForCurrentUser.appendingPathComponent("Applications/Orbit Wheel.app")
        let tool = expected.appendingPathComponent("Contents/Helpers/OrbitUninstall")
        guard bundle.bundleIdentifier == "local.laomo.OrbitWheel",
              bundle.bundleURL.path == expected.path,
              FileManager.default.isExecutableFile(atPath:tool.path) else {
            error = "未找到标准安装位置中的卸载工具，请从 ~/Applications/Orbit Wheel.app 打开。"
            return
        }
        let service = SMAppService.mainApp
        let enabled = service.status == .enabled
        var unregistered = false
        do {
            if enabled || service.status == .requiresApproval {
                try service.unregister()
                unregistered = true
            }
            let task = Process()
            task.executableURL = tool
            task.arguments = ["--after-exit",String(ProcessInfo.processInfo.processIdentifier)]
            task.currentDirectoryURL = FileManager.default.homeDirectoryForCurrentUser
            try task.run()
            NSApp.terminate(nil)
        } catch {
            if enabled && unregistered {try? service.register()}
            self.error = "卸载未启动，请检查登录项。"+error.localizedDescription
        }
    }
    func choose(_ i:Int,in parent:Int?) {
        let picker = NSOpenPanel()
        picker.directoryURL = URL(fileURLWithPath:"/Applications")
        picker.allowedContentTypes = [.applicationBundle]
        picker.prompt = "设为「\(parent == nil ? directions[i] : String(i+1))」"
        if picker.runModal() == .OK, let url = picker.url {config.assign(url.path,at:i,in:parent)}
    }
}
struct SlotSurface: View {
    let active: Bool
    var body: some View {
        Circle().fill(Color(red:0.075,green:0.10,blue:0.15).opacity(0.80))
            .overlay(Circle().fill(Color.cyan.opacity(active ? 0.32 : 0)))
            .overlay(Circle().strokeBorder(active ? Color.cyan : Color.white.opacity(0.30),lineWidth:active ? 2 : 1))
            .shadow(color:Color.black.opacity(0.25),radius:4,y:2)
            .animation(OrbitMotion.selection,value:active)
    }
}
enum OrbitMotion {
    static let opening = 0.10
    static let closing = 0.10
    static let detail = 0.080
    static let selection = Animation.easeInOut(duration:detail)

}
struct QuitBubble: View {
    let angle: Double
    let outer: Double
    let visible: Bool
    let hot: Bool
    var body: some View {
        let distance: Double = visible ? outer : outer-23
        return ZStack {
            Circle().fill(Color(red:0.50,green:0.07,blue:0.10).opacity(0.95))
            Circle().fill(Color.red).opacity(hot ? 1 : 0)
            Circle().strokeBorder(Color.white.opacity(hot ? 0.95 : 0.48),lineWidth:1.5)
            Image(systemName:"xmark").font(.system(size:14,weight:.bold)).foregroundColor(.white)
        }
        .frame(width:36,height:36)
        .shadow(color:.black.opacity(0.3),radius:3,y:2)
        .animation(OrbitMotion.selection,value:hot)
        .scaleEffect(visible ? 1.0 : 0.48)
        .offset(x:distance*sin(angle),y: -distance*cos(angle))
        .opacity(visible ? 1 : 0)
        .animation(visible ? Animation.easeOut(duration:OrbitMotion.detail)
                           : Animation.easeIn(duration:OrbitMotion.detail),value:visible)
        .accessibilityLabel(Text("退出应用"))
        .accessibilityHidden(!visible)
    }
}
struct SlotIcon: View {
    @ObservedObject var m:Model
    let index:Int
    let parent:Int?
    var editing = false
    var body: some View {
        if parent == nil, let folder = m.config.folders?[index] {
            ZStack {
                if let pic = m.picture(folder.picture) {
                    Image(nsImage:pic).resizable().scaledToFill().colorMultiply(folder.rgb == nil ? .white : folder.color).frame(width:40,height:40)
                        .clipShape(RoundedRectangle(cornerRadius:10))
                } else {
                    Image(systemName:folder.symbol).font(.system(size:27,weight:.medium))
                        .foregroundColor(folder.color).frame(width:40,height:40)
                }
            }.accessibilityLabel(Text(folder.title))
        } else if m.config.path(index,in:parent).isEmpty {
            Image(systemName:editing ? "plus" : "minus").foregroundColor(.white.opacity(0.72))
        } else {
            Image(nsImage:m.icon(index,in:parent)).resizable().frame(width:48,height:48)
        }
    }
}
struct FanBand:Shape {
    var heading:Double
    var spread:Double
    // Translate the middle of the band along a straight line, without spinning across north.
    var midpoint:CGPoint? = nil
    var animatableData:AnimatablePair<AnimatablePair<Double,Double>,AnimatablePair<Double,Double>> {
        get {
            let x = midpoint.map {Double($0.x)} ?? 196*sin(heading)
            let y = midpoint.map {Double($0.y)} ?? -196*cos(heading)
            return AnimatablePair(AnimatablePair(x,y),AnimatablePair(heading,spread))
        }
        set {
            midpoint = CGPoint(x:newValue.first.first,y:newValue.first.second)
            heading = newValue.second.first
            spread = newValue.second.second
        }
    }
    func path(in rect:CGRect) -> Path {
        var p = Path()
        let deltaX = (midpoint?.x ?? CGFloat(196*sin(heading))) - CGFloat(196*sin(heading))
        let deltaY = (midpoint?.y ?? CGFloat(-196*cos(heading))) + CGFloat(196*cos(heading))
        p.addArc(center:CGPoint(x:rect.midX+deltaX,y:rect.midY+deltaY),radius:196,
                 startAngle:.radians(heading - .pi/2 - spread),
                 endAngle:.radians(heading - .pi/2 + spread),clockwise:false)
        return p.strokedPath(StrokeStyle(lineWidth:72,lineCap:.round))
    }
}
struct FolderFan:View {
    @ObservedObject var m:Model
    let key:Int
    let slots:[Int]
    let shown:Bool
    var body:some View {
        let heading = m.fanHeading
        let spread = max(0.015,Double(slots.count-1) * .pi / 16)
        let band = FanBand(heading:heading,spread:spread)
        return ZStack {
            band.fill(Color(red:0.055,green:0.078,blue:0.12).opacity(0.52))
                .overlay(band.stroke(Color.white.opacity(0.14),lineWidth:1))
                .shadow(color:.black.opacity(0.12),radius:6,y:3)
            ForEach(slots.indices,id: \.self) { rank in
                let i = slots[rank]
                let a = fanAngle(Int32(key),Int32(rank),Int32(slots.count))
                let active = shown && m.selected == i
                ZStack {
                    SlotSurface(active:active)
                    SlotIcon(m:m,index:i,parent:key)
                }.frame(width:60,height:60)
                    .scaleEffect(active && (m.config.zoom ?? true) ? 1.18 : 1)
                    .animation(OrbitMotion.selection,value:active)
                    .offset(x:196*sin(a),y: -196*cos(a))
                QuitBubble(angle:a,outer:258,visible:shown && m.quitSlot == i,hot:m.quitHot && m.quitSlot == i)
            }
        }.frame(width:600,height:600)
            .scaleEffect(shown ? 1.0 : 0.0,
                         anchor:UnitPoint(x:0.5+104*sin(heading)/600,y:0.5-104*cos(heading)/600))
            .animation(.easeInOut(duration:0.10),value:shown)
    }
}
struct Wheel:View {
    @ObservedObject var m:Model
    var body:some View {
        let key = m.lastFolder
        let slots = m.config.members(key)
        return ZStack {
            FolderFan(m:m,key:key,slots:slots,shown:m.expanded && m.parent == key && !slots.isEmpty)
            WheelLayer(m:m,parent:nil,isOpen:m.expanded)
        }.scaleEffect(m.displayScale).frame(width:860,height:860).environment(\.colorScheme,.dark)
    }
}
struct WheelLayer: View {
    @ObservedObject var m: Model
    let parent:Int?
    let isOpen:Bool
    var preview = false
    var body: some View {
        ZStack {
            ForEach(0..<8,id: \.self) { i in
                let a = Double(i) * .pi / 4
                let on = !preview && isOpen && (m.parent ?? m.selected) == i
                let distance: Double = isOpen ? 104 : 0
                ZStack {
                    SlotSurface(active:on)
                    SlotIcon(m:m,index:i,parent:parent)
                }.frame(width:60,height:60).scaleEffect(on && (m.config.zoom ?? true) ? 1.18 : 1)
                    .animation(OrbitMotion.selection,value:on)
                    .scaleEffect(isOpen ? 1.0 : 0.18)
                    .offset(x:distance*sin(a),y: -distance*cos(a))
                    .opacity(isOpen ? 1 : 0)
                    .animation(isOpen ? Animation.easeOut(duration:OrbitMotion.opening)
                                          : Animation.easeIn(duration:OrbitMotion.closing),value:isOpen)
            }
            // Stable per-direction views allow an interrupted fade to reverse in place.
            ForEach(0..<8,id: \.self) { i in
                let visible = !preview && isOpen && m.parent == nil && m.quitSlot == i
                QuitBubble(angle:Double(i) * .pi / 4,outer:166,visible:visible,hot:visible && m.quitHot)
            }
        }.frame(width:384,height:384).environment(\.colorScheme,.dark)
    }
}
private let folderSymbols = """
folder.fill folder.badge.gearshape archivebox.fill tray.full.fill square.grid.2x2.fill square.stack.3d.up.fill
star.fill heart.fill bolt.fill flame.fill sparkles crown.fill
music.note headphones speaker.wave.3.fill waveform guitar.fill pianokeys
mic.fill play.circle.fill film.fill video.fill camera.fill photo.fill
paintbrush.fill paintpalette.fill pencil.tip eyedropper.full scissors wand.and.stars
hammer.fill wrench.fill gearshape.fill terminal.fill chevron.left.forwardslash.chevron.right cpu.fill
desktopcomputer laptopcomputer iphone ipad applewatch printer.fill
keyboard computermouse.fill memorychip externaldrive.fill internaldrive.fill opticaldisc
book.fill books.vertical.fill graduationcap.fill studentdesk brain lightbulb.fill
doc.fill doc.text.fill list.bullet clipboard.fill calendar clock.fill
chart.bar.fill chart.pie.fill function sum percent number
globe network wifi cloud.fill paperplane.fill envelope.fill
message.fill bubble.left.and.bubble.right.fill phone.fill person.fill person.2.fill bell.fill
gamecontroller.fill puzzlepiece.fill dice.fill trophy.fill flag.fill sportscourt.fill
leaf.fill sun.max.fill moon.stars.fill snowflake drop.fill mountain.2.fill
house.fill building.2.fill briefcase.fill cart.fill bag.fill gift.fill
map.fill location.fill car.fill airplane tram.fill bicycle
lock.fill key.fill shield.fill eye.fill magnifyingglass safari.fill
""".split(whereSeparator:{$0.isWhitespace}).map { String($0) }.filter {
    NSImage(systemSymbolName:$0,accessibilityDescription:nil) != nil
}
struct SymbolGrid:View {
    @ObservedObject var m:Model
    let key:Int
    @Environment(\.dismiss) private var dismiss
    @State private var query = ""
    var body:some View {
        VStack(spacing:14) {
            HStack {
                Text("应用夹图标").font(.title2.bold())
                Spacer()
                Button("完成"){dismiss()}.keyboardShortcut(.defaultAction)
            }
            TextField("搜索英文名称，或输入完整 SF Symbol 名称",text:$query)
            ScrollView {
                LazyVGrid(columns:Array(repeating:GridItem(.flexible()),count:8),spacing:8) {
                    ForEach(matches,id:\.self) { name in
                        Button {
                            guard var f = m.config.folders?[key] else {return}
                            f.picture = nil
                            f.symbol = name
                            m.config.folders?[key] = f
                            dismiss()
                        } label:{
                            Image(systemName:name).font(.system(size:20))
                                .foregroundColor(m.config.folders?[key]?.color ?? .cyan)
                                .frame(width:46,height:44)
                                .background(Color(white:0.15),in:RoundedRectangle(cornerRadius:9))
                        }.buttonStyle(.plain).help(name).accessibilityLabel(Text(name))
                    }
                }
                if matches.isEmpty {Text("未找到此系统支持的符号").foregroundColor(.secondary)}
            }
        }.padding(20).frame(width:520,height:410)
    }
    private var matches:[String] {
        let term = query.trimmingCharacters(in:.whitespacesAndNewlines).lowercased()
        if term.isEmpty {return folderSymbols}
        var list = folderSymbols.filter{$0.contains(term) && $0 != term}
        if NSImage(systemSymbolName:term,accessibilityDescription:nil) != nil {list.insert(term,at:0)}
        return list
    }
}
struct SettingsView: View {
    @ObservedObject var m: Model
    @State private var slot = 0
    @State private var page = 0
    @State private var confirmRemoval = false
    @State private var confirmReset = false
    @State private var login = SMAppService.mainApp.status == .enabled
    var body: some View {
        VStack(spacing:16) {
            HStack(spacing:10) {
                Image(nsImage:NSApplication.shared.applicationIconImage).resizable().frame(width:38,height:38)
                Text("Orbit Wheel").font(.title.bold())
                Text("1.0.0").font(.caption).foregroundColor(.secondary)
                Spacer()
                Circle().fill(m.active ? Color.green : Color.orange).frame(width:8,height:8)
                Text(m.paused ? "已暂停" : (m.active ? "右键轮盘已启用" : "未启用"))
                if !m.active && !m.paused {Button("打开辅助功能设置"){permission()}}
            }
            Picker("设置",selection:$page) {
                Text("应用布局").tag(0)
                Text("通用设置").tag(1)
                Text("鼠标检测").tag(2)
                Text("轮盘大小").tag(3)
            }.labelsHidden().pickerStyle(.segmented).frame(width:440)
            Group {
                if page == 0 {editor} else if page == 1 {preferences} else if page == 2 {mouse} else {sizePanel}
            }.frame(width:640,height:420)
            Divider()
            HStack {
                if m.error.isEmpty {
                    Label("更改自动保存",systemImage:"checkmark.circle").foregroundColor(.secondary)
                } else { Text(m.error).foregroundColor(.orange).lineLimit(2).help(m.error) }
                Spacer()
                Button("恢复默认…"){confirmReset = true}
                    .alert("恢复默认应用和手势设置？",isPresented:$confirmReset) {
                        Button("取消",role:.cancel){}
                        Button("恢复",role:.destructive){editing = nil; m.config = Config(); slot = 0}
                    } message:{Text("将清除所有应用夹并恢复默认应用。登录启动选项保持不变。")}
            }.frame(height:34)
        }.padding(24).frame(width:688)
        .onReceive(NotificationCenter.default.publisher(for:NSApplication.didBecomeActiveNotification)) { _ in
            login = SMAppService.mainApp.status == .enabled
        }
    }
    @State private var editing:Int?
    @State private var deleting = false
    @State private var picking = false
    private func position(_ i:Int) -> String {
        editing == nil ? directions[i] : "夹内位置 \(i+1)"
    }
    private var editor: some View {
        HStack(spacing:22) {
            ZStack {
                if editing != nil {
                    FanBand(heading:0,spread:Double.pi/4)
                        .fill(Color.secondary.opacity(0.14)).frame(width:480,height:480).scaleEffect(0.625)
                }
                ForEach(0..<(editing == nil ? 8 : 5),id: \.self) { i in
                    let angle = editing == nil ? Double(i) * .pi / 4 : fanAngle(0,Int32(i),5)
                    let r:Double = editing == nil ? 115 : 122.5
                    Button {slot = i} label:{
                        ZStack {
                            SlotSurface(active:i == slot)
                            SlotIcon(m:m,index:i,parent:editing,editing:true)
                        }.frame(width:66,height:66).contentShape(Circle())
                    }.buttonStyle(.plain).scaleEffect(editing == nil ? 1 : 0.68).offset(x:r*sin(angle),y: -r*cos(angle))
                        .help(position(i)+" · "+m.name(i,in:editing))
                }
                if let p = editing {
                    Button {slot = p; editing = nil} label:{Label("主轮盘",systemImage:"chevron.left")}
                }
            }.frame(width:324,height:324).id(editing)
                .transition(.scale(scale:0.6).combined(with:.opacity))
            Divider().frame(height:284)
            VStack(alignment:.leading,spacing:10) {
                Text((editing.flatMap {m.config.folders?[$0]?.title} ?? "主轮盘")+"  /  "+position(slot))
                    .font(.headline).lineLimit(1)
                if editing == nil, let f = m.config.folders?[slot] {
                    folderPanel(f)
                } else {
                    appPanel
                }
                Divider()
                HStack {
                    Button {move(-1)} label:{Label("逆时针",systemImage:"arrow.counterclockwise")}
                    Button {move(1)} label:{Label("顺时针",systemImage:"arrow.clockwise")}
                }
            }.frame(maxWidth:.infinity,alignment:.leading)
        }.animation(.easeInOut(duration:0.1),value:editing)
    }
    private var appPanel:some View {
        let path = m.config.path(slot,in:editing)
        return VStack(alignment:.leading,spacing:12) {
            Text(m.name(slot,in:editing)).font(.title2.bold()).lineLimit(1)
            Text(path.isEmpty ? "选择应用放入此位置" : path)
                .font(.caption).foregroundColor(.secondary).lineLimit(2).truncationMode(.middle).help(path)
            HStack {
                Button("选择应用…"){m.choose(slot,in:editing)}.buttonStyle(.borderedProminent)
                Button("清空"){m.config.assign("",at:slot,in:editing)}.disabled(path.isEmpty)
            }
            if let saved = m.config.recovered, !saved.isEmpty {
                Menu("旧版待分配 · \(saved.count)") {
                    ForEach(saved.indices,id:\.self) { j in
                        Button(saved[j]) {
                            var c = m.config
                            c.assign(saved[j],at:slot,in:editing)
                            c.recovered?.remove(at:j)
                            m.config = c
                        }
                    }
                }.disabled(!path.isEmpty)
            }
            if editing == nil {
                Button {m.config.createFolder(slot)} label:{Label("新建应用夹",systemImage:"folder.badge.plus")}
                Text(path.isEmpty ? "每个应用夹可放 5 个应用。" : "现有应用会移到夹内第一个位置。").font(.caption).foregroundColor(.secondary)
            }
        }
    }
    private func folderPanel(_ folder:AppFolder) -> some View {
        let key = slot
        return VStack(alignment:.leading,spacing:8) {
            TextField("应用夹名称",text:Binding(get:{m.config.folders?[key]?.title ?? ""},
                set:{m.config.folders?[key]?.title = String($0.prefix(32))}))
            HStack {
                Button("选符号…"){picking = true}
                    .sheet(isPresented:$picking){SymbolGrid(m:m,key:key)}
                Button("本地图片…"){m.importPicture(key)}
            }
            HStack {
                ColorPicker("图标颜色",selection:Binding(get:{m.config.folders?[key]?.color ?? .cyan},set:{ value in
                    guard let c = NSColor(value).usingColorSpace(.sRGB) else {return}
                    m.config.folders?[key]?.rgb = [Double(c.redComponent),Double(c.greenComponent),Double(c.blueComponent)]
                }),supportsOpacity:false)
                Button("恢复原色"){m.config.folders?[key]?.rgb = nil}
            }
            HStack {
                Button("编辑内容 · \(folder.apps.filter{!$0.isEmpty}.count)/5"){
                    slot = 0; editing = key
                }.buttonStyle(.borderedProminent)
                Button("移除…"){deleting = true}
                    .alert("移除此应用夹？",isPresented:$deleting) {
                        Button("取消",role:.cancel){}
                        Button("移除",role:.destructive){m.config.folders?[key] = nil}
                    } message:{Text("仅移除此应用夹和其中的快捷方式，保留 Mac 上的应用。")}
            }
            Text("选中该方向 120 ms 即展开。").font(.caption).foregroundColor(.secondary)
        }
    }
    private func move(_ step:Int) {
        let count = editing == nil ? 8 : 5
        let next = (slot+count+step)%count
        m.config.swap(slot,next,in:editing)
        slot = next
    }
    private var sizePanel:some View {
        let factor = m.config.wheelScale ?? 1
        return HStack(spacing:16) {
            ZStack {
                RoundedRectangle(cornerRadius:18).fill(Color.secondary.opacity(0.07))
                WheelLayer(m:m,parent:nil,isOpen:true,preview:true)
                    .environment(\.colorScheme,.dark)
                    .scaleEffect(factor)
                    .allowsHitTesting(false)
            }.frame(width:420,height:420)
            VStack(alignment:.leading,spacing:16) {
                Text("轮盘大小").font(.headline)
                Text("\(Int((factor*100).rounded()))%").font(.largeTitle.bold()).monospacedDigit()
                Slider(value:Binding(get:{m.config.wheelScale ?? 1},set:{m.config.wheelScale = min(1.5,max(0.6,($0*20).rounded()/20))}),
                       in:0.60...1.50,step:0.05).accessibilityLabel("轮盘大小")
                HStack {Text("60%"); Spacer(); Text("150%")}.font(.caption).foregroundColor(.secondary)
                Button("还原到 100%"){m.config.wheelScale = 1}
                Divider()
                Text("左侧按实际大小预览。主轮盘、扇环、退出按钮和选择范围同步缩放。")
                    .font(.callout).foregroundColor(.secondary).fixedSize(horizontal:false,vertical:true)
                Text("屏幕空间不足时会自动缩小。").font(.caption).foregroundColor(.secondary)
            }.frame(width:200)
        }
    }
    private var mouse: some View {
        VStack(alignment:.leading,spacing:13) {
            HStack {
                Label("按键检测",systemImage:"computermouse").font(.headline)
                Spacer()
                Text(m.config.extra.map {"右键 + 按钮 #\($0)"} ?? "仅右键").foregroundColor(.secondary)
            }
            Text("点开始后，在此窗口按住鼠标右键半秒再松开。测试会拦截这一次按键，不打开应用。")
                .font(.callout).foregroundColor(.secondary)
            Text(m.report).frame(maxWidth:.infinity,minHeight:46,alignment:.leading)
                .padding(.horizontal,12).background(Color.secondary.opacity(0.09),in:RoundedRectangle(cornerRadius:9))
            HStack {
                Button(m.testing ? "等待按键…" : "开始检测"){m.arm()}
                    .buttonStyle(.borderedProminent).disabled(!m.active || m.testing)
                if let b = m.candidate, b > 1 {
                    Button("同时绑定 #\(b)"){m.config.extra = b}
                }
                Spacer()
                Button("仅用标准右键"){m.config.extra = nil}.disabled(m.config.extra == nil)
            }
            Divider()
            HStack {
                Text("长按前移动容差")
                Slider(value:Binding(get:{m.config.tolerance ?? 16},set:{m.config.tolerance = $0}),in:4...100,step:2)
                Text("\(Int(m.config.tolerance ?? 16)) pt").monospacedDigit().frame(width:55)
            }
            Text("长按前移动达到此距离会转为普通拖动。若轻微移动就取消轮盘，请调高容差。")
                .font(.callout).foregroundColor(.secondary)
        }.padding(.horizontal,16)
        .onDisappear {m.stopTest()}
    }
    private var preferences: some View {
        VStack(alignment:.leading,spacing:16) {
            HStack {
                Text("长按时间")
                Slider(value:$m.config.delay,in:80...800,step:10)
                Text("\(Int(m.config.delay)) ms").monospacedDigit().frame(width:76)
            }
            HStack {
                Text("取消半径")
                Slider(value:Binding(get:{m.config.radius ?? 40},set:{m.config.radius = $0}),in:20...64,step:2)
                Text("\(Int(m.config.radius ?? 40)) pt").monospacedDigit().frame(width:76)
            }
            Text("再次选中前台应用发送 ⌘W。停留 120 ms 后移到红色 × 松开，退出整个应用。")
                .font(.callout).foregroundColor(.secondary)
            Divider()
            Toggle("高亮时放大应用图标",isOn:Binding(get:{m.config.zoom ?? true},set:{m.config.zoom = $0}))
            Toggle("登录时启动 Orbit Wheel",isOn:Binding(get:{login},set:{ value in
                do {
                    if value { try SMAppService.mainApp.register() }
                    else { try SMAppService.mainApp.unregister() }
                    if SMAppService.mainApp.status == .requiresApproval {
                        SMAppService.openSystemSettingsLoginItems()
                    }
                } catch {m.error = error.localizedDescription}
                login = SMAppService.mainApp.status == .enabled
            }))
            Divider()
            HStack {
                Text("关闭窗口后仍在菜单栏运行。").foregroundColor(.secondary)
                Spacer()
                Button("辅助功能权限…"){permission()}
                Button(role:.destructive) {confirmRemoval = true} label:{
                    Label("卸载 Orbit Wheel…",systemImage:"trash").foregroundColor(.red)
                }.alert("退出并卸载 Orbit Wheel？",isPresented:$confirmRemoval) {
                    Button("取消",role:.cancel){}
                    Button("退出并卸载",role:.destructive){m.uninstall()}
                } message:{
                    Text("将关闭登录启动，退出 Orbit Wheel，并把应用、轮盘配置、上版回退包及缓存移至废纸篓。偏好设置将被清除，并尝试撤销辅助功能权限。不会删除轮盘里的其他应用、下载包或手动备份。")
                }
            }
        }.padding(.horizontal,16)
    }
}
func permission() {
    NSWorkspace.shared.open(URL(string:"x-apple.systempreferences:com.apple.preference.security?Privacy_Accessibility")!)
}

// Geometry is clamped per ring, not to the transparent host window.
final class OrbitPanel: NSPanel {
    override func constrainFrameRect(_ frameRect:NSRect,to screen:NSScreen?) -> NSRect {frameRect}
}
final class App: NSObject, NSApplicationDelegate {
    let m = Model()
    var item: NSStatusItem!
    var settings: NSWindow!
    let panel = OrbitPanel(contentRect:NSRect(x:0,y:0,width:860,height:860),
                        styleMask:[.borderless,.nonactivatingPanel],backing:.buffered,defer:false)
    var tap: CFMachPort?
    var held: Int32 = 0
    var probe: Int32 = 0
    var probeLabel = ""
    var peak: CGFloat = 0
    var pending: CGEvent?
    var timer: Timer?
    var origin = CGPoint.zero
    var center = CGPoint.zero
    var began = 0.0
    var delay = 0.28
    var showing = false
    var presentationID: UInt64 = 0

    func applicationDidFinishLaunching(_ notification:Notification) {
        item = NSStatusBar.system.statusItem(withLength:NSStatusItem.squareLength)
        if let url = Bundle.main.url(forResource:"Status",withExtension:"png"), let mark = NSImage(contentsOf:url) {
            mark.size = NSSize(width:19,height:19)
            mark.isTemplate = true
            item.button?.image = mark
        } else {item.button?.title = "Orbit Wheel"}
        item.button?.toolTip = "Orbit Wheel · 轮盘设置"
        let menu = NSMenu()
        func add(_ title:String,_ selector:Selector,_ key:String = "") {
            menu.addItem(withTitle:title,action:selector,keyEquivalent:key).target = self
        }
        add("轮盘设置…",#selector(configure),",")
        add("暂停右键轮盘",#selector(toggle(_:)))
        add("打开辅助功能权限",#selector(access))
        menu.addItem(.separator())
        add("退出 Orbit Wheel",#selector(quit),"q")
        item.menu = menu
        settings = NSWindow(contentViewController:NSHostingController(rootView:SettingsView(m:m)))
        settings.styleMask = [.titled,.closable,.miniaturizable]
        settings.title = "Orbit Wheel · 轮盘设置"
        settings.isReleasedWhenClosed = false
        settings.center()
        panel.animationBehavior = .none
        panel.hasShadow = false
        panel.isOpaque = false
        panel.backgroundColor = .clear
        panel.ignoresMouseEvents = true
        panel.hidesOnDeactivate = false
        panel.level = .popUpMenu
        panel.collectionBehavior = [.canJoinAllSpaces,.fullScreenAuxiliary,.ignoresCycle]
        panel.contentView = NSHostingView(rootView:Wheel(m:m))
        connect()
        if !m.active || !UserDefaults.standard.bool(forKey:"welcome") {
            configure()
            UserDefaults.standard.set(true,forKey:"welcome")
        }
        let monitor = Timer(timeInterval:2,repeats:true) { [weak self] _ in self?.connect() }
        RunLoop.main.add(monitor,forMode:.common)
    }
    func applicationShouldHandleReopen(_ sender:NSApplication, hasVisibleWindows flag:Bool) -> Bool {
        configure()
        return true
    }
    @objc func configure() {
        NSApp.activate(ignoringOtherApps:true)
        settings.makeKeyAndOrderFront(nil)
    }
    @objc func access() {permission()}
    @objc func quit() {NSApp.terminate(nil)}
    @objc func toggle(_ sender:NSMenuItem) {
        m.paused.toggle()
        sender.title = m.paused ? "恢复右键轮盘" : "暂停右键轮盘"
        connect()
    }
    func connect() {
        if m.paused || !AXIsProcessTrusted() {
            if let t = tap { m.stopTest(); CFMachPortInvalidate(t); tap = nil; reset() }
            if m.active {m.active = false}
            return
        }
        if let t = tap, CFMachPortIsValid(t) {
            if !CGEvent.tapIsEnabled(tap:t) {CGEvent.tapEnable(tap:t,enable:true)}
            return
        }
        let types:[CGEventType] = [.rightMouseDown,.rightMouseDragged,.rightMouseUp,.otherMouseDown,.otherMouseDragged,.otherMouseUp]
        let mask = types.reduce(CGEventMask(0)) { $0 | (CGEventMask(1) << $1.rawValue) }
        guard let port = CGEvent.tapCreate(tap:.cgSessionEventTap,place:.headInsertEventTap,
            options:.defaultTap,eventsOfInterest:mask,callback:{ proxy,type,event,info in
                let app = Unmanaged<App>.fromOpaque(info!).takeUnretainedValue()
                return app.consume(proxy,type,event) ? nil : Unmanaged.passUnretained(event)
            },userInfo:Unmanaged.passUnretained(self).toOpaque()) else {m.active = false;return}
        tap = port
        let source = CFMachPortCreateRunLoopSource(kCFAllocatorDefault,port,0)
        CFRunLoopAddSource(CFRunLoopGetMain(),source,.commonModes)
        CGEvent.tapEnable(tap:port,enable:true)
        m.active = true
    }
    var dwell: Timer?
    var quitTarget: NSRunningApplication?
    var lastPoint = CGPoint.zero

    func clearQuit() {
        dwell?.invalidate()
        dwell = nil
        quitTarget = nil
        if m.quitSlot != -1 {m.quitSlot = -1}
        if m.quitHot {m.quitHot = false}
    }

    private var initialFront: NSRunningApplication?
    private func closeCurrentPage(_ path:String, original:NSRunningApplication?, released:pid_t) -> Bool {
        guard let app = original, !app.isTerminated, app.processIdentifier != getpid(),
              let url = app.bundleURL?.resolvingSymlinksInPath() else {return false}
        let chosen = URL(fileURLWithPath:path).resolvingSymlinksInPath()
        let matches = url.path == chosen.path ||
            (app.bundleIdentifier == "com.apple.Safari" && runningTarget(path)?.processIdentifier == app.processIdentifier)
        guard matches else {return false}
        let pid = app.processIdentifier
        guard let down = CGEvent(keyboardEventSource:nil,virtualKey:13,keyDown:true),
              let up = CGEvent(keyboardEventSource:nil,virtualKey:13,keyDown:false) else {return true}
        let now = NSWorkspace.shared.frontmostApplication?.processIdentifier ?? -1
        guard orbitClosePage(app.processIdentifier,released,now,pid) != 0, !app.isTerminated else {return true}
        down.flags = .maskCommand
        up.flags = .maskCommand
        down.postToPid(pid)
        up.postToPid(pid)
        return true
    }

    func runningTarget(_ path:String) -> NSRunningApplication? {
        guard !path.isEmpty else {return nil}
        let url = URL(fileURLWithPath:path).resolvingSymlinksInPath()
        guard let id = Bundle(url:url)?.bundleIdentifier else {return nil}
        let matches = NSRunningApplication.runningApplications(withBundleIdentifier:id)
            .filter { !$0.isTerminated && $0.processIdentifier != getpid() }
        if let exact = matches.first(where:{$0.bundleURL?.resolvingSymlinksInPath().path == url.path}) {
            return exact
        }
        // Safari may be launched from a system volume instead of /Applications.
        if id == "com.apple.Safari" && matches.count == 1 {return matches.first}
        return nil
    }

    func track(_ point:CGPoint, released:Bool) -> Int {
        let dx = (point.x-center.x)/m.displayScale, dy = (point.y-center.y)/m.displayScale
        let travel = hypot(point.x-origin.x,point.y-origin.y)
        let root = Int(sector(dx,dy,travel,m.config.radius ?? 40))
        if leaveFan(Int32(m.parent ?? -1),Int32(root),dx,dy) != 0 {
            clearQuit()
            m.selected = -1
            if slideFolder(Int32(m.parent ?? -1),Int32(root),m.config.members(root).isEmpty ? 0 : 1,released ? 1 : 0) != 0 {
                let destination = Double(root) * .pi/4
                let delta = (destination-m.fanHeading).remainder(dividingBy:2 * .pi)
                withAnimation(.easeInOut(duration:OrbitMotion.opening)) {
                    m.fanHeading += delta
                    m.lastFolder = root
                    m.parent = root
                }
            } else {
                m.parent = nil
            }
        }
        let parent = m.parent
        let slots = parent.map {m.config.members($0)} ?? []
        let rank = Int(fanIndex(Int32(parent ?? -1),Int32(slots.count),dx,dy,
                                 Int32(slots.firstIndex(of:m.quitSlot) ?? -1)))
        let index = parent == nil ? root : (rank >= 0 ? slots[rank] : -1)
        if index != m.selected {
            clearQuit()
            m.selected = index
        }
        guard index >= 0 else {return index}
        let isFolder = parent == nil && m.config.folders?[index] != nil
        let path = m.config.path(index,in:parent)
        guard isFolder || !path.isEmpty else {return index}
        func hit(_ distance:Double,_ radius:Double) -> Bool {
            if let p = parent {
                return fanHit(Int32(p),Int32(rank),Int32(slots.count),dx,dy,distance+92,radius) != 0
            }
            return orbitHit(Int32(index),dx,dy,distance,radius) != 0
        }
        if m.quitSlot == index {
            let hot = hit(166,18)
            if hot != m.quitHot {m.quitHot = hot}
            return index
        }
        let radius:Double = (m.config.zoom ?? true) ? 35.4 : 30
        guard orbitDwell(isFolder ? 1 : 0,hit(104,radius) ? 1 : 0,released ? 1 : 0) != 0 else {
            dwell?.invalidate()
            dwell = nil
            return index
        }
        if dwell == nil {
            let session = presentationID
            let t = Timer(fire:Date(timeIntervalSinceNow:0.120),interval:0,repeats:false) { [weak self] timer in
                guard let self = self, self.dwell === timer, self.showing,
                      self.presentationID == session, self.m.selected == index,
                      self.m.parent == parent,
                      self.m.config.path(index,in:parent) == path else {return}
                if isFolder {
                    guard self.m.config.folders?[index] != nil else {return}
                    self.enterFolder(index)
                    return
                }
                guard let target = self.runningTarget(path) else {return}
                self.quitTarget = target
                self.m.quitSlot = index
            }
            dwell = t
            RunLoop.main.add(t,forMode:.common)
        }
        return index
    }

    func reset() {
        initialFront = nil
        clearQuit()
        timer?.invalidate()
        timer = nil
        held = 0
        probe = 0
        pending = nil
        if showing {
            m.expanded = false
            let closingID = presentationID
            // A second hold can finish before the preceding exit animation.
            DispatchQueue.main.asyncAfter(deadline:.now() + OrbitMotion.closing + 0.025) { [weak self] in
                guard let self = self, self.presentationID == closingID, !self.showing else {return}
                self.panel.orderOut(nil)
                self.m.parent = nil
            }
        }
        showing = false
        m.selected = -1
    }
    func enterFolder(_ index:Int) {
        clearQuit()
        m.selected = -1
        guard !m.config.members(index).isEmpty else {return}
        m.fanHeading = Double(index) * .pi/4
        m.lastFolder = index
        m.parent = index
        _ = track(lastPoint,released:false)
    }
    func reveal() {
        guard pending != nil, !showing else {return}
        let frame = (NSScreen.screens.first(where:{$0.frame.contains(origin)}) ?? NSScreen.main)?.visibleFrame
        center = origin
        m.displayScale = m.config.wheelScale ?? 1
        if let f = frame {
            let base:Double = (m.config.folders ?? [:]).isEmpty ? 192 : 282
            m.displayScale = fitScale(m.displayScale,f.width,f.height,base)
            let margin = base*m.displayScale
            center.x = orbitCenter(origin.x,f.minX,f.maxX,margin)
            center.y = orbitCenter(origin.y,f.minY,f.maxY,margin)
        }
        m.parent = nil
        panel.setFrameOrigin(CGPoint(x:center.x-430,y:center.y-430))
        showing = true
        presentationID &+= 1
        panel.orderFrontRegardless()
        panel.contentView?.layoutSubtreeIfNeeded()
        m.expanded = true
        _ = track(lastPoint,released:false)
    }
    func consume(_ proxy:CGEventTapProxy,_ type:CGEventType,_ e:CGEvent) -> Bool {
        if type == .tapDisabledByTimeout || type == .tapDisabledByUserInput {
            m.stopTest()
            reset()
            if let t = tap {CGEvent.tapEnable(tap:t,enable:true)}
            return false
        }
        let point = CGPoint(x:e.location.x,y:(NSScreen.screens.first?.frame.maxY ?? 0)-e.location.y)
        let other = type == .otherMouseDown || type == .otherMouseUp || type == .otherMouseDragged
        let press = type == .rightMouseDown || type == .otherMouseDown
        let up = type == .rightMouseUp || type == .otherMouseUp
        let number = e.getIntegerValueField(.mouseEventButtonNumber)
        let button = orbitButton(other ? 1 : 0,number)
        guard button != 0 else {return false}
        let now = ProcessInfo.processInfo.systemUptime
        if probe != 0 {
            guard button == probe else {return false}
            if now-began < delay {peak = max(peak,hypot(point.x-origin.x,point.y-origin.y))}
            if up {
                let key = Int(probe)
                let label = probeLabel
                let distance = Int(peak.rounded())
                let duration = Int((now-began)*1000)
                reset()
                if m.testing {
                    m.stopTest()
                    m.candidate = key
                    m.report = "\(label)  ·  \(duration) ms  ·  长按前最大位移 \(distance) pt\n" +
                        (key == 1 ? "已识别为标准右键，无需绑定。" : "如这是鼠标右键，请点击下方按钮绑定。")
                }
            }
            return true
        }
        if press && pending == nil && m.testing && settings.isKeyWindow && settings.frame.contains(point) {
            probe = button
            probeLabel = (other ? "otherMouseDown" : "rightMouseDown") + " #\(number)"
            m.report = probeLabel + "  ·  已按下，请松开。"
            began = now
            delay = m.config.delay/1000
            origin = point
            peak = 0
            m.timeout?.invalidate()
            let watchdog = Timer(fire:Date(timeIntervalSinceNow:15),interval:0,repeats:false) { [weak self] _ in
                self?.reset()
                self?.m.stopTest()
                self?.m.report = "未收到匹配的松开事件，请重试。"
            }
            timer = watchdog
            RunLoop.main.add(watchdog,forMode:.common)
            return true
        }
        guard orbitMatches(button,Int32(m.config.extra ?? 0),held) != 0 else {return false}
        if press {
            if pending != nil {return true}
            reset()
            guard let copy = e.copy() else {return false}
            lastPoint = point
            held = button
            initialFront = NSWorkspace.shared.frontmostApplication
            pending = copy
            origin = point
            began = ProcessInfo.processInfo.systemUptime
            delay = m.config.delay/1000
            let hold = Timer(fire:Date(timeIntervalSinceNow:delay),interval:0,repeats:false) { [weak self] _ in self?.reveal() }
            timer = hold
            RunLoop.main.add(hold,forMode:.common)
            return true
        }
        guard let down = pending else {return false}
        lastPoint = point
        let travel = hypot(point.x-origin.x,point.y-origin.y)
        if !showing {
            switch resolvePress(ProcessInfo.processInfo.systemUptime-began,delay,travel,up ? 1 : 0,m.config.tolerance ?? 16) {
            case 2:
                reset()
                down.tapPostEvent(proxy)
                return false
            case 1: reveal()
            default: return true
            }
        }
        let index = track(point,released:up)
        if up {
            let quitting = m.quitHot && index >= 0 && m.quitSlot == index
            let original = initialFront
            let releasedPID = NSWorkspace.shared.frontmostApplication?.processIdentifier ?? -1
            let target = quitTarget
            let path = index >= 0 ? m.config.path(index,in:m.parent) : ""
            reset()
            if quitting {
                DispatchQueue.main.async {
                    guard let target = target, !target.isTerminated else {return}
                    if !target.terminate() && !target.isTerminated {
                        self.m.error = "应用未接受退出请求，请检查保存提示或手动退出。"
                        self.configure()
                    }
                }
                return true
            }
            if index >= 0 {
                if !path.isEmpty {
                    DispatchQueue.main.async {
                        guard path.hasSuffix(".app"), FileManager.default.fileExists(atPath:path) else {
                            self.m.error = "应用已移走，请重新选择。"; self.configure();return
                        }
                        if self.closeCurrentPage(path,original:original,released:releasedPID) {return}
                        NSWorkspace.shared.openApplication(at:URL(fileURLWithPath:path),configuration:NSWorkspace.OpenConfiguration()) { _,failure in
                            if let failure = failure {
                                DispatchQueue.main.async {self.m.error = failure.localizedDescription;self.configure()}
                            }
                        }
                    }
                }
            }
        }
        return true
    }
}
if CommandLine.arguments.contains("--check-config") {
    let legacy = Data(#"{"delay":320,"paths":["A","B","C","D","E","F","G","H"]}"#.utf8)
    var sample = try JSONDecoder().decode(Config.self,from:legacy)
    precondition(sample.delay == 320 && sample.paths.count == 8 && sample.radius == nil && sample.zoom == nil)
    sample.paths.swapAt(0,7)
    sample.radius = 48
    precondition(sample.extra == nil && sample.tolerance == nil)
    sample.extra = 4
    precondition(sample.wheelScale == nil)
    sample.wheelScale = 1.35
    sample.delay = 80
    sample.tolerance = 100
    sample.zoom = false
    precondition(sample.folders == nil && sample.validFolders)
    sample.createFolder(1)
    precondition(sample.paths[1].isEmpty && sample.path(0,in:1) == "B")
    sample.assign("Child.app",at:4,in:1)
    sample.swap(4,3,in:1)
    sample.swap(1,4,in:nil)
    precondition(sample.paths[1] == "E" && sample.path(3,in:4) == "Child.app")
    sample.folders?[4]?.picture = Data([1,2,3])
    let result = try JSONDecoder().decode(Config.self,from:JSONEncoder().encode(sample))
    precondition(result.paths[7] == "A" && result.paths[0] == "H" && result.radius == 48 && result.zoom == false)
    precondition(result.wheelScale == 1.35)
    precondition(result.extra == 4 && result.tolerance == 100 && result.delay == 80)
    precondition(result.validFolders && result.folders?[4]?.picture == Data([1,2,3]))
    precondition(result.path(3,in:4) == "Child.app" && result.path(0,in:4) == "B")
    var broken = result
    broken.folders?[4]?.apps = []
    precondition(!broken.validFolders)
    var full = Config()
    for i in 0..<8 {
        full.createFolder(i)
        for j in 0..<5 {full.assign("\(i)-\(j).app",at:j,in:i)}
    }
    let decoded = try JSONDecoder().decode(Config.self,from:JSONEncoder().encode(full))
    precondition(decoded.validFolders && decoded.paths.allSatisfy{$0.isEmpty})
    for i in 0..<8 {
        for j in 0..<5 {precondition(decoded.path(j,in:i) == "\(i)-\(j).app")}
    }
    var old = Config()
    old.createFolder(0)
    old.folders?[0]?.apps = ["A","","C","D","E","F","G","H"]
    old.migrate()
    precondition(old.members(0).count == 5 && old.path(1,in:0) == "F")
    precondition(old.recovered == ["G","H"] && old.validFolders)
    old.folders?[0]?.rgb = [0.1,0.2,0.3]
    var saved = try JSONDecoder().decode(Config.self,from:JSONEncoder().encode(old.onDisk))
    precondition(saved.folders?[0]?.apps.count == 8)
    saved.migrate()
    precondition(saved.validFolders && saved.recovered == old.recovered && saved.folders?[0]?.rgb == old.folders?[0]?.rgb)
    print("Orbit Wheel configuration OK")
    exit(0)
}
if NSRunningApplication.runningApplications(withBundleIdentifier:"local.laomo.OrbitWheel").contains(where:{$0.processIdentifier != getpid() && !$0.isTerminated}) {exit(0)}
let application = NSApplication.shared
let delegate = App()
application.delegate = delegate
application.setActivationPolicy(.accessory)
application.run()
