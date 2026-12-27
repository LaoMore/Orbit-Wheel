import Cocoa
import Darwin

let fm = FileManager.default
let home = fm.homeDirectoryForCurrentUser
let appURL = home.appendingPathComponent("Applications/Orbit Wheel.app")
let identifier = "local.laomo.OrbitWheel"

func notice(_ title:String, _ detail:String, warning:Bool = true) -> Never {
    let application = NSApplication.shared
    application.setActivationPolicy(.accessory)
    let alert = NSAlert()
    alert.alertStyle = warning ? .warning : .informational
    alert.messageText = title
    alert.informativeText = detail
    alert.addButton(withTitle:"好")
    application.activate(ignoringOtherApps:true)
    alert.runModal()
    exit(warning ? 1 : 0)
}

// Only the installed copy launched by Orbit Wheel may run this operation.
let args = CommandLine.arguments
guard args.count == 3, args[1] == "--after-exit",
      let owner = Int32(args[2]), owner > 1,
      args[0] == appURL.appendingPathComponent("Contents/Helpers/OrbitUninstall").path
else { exit(2) }

func matchesInstallation() -> Bool {
    let info = appURL.appendingPathComponent("Contents/Info.plist")
    guard let data = try? Data(contentsOf:info),
          let dict = (try? PropertyListSerialization.propertyList(from:data,format:nil)) as? [String:Any],
          dict["CFBundleIdentifier"] as? String == identifier,
          dict["CFBundleExecutable"] as? String == "Orbit Wheel",
          let attrs = try? fm.attributesOfItem(atPath:appURL.path),
          attrs[.type] as? FileAttributeType == .typeDirectory else {return false}
    return appURL.resolvingSymlinksInPath().path == home.resolvingSymlinksInPath().appendingPathComponent("Applications/Orbit Wheel.app").path
}
for _ in 0..<150 {
    if kill(owner,0) == -1 && errno == ESRCH {break}
    Thread.sleep(forTimeInterval:0.1)
}
guard kill(owner,0) == -1 && errno == ESRCH,
      NSRunningApplication.runningApplications(withBundleIdentifier:identifier)
         .allSatisfy({$0.processIdentifier == getpid() || $0.isTerminated})
else {notice("未卸载 Orbit Wheel","仍检测到运行中的 Orbit Wheel。请关闭其他实例后再试。")}
guard matchesInstallation() else {notice("未卸载 Orbit Wheel","安装位置或应用标识不匹配。未移动任何文件。")}

var issues = [String]()
let reset = Process()
reset.executableURL = URL(fileURLWithPath:"/usr/bin/tccutil")
reset.arguments = ["reset","Accessibility",identifier]
do {
    try reset.run()
    reset.waitUntilExit()
    if reset.terminationStatus != 0 {issues.append("请在「隐私与安全性 → 辅助功能」中手动移除 Orbit Wheel。")}
} catch { issues.append("请在「隐私与安全性 → 辅助功能」中手动移除 Orbit Wheel。") }

do {try fm.trashItem(at:appURL,resultingItemURL:nil)}
catch {notice("无法将 Orbit Wheel 放入废纸篓",error.localizedDescription + "\n个人配置已保留。登录启动和辅助功能可能需要重新开启。")}

let prefs = UserDefaults.standard
prefs.removePersistentDomain(forName:identifier)
if !prefs.synchronize() {issues.append("无法确认偏好设置已清除。")}
let library = home.appendingPathComponent("Library")
let targets = ["Application Support/Orbit/config.json","Application Support/Orbit/Previous.zip","Caches/"+identifier,
               "Saved Application State/"+identifier+".savedState"]
for relative in targets {
    let url = library.appendingPathComponent(relative)
    do {
        guard url.resolvingSymlinksInPath().path == home.resolvingSymlinksInPath().appendingPathComponent("Library/"+relative).path
        else {issues.append("跳过链接路径："+relative); continue}
        if fm.fileExists(atPath:url.path) {try fm.trashItem(at:url,resultingItemURL:nil)}
    } catch {issues.append(relative+" — "+error.localizedDescription)}
}
let support = library.appendingPathComponent("Application Support/Orbit")
if support.resolvingSymlinksInPath().path == home.resolvingSymlinksInPath().appendingPathComponent("Library/Application Support/Orbit").path,
   fm.fileExists(atPath:support.path), rmdir(support.path) != 0 {
    issues.append("已保留配置目录，请检查是否有其他文件。")
}
notice(issues.isEmpty ? "Orbit Wheel 已卸载" : "Orbit Wheel 已移入废纸篓，部分项目需检查",
       issues.isEmpty ? "应用及找到的配置文件已移至废纸篓。外部安装包保持原样。" : issues.joined(separator:"\n"),
       warning:!issues.isEmpty)
