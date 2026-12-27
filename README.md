<p align="center"><img src="assets/OrbitWheel.png" width="112" alt="Orbit Wheel 的八圈轮盘图标"></p>

<h1 align="center">Orbit Wheel</h1>
<p align="center">按住右键，移向应用，松手打开。</p>
<p align="center"><strong>1.0.0</strong> · macOS 13+ · Windows 10 / 11</p>

Orbit Wheel 是一款桌面应用启动器。把常用应用放在固定的八个方向，手不用离开鼠标就能打开或切换应用。轮盘只在长按时出现，轻点右键仍可打开原来的菜单。

## 上手

1. 点击 Mac 菜单栏或 Windows 通知区域的八圈图标，打开「应用布局」，为各个方向选择应用或应用夹。
2. 按住右键，默认 280 毫秒后出现轮盘。指向目标再松开。想取消时，移回中心松手。
3. 指向应用夹并停留 120 毫秒，外圈会展开最多五个应用。继续向外移动即可选择。

**再次选择前台应用时请留意当前页面。** Orbit Wheel 会发出 ⌘W 或 Ctrl+W，实际效果由目标应用决定。停在运行中的应用图标上，移向红色 × 再松开，Mac 会请求退出应用，Windows 会请求关闭匹配的窗口。

在设置中可以调整轮盘大小、长按时间和移动容差。需要长按右键拖动画面时，可从菜单栏或托盘暂停轮盘。

<img width="490" height="466" alt="截屏2026-12-24 16 27 42" src="https://github.com/user-attachments/assets/68a3ad7b-81cf-4a01-87b5-ff5487f663a3" />

## 安装与卸载

| 平台 | 安装 | 卸载 |
| --- | --- | --- |
| macOS | 打开 DMG，双击 Install Orbit Wheel，选择「安装」。首次使用在系统设置中为 Orbit Wheel 开启辅助功能权限。 | 轮盘设置 → 通用设置 → 卸载 Orbit Wheel |
| Windows | 双击 Orbit-Wheel-1.0.0-Setup.exe，按提示安装到当前账户。 | 轮盘设置 → 通用设置，或 Windows 的「已安装的应用」 |

如果 Mac 安装器显示「导出 DMG」，说明它在安装时使用 Xcode 或 Apple 命令行工具编译。导出的通用版以及仓库工作流生成的 DMG 已包含编译好的应用。Windows 版本依赖 .NET Framework 4.8。开发版未附开发者发布证书或 Apple 公证，系统可能显示安全提示。请仅运行可信来源的文件。

常规覆盖升级会保留轮盘配置。卸载会清除轮盘配置和回退备份，不会移除绑定的其他应用。升级后若 macOS 要求重新授权，请检查辅助功能权限。

## 本地数据

应用通过系统输入接口识别鼠标手势。应用路径、布局和自定义图片保存在当前用户的本地配置中。保留旧版的数据路径和应用标识，以便沿用已有配置。

- macOS 使用 `~/Library/Application Support/Orbit/config.json`。
- Windows 使用 `%LOCALAPPDATA%\OrbitWheel\config.json`。

## 从源码构建

在仓库根目录执行以下命令。产物位于 `dist/`，打包不会安装应用。

**macOS** 需要 Xcode 15 或更新版本及适用的 macOS SDK。脚本会构建 Apple 芯片和 Intel 通用版本并使用本地临时签名。

```bash
bash macOS/Package.sh
```

**Windows** 使用 .NET Framework 自带的 C# 编译器。在命令提示符运行

```bat
Windows\Install.cmd package
```

在 GitHub 的 Actions 中手动运行 **Build Orbit Wheel** 可分别下载两个平台的构建产物。该流程不会自动发布 Release。

## 目录

| 位置 | 内容 |
| --- | --- |
| macOS | SwiftUI、AppKit、C 手势算法、安装和卸载工具 |
| Windows | C#、WinForms、系统输入与安装逻辑 |
| assets | 1024 像素应用图标 |
| tools | 图标生成脚本，使用 Pillow 和 NumPy |
| RELEASE.md | GitHub Release 文稿 |

详情见 [构建与验收](BUILD.md) 和 [MIT 许可证](LICENSE)。
