# 雾湖桌面 · MistLake Desktop

一款为 Windows 横竖双屏设计的桌面应用。主屏用来启动应用、切换窗口，竖屏用来查看日程、计时和控制音乐。两块屏幕显示同一组风景，各有适合自己比例的构图。

[构建与运行](#构建与运行) · [快捷键](#快捷键) · [本机配置](#本机配置) · [源码与检查](#源码与检查)

## 桌面预览

### 主屏 · 晨光穿雾

在「留白布局」下，把鼠标移到时钟下方就能展开应用分组，移开后自动收起。右键点击常用应用可以将它固定到主屏 Dock，拖动图标即可调整顺序。

[![主屏使用晨光穿雾壁纸，左上角的时钟下展开创作分组，顶部显示播放状态，底部是 Dock](assets/preview/main.jpg)](assets/preview/main.jpg)

### 竖屏日程与 Dock 选页

<p align="center">
  <a href="assets/preview/side.jpg"><img src="assets/preview/side.jpg" width="36%" alt="竖屏的时钟、专注计时器、月历、今日待办和黑胶音乐卡片"></a>
  <a href="assets/preview/picker.jpg"><img src="assets/preview/picker.jpg" width="60%" alt="单击 Dock 上的浏览器后，两个窗口的六个标签页按窗口分组，可搜索标题"></a>
</p>

- **竖屏**　有未完成的待办时自动展开月历，点向上箭头可收起为周历。音乐卡片支持 Windows 媒体会话和网易云音乐，封面、进度与控制按钮取决于播放器提供的数据。
- **Dock**　单击图标即可启动应用或切到唯一窗口。有多个选项时，列表会标出所在屏幕和最小化状态。Chrome、Edge 等浏览器提供标签栏信息时可以直接选页，其他情况按窗口切换。
- **快速查找**　列表有 6 项或更多时，顶部会出现搜索框。用 `↑` `↓` 选择、`Enter` 切换、`Esc` 收起。窗口和标签标题只在本机临时显示，不写入偏好或诊断。

### 双屏壁纸库

按 `W` 同时预览每组壁纸的横版与竖版。12 组画面分别提供 3840 × 2160 和 2160 × 3840 两种构图。可以只轮换收藏，按时段选择画面，或暂停在喜欢的那一组。开启「壁纸环境光」后，时钟阴影、玻璃底色和按钮也会随壁纸变色。

[![壁纸库展示十二组横竖屏配图、收藏标记、分组和轮换间隔](assets/preview/library.jpg)](assets/preview/library.jpg)

以上四张图均来自应用的离线演示。应用图标、天气、待办、媒体信息和窗口标题均为示例。点击图片可查看大图。

## 构建与运行

界面通过 WebView2 运行在 Windows 桌面层，原生部分使用 C# 和 .NET Framework。

使用 64 位 Windows 11、.NET Framework 4.8、WebView2 Runtime 和 Python 3.10 以上版本。建议安装 Git 和 Node.js。Node.js 用于可选的 JavaScript 语法检查。

```powershell
python build.py --test
```

首次构建从 [NuGet](https://www.nuget.org/packages/Microsoft.Web.WebView2/1.0.4402.50) 下载固定版本的 Microsoft.Web.WebView2 SDK，校验 SHA-256 后提取所需组件。缓存位于 `.cache/`。离线构建可传入 `--webview2 <nupkg文件>`。构建只写入缓存和 `dist/`，不会启动程序或改动系统桌面。

构建完成后，双击 `dist/MistLake.exe` 打开雾湖桌面。切回原桌面后，双击同一个文件也可以回到雾湖。即使程序已退出、托盘图标消失，这个入口仍然有效。

| 操作 | 入口 |
| --- | --- |
| 在雾湖与原桌面之间切换 | 程序运行时按 `Ctrl + Alt + F11`，或双击系统托盘里的山形图标 |
| 只退出本次 | 右键托盘图标，选择「本次退出」 |
| 启用雾湖并设置登录启动 | `dist/启用雾湖桌面.exe` |
| 退出、撤销应用设置的任务栏自动隐藏及登录启动 | `dist/恢复原桌面.exe` |

在控制中心可以分别设置「自动隐藏主屏 Dock」和「自动隐藏 Windows 任务栏」。Windows 任务栏开启自动隐藏后，鼠标移到屏幕底边仍会唤出它。

### 快捷键

以下操作在雾湖桌面获得焦点时生效。

| 按键 | 操作 |
| --- | --- |
| `/` | 搜索应用 |
| `W` | 打开壁纸库 |
| `Z` | 进入或退出主屏专注模式 |
| `Esc` | 收起当前面板 |
| `Shift` + 单击应用 | 再次启动应用 |

全屏遮挡时，雾湖会按显示器减少刷新。锁屏时暂停动画。网易云音乐控制依赖播放器的全局快捷键，歌词行来自本机开启的桌面歌词窗口。

## 本机配置

首次启动自动读取当前用户和公共桌面上的快捷方式，在内存中提取应用图标。桌面文件名、任务、应用顺序、运行日志、天气缓存、播放器状态和 WebView2 用户目录均无需提交。

天气默认关闭，无城市配置时显示农历。如要启用，在本机 `dist/data/preferences.json` 写入城市名和城市中心的经纬度，重启并在控制中心开启天气。示例使用占位坐标，须先替换为目标城市的数值。只有启用天气后才按该位置请求 [Open-Meteo](https://open-meteo.com/) 天气数据。天气数据按 [CC BY 4.0](https://creativecommons.org/licenses/by/4.0/) 标示，界面将天气代码转成中文并将温度取整。

```json
{
  "place": { "name": "城市名称", "latitude": null, "longitude": null },
  "launcher": {
    "dock": [],
    "sidePins": [],
    "shelves": { "开发": [], "办公": [], "创作": [] },
    "groups": {},
    "aliases": {},
    "shortNames": {}
  }
}
```

启动台各列表可填写当前设备上的快捷方式显示名。空列表沿用自动分类。播放器和桌面歌词只在本地处理。桌面歌词开启后，应用会临时收起独立歌词浮窗，退出时尝试恢复原位置。

## 源码与检查

| 路径 | 内容 |
| --- | --- |
| `src/` | Windows 桌面层、托盘、屏幕管理、媒体、配置和天气 |
| `ui/` | 界面模板、交互和样式 |
| `assets/` | 4K 壁纸、缩略图、演示截图及校验清单 |
| `tests/` | 原生逻辑检查、离线模拟界面测试 |
| `tools/privacy_check.py` | 检查 Git 暂存内容或指定版本 |
| `dist/` | 本机构建和运行目录，Git 忽略 |

在新克隆中，使用以下命令启用本仓库的项目署名和提交前检查。设置仅作用于当前仓库。检查只报告文件、行号或问题类型，仍需人工复核新增的图片和文字。

```powershell
git config --local user.name "MistLake Desktop"
git config --local user.email "mistlake@users.invalid"
git config --local core.hooksPath hooks
python tools/privacy_check.py --staged
python tools/privacy_check.py --revision HEAD
```

可选浏览器测试需有 Python Playwright 和 Microsoft Edge。构建后运行 `python tests/ui_check.py` 和 `python tests/picker_check.py`。测试使用模拟数据及独立浏览器上下文，不读取当前桌面，也不会控制真实音乐播放。

在交互式 Windows 会话中，可选运行 `python build.py --test-windows`。它会在屏幕外创建独立测试窗口，检查多窗口识别、标签切换以及关闭后拒绝旧选择的行为。

## 素材与依赖

雾湖壁纸由图像生成工具创作，并经本地超分辨率处理输出 4K 成品。仓库包含 12 组无白鹭的最终配图。交互设计参考 [Lume Desktop](https://github.com/HloongDev/Lumedesktop)，本项目独立实现。WebView2 随附许可和声明由构建过程从 SDK 写入输出目录，只适用于相应第三方组件。
