# 闪录 · FlashRecorder

一款轻量、离线的 Windows 全屏录屏与截屏工具。按一次全局快捷键开始录制，再按一次停止并保存；窗口只在需要时出现，其余时间留在系统托盘。

![Windows 10/11 x64](https://img.shields.io/badge/platform-Windows%2010%2F11%20x64-2563eb) ![.NET Framework 4.8](https://img.shields.io/badge/.NET%20Framework-4.8-512bd4) ![License GPL-3.0-or-later](https://img.shields.io/badge/license-GPL--3.0--or--later-16a34a)

> 当前版本：`v1.0.0`。这是一个无需安装的单文件应用：一个可执行文件，内置界面、图标、提示音合成器和经过 gzip 压缩的 FFmpeg。

## 功能

- **一键录屏**：全局快捷键开关录制，也可点击「开始录屏 / 停止并保存」。录制期间显示实时计时。
- **快速截屏**：按钮或全局快捷键捕获主屏幕并保存为 PNG。
- **紧凑通知**：在鼠标所在显示器的右下角显示置顶、不抢焦点的小通知。录制中为红色，保存完成为绿色，截屏为蓝色，出错为橙色。
- **提示音**：开始录制播放上行三音符，停止时播放下行三音符；由程序实时合成，不依赖外部音频文件。可调音量、可关闭、可试听。
- **就地设置**：单页所有设置，改快捷键、保存目录或音量后立即保存，不需要配置文件或登录账号。
- **开机自启动（可选）**：按当前用户写入 Windows 启动项，默认关闭；随系统启动时隐藏到托盘，全局快捷键仍可使用。
- **系统托盘**：右键托盘图标可开始/停止、截屏、显示主窗口、打开保存目录或退出。关闭主窗口只是隐藏，可继续通过快捷键录制。

## 下载与运行

1. 从仓库的 **Releases** 下载 `FlashRecorder.exe`（与 `SHA256SUMS.txt`）。
2. 将可执行文件放在任意可写目录，双击运行。不需要管理员权限，不需要安装 FFmpeg。
3. 首次运行会从自身释放内置录制引擎到 `%LOCALAPPDATA%\FlashRecorder\engine\ffmpeg-6.1.1\ffmpeg.exe`，可能需要一两秒；之后的录制直接复用。

当前 Release 二进制的 SHA-256：

```text
C2871DAA067AB472A84F4A295E493CD8F474ECCC6DDDE0D5D57073C00B7C730F  FlashRecorder.exe
```

可在 PowerShell 中校验：

```powershell
Get-FileHash -Algorithm SHA256 .\FlashRecorder.exe
```

当前构建没有商业代码签名证书。Windows SmartScreen 可能在新机器上首次运行时提示；请先核对摘要，再决定是否运行。

## 使用方法

| 操作 | 默认快捷键 | 界面入口 |
| --- | --- | --- |
| 开始 / 停止录屏并保存 | `Ctrl + Alt + R` | 红色主按钮 |
| 截取主屏幕 | `Ctrl + Alt + S` | 「截屏」按钮 |

- 按下录屏快捷键后，右下角先显示「正在准备录屏」，画面开始采集后显示「开始录制」并播放提示音。再次按下同一快捷键，编码器完成收尾后显示「录屏已保存」以及时长、大小，并播放结束音。
- 快捷键是系统级热键，主窗口隐藏到托盘时也可用。请避免与系统或其他软件已占用的组合冲突。
- 底部「提示音」控制录屏声音开关，右侧滑杆调节音量，「试听」播放开始音效。
- 「开机自启动」默认关闭。开启后只影响当前 Windows 用户，下次登录系统时自动在后台启动。如果之后移动了可执行文件，请重新关闭再开启，使启动路径更新。

## 设置说明

全部设置都在主窗口：

1. **录屏快捷键 / 截屏快捷键**：点击右侧按键框，界面显示「请按快捷键…」后直接按下新组合。功能键（`F1`–`F24`）可以单独使用，其他按键至少搭配 `Ctrl`、`Alt`、`Shift` 或 `Win` 中的一个。按 `Esc` 取消录入，按 `Backspace` 恢复该项默认值。已被其他程序占用的组合会被拒绝，原快捷键保持不变。
2. **保存位置**：点击「更改…」选择文件夹；更改后新的录屏与截屏立即保存到那里；「打开」在资源管理器中显示当前目录。
3. **提示音**：勾选或取消开关、拖动音量（0–100%），点「试听」确认。
4. **开机自启动**：即时写入或删除当前用户注册表启动项，失败时自动回滚勾选状态并通知。

设置保存在 `%APPDATA%\FlashRecorder\settings.xml`。程序本身不联网、不上传录屏或截图，也没有统计遥测。

## 输出文件

默认保存到当前用户的「视频」文件夹下的 `FlashRecorder` 子目录（通常是 `%USERPROFILE%\Videos\FlashRecorder`）。文件名使用本地时间，连续录制或截屏不会覆盖已有文件。

| 类型 | 格式 | 文件名示例 | 说明 |
| --- | --- | --- | --- |
| 录屏 | MP4（H.264 / `yuv420p`，30 fps） | `录屏_20261220_132404.mp4` | 主显示器全屏画面，`libx264` `ultrafast`、CRF 21、`+faststart`，**不包含系统音或麦克风声音** |
| 截屏 | PNG（32 位 ARGB） | `截屏_20261220_132413.png` | 主显示器当前画面 |

录制的文件在停止时由 FFmpeg 完成封装，因此不要直接删除录制中的文件或强制结束 FFmpeg 进程。停止通常会在一秒内完成。

## 已知限制

- **独占全屏游戏**：录制基于 FFmpeg 的 Desktop Duplication（`ddagrab`），设备不可用时回退到 GDI（`gdigrab`）。真正独占全屏、切换显示模式或受反作弊保护的游戏可能无法捕获。推荐让游戏以「无边框窗口 / 全屏窗口化」运行。若要对任意独占全屏稳定捕获，需要改用 Windows Graphics Capture（含 `gfxcapture` 的 FFmpeg 新版本），或采用 OBS Game Capture 一类的图形 API 注入方案。
- **仅画面与提示音**：录屏不录制扬声器、应用内部声音或麦克风；没有摄像头叠加、画笔、剪辑或降噪。
- **主显示器**：录制与截屏针对主显示器（Desktop Duplication 输出 0）；通知跟随当前鼠标所在的显示器。
- **Windows x64**：本项目使用 Windows 桌面 API（WPF、GDI、Desktop Duplication、Win32 全局热键），未提供其他平台版本。
- **快捷键占用**：全局热键由操作系统分配；被占用或受权限限制时可能注册失败，界面会显示原因。可通过设置换一组组合。

## 项目结构

```text
screen-recorder-tool/
├─ assets/                   应用图标与内置 FFmpeg（gzip）
│  ├─ app.ico                空闲 / 截屏图标
│  ├─ app-rec.ico            录制中图标
│  └─ ffmpeg.exe.gz          6.1.1 essentials 引擎（GPLv3+）
├─ src/                      C# 源码（C# 5 / .NET Framework 4.8）
│  ├─ Program.cs             入口、单实例唤醒、--minimized 隐藏启动
│  ├─ MainWindow.cs          状态机、界面绑定、设置、托盘、快捷键
│  ├─ FfmpegRecorder.cs      ddagrab → gdigrab 回退、录制与安全收尾
│  ├─ EmbeddedEngine.cs      按需解压、缓存在本地的内置引擎
│  ├─ ScreenshotService.cs   主屏 GDI 截图并保存 PNG
│  ├─ ToastWindow.cs         右下角独立轻量置顶通知窗口
│  ├─ AudioService.cs        实时合成开始 / 停止提示音
│  ├─ HotkeyChord.cs         快捷键表示、校验、序列化、显示
│  ├─ AppSettings.cs         XML 设置与原子保存
│  ├─ AutoStartManager.cs    HKCU Run 启动项管理
│  ├─ AppPaths.cs / AppLog.cs / NativeMethods.cs / AssemblyInfo.cs
├─ ui/                       运行时加载的深色极简 WPF 界面模板
├─ tools/make-icons.ps1      重新生成应用图标
├─ build.ps1                 调用系统 csc.exe 编译并嵌入资源
├─ app.manifest              Windows 兼容性与 DPI 声明
├─ LICENSE                   GNU GPL v3
├─ THIRD_PARTY_NOTICES.md    第三方组件与许可说明
└─ dist/                     编译产物（不入库，仅随 Release 提供）
```

## 从源码构建

需要 Windows 10/11 x64 与 Windows 自带的 .NET Framework 4.8（包含在受支持的 Windows 版本中）。界面使用 WPF，截图使用 GDI，无需安装 Visual Studio 或 .NET SDK。

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File .\build.ps1
Get-FileHash -Algorithm SHA256 .\dist\FlashRecorder.exe
```

脚本调用 `%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe`，以 `/optimize+ /platform:x64 /target:winexe` 编译，并把界面 XAML、图标和 `assets\ffmpeg.exe.gz` 作为托管资源嵌入同一个可执行文件。中间响应文件写入 `obj/`，成品写入 `dist/`，这两个目录均被忽略。

仓库直接附带压缩后的第三方引擎以便离线重建。它占仓库体积的主要部分，但远低于 GitHub 单文件限制。也可以只修改 `src/` 或 `ui/` 后重新构建；不要把生成的 `dist/FlashRecorder.exe` 提交到分支，它作为 Release 资产发布。

## 运行数据与卸载

| 位置 | 内容 |
| --- | --- |
| `%APPDATA%\FlashRecorder\settings.xml` | 快捷键、保存位置、声音设置等 |
| `%LOCALAPPDATA%\FlashRecorder\engine\ffmpeg-6.1.1\ffmpeg.exe` | 从程序内解压的录制引擎缓存 |
| `%LOCALAPPDATA%\FlashRecorder\logs\FlashRecorder.log` | 本地排错日志，不包含画面 |
| `HKCU\Software\Microsoft\Windows\CurrentVersion\Run\FlashRecorder` | 仅开启「开机自启动」时存在 |
| 设置中选择的保存目录 | 录屏 MP4 与截屏 PNG |

卸载只需退出程序（托盘右键「退出闪录」）、关闭开机自启动并删除可执行文件；如需彻底清理，可手动删除上述应用数据目录，自己的录屏与截图当然由你保留。

## 许可与第三方组件

本项目源代码以 **GNU General Public License v3.0 or later（GPL-3.0-or-later）** 发布，完整条款见 [LICENSE](LICENSE)。

应用内置的 FFmpeg 6.1.1 essentials 构建启用了 `--enable-gpl --enable-version3`，属于 GPLv3+ 软件；其版权、准确版本、来源与对应源代码获取方式见 [THIRD_PARTY_NOTICES.md](THIRD_PARTY_NOTICES.md)。FFmpeg 是其作者与 FFmpeg 项目的商标或作品，本项目与 FFmpeg、gyan.dev 无隶属关系。
