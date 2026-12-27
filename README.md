# 雾湖桌面

MistLake Desktop 是一款 Windows 双屏桌面应用，适合一块横屏配一块竖屏。界面运行在 Windows 桌面层，前端使用 WebView2，原生部分使用 C# 和 .NET Framework。

<p align="center">
  <img src="assets/thumb/11-main.jpg" alt="晨光穿雾的横版，晨光照亮小舟" width="69%">
  <img src="assets/thumb/11-side.jpg" alt="晨光穿雾的竖版，松树和斜光" width="22%">
</p>

## 功能

- 12 组雾湖壁纸，每组含 3840 × 2160 横图与 2160 × 3840 竖图。支持收藏、分组、定时轮换和随场景变化的界面配色。
- 主屏有时钟、可折叠应用分组、启动台与 Dock。副屏显示时钟、周历、待办、专注计时器和媒体卡片。
- 单击任一屏的 Dock 应用，按需启动、切到唯一的窗口，或从多窗口列表选择。Chrome 和 Edge 等浏览器公开标签栏时，可以直接选中标签页。浏览器未提供标签信息时按窗口切换。资源管理器按窗口列出。
- 6 项起可以搜索。用 ↑ ↓ 和回车选中，按 Esc 或点空白处收起。Shift + 单击会再次启动应用。窗口和标签标题只在本机临时显示，不写入偏好或诊断。
- 支持 Windows 媒体会话和本机网易云音乐。封面、播放进度、歌词及跳转功能取决于播放器提供的数据。没有封面时显示黑胶唱片。
- 浏览器组件和壁纸均从本机读取。全屏或锁屏时减少无用刷新。

## 构建

使用 64 位 Windows 11、.NET Framework 4.8、WebView2 Runtime 和 Python 3.10 以上版本。建议安装 Git 和 Node.js。Node.js 用于可选的 JavaScript 语法检查。

```powershell
python build.py --test
```

首次构建从 [NuGet](https://www.nuget.org/packages/Microsoft.Web.WebView2/1.0.4402.50) 下载固定版本的 Microsoft.Web.WebView2 SDK，校验 SHA-256 后提取所需组件。缓存位于 `.cache/`。离线构建可传入 `--webview2 <nupkg文件>`。构建只写入缓存和 `dist/`，不会启动程序或改动系统桌面。

运行 `dist/MistLake.exe` 启动桌面。使用 `Ctrl + Alt + F11` 切回原桌面，或在系统托盘的山形图标上点右键选择退出。`dist/启用雾湖桌面.exe` 同时启用登录启动，`dist/恢复原桌面.exe` 退出并撤销应用设置的任务栏自动隐藏及登录启动。

按 `/` 打开应用搜索，`W` 打开壁纸库，`Z` 切换专注模式，`Esc` 收起面板。快捷键在桌面获得焦点时生效。网易云控制依赖播放器的全局快捷键，歌词行来自本机开启的桌面歌词窗口。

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
| `assets/` | 4K 壁纸、缩略图及其校验清单 |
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
