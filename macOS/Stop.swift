import Cocoa
if CommandLine.arguments.contains("--stop-previous") {
    let expected = FileManager.default.homeDirectoryForCurrentUser.appendingPathComponent("Applications/Orbit Wheel.app").resolvingSymlinksInPath()
    let apps = NSRunningApplication.runningApplications(withBundleIdentifier:"local.laomo.OrbitWheel")
        .filter {$0.processIdentifier != getpid() && !$0.isTerminated}
    let previous = FileManager.default.homeDirectoryForCurrentUser.appendingPathComponent("Applications/Orbit.app").resolvingSymlinksInPath()
    guard apps.allSatisfy({ app in
        guard let path = app.bundleURL?.resolvingSymlinksInPath().path else {return false}
        return path == expected.path || path == previous.path
    }) else {
        print("另一位置的 Orbit Wheel 正在运行，请先退出该副本。")
        exit(1)
    }
    for app in apps { _ = app.terminate() }
    for _ in 0..<100 {
        if apps.allSatisfy({$0.isTerminated}) {exit(0)}
        RunLoop.current.run(until:Date(timeIntervalSinceNow:0.1))
    }
    print("旧版仍在运行，安装已停止。请从菜单栏退出后重试。")
    exit(1)
}
