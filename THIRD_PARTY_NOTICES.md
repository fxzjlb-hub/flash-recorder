# 第三方组件与许可说明

## FFmpeg 6.1.1（内置录制引擎）

本项目的可执行文件内嵌了以下第三方二进制：

| 项目 | 值 |
| --- | --- |
| 组件 | FFmpeg `ffmpeg.exe`（仅命令行编码器，不含播放器） |
| 版本 | `6.1.1-essentials_build-www.gyan.dev` |
| 构建提供方 | Gyan Doshi / gyan.dev，Windows 静态 x64 构建 |
| 编译器信息 | `gcc 12.2.0 (GCC)`，MSYS2 工具链 |
| 分发形式 | `assets/ffmpeg.exe.gz`，即原 `ffmpeg.exe` 的 gzip 压缩；Windows 上也可由 GitHub Release 中的单一 `FlashRecorder.exe` 自动释放 |
| 许可 | GNU General Public License v3.0 or later（GPLv3+） |
| 上游项目 | <https://ffmpeg.org/> |
| 上游对应版本源码 | <https://ffmpeg.org/releases/ffmpeg-6.1.1.tar.xz> 或 <https://github.com/FFmpeg/FFmpeg/tree/n6.1.1> |
| 构建来源与脚本 | <https://www.gyan.dev/ffmpeg/builds/>，<https://github.com/GyanD/codexffmpeg> |
| 构建页面 | <https://www.gyan.dev/ffmpeg/builds/packages/ffmpeg-6.1.1-essentials_build.zip>（历史版本；当前是否仍可直接下载以上游站点为准） |
| GPLv3 全文 | 仓库根目录 [`LICENSE`](LICENSE)（取自 FFmpeg `n6.1.1` 的 `COPYING.GPLv3`） |

该构建启用了 GPL 相关的配置选项，包括 `--enable-gpl`、`--enable-version3`、`--enable-libx264`、`--enable-libx265` 等，因此适用 GPLv3（或更高版本）。FFmpeg 的完整版权声明与精确构建配置可通过运行随附二进制查看：

```powershell
& "$env:LOCALAPPDATA\FlashRecorder\engine\ffmpeg-6.1.1\ffmpeg.exe" -version
```

本项目只负责将 gyan.dev 提供的预编译可执行文件压缩嵌入，并在首次使用时释放到本地；没有修改 FFmpeg 二进制。FFmpeg 及其包含的第三方库（例如 x264、x265 等）的版权归各自作者所有。对应源码、构建脚本及其许可由上述上游项目提供；分发本应用的二进制时，请一并保留本说明与 GPLv3 条款。

### 文件校验值

| 文件 | 字节数 | SHA-256 |
| --- | ---: | --- |
| `assets/ffmpeg.exe.gz` | 29,693,797 | `5614299AC987B70E642974C098E73FFF358CDA8F723B7D6950569F265CFAD733` |
| 释放后的 `ffmpeg.exe` | 82,797,568 | `04E1307997530F9CF2FE35CBA2CA7E8875CA91DA02F89D6C7243DF819C94AD00` |

## 闪录 FlashRecorder 自身代码

Copyright © 2026 FlashRecorder contributors。

原创源代码、界面模板与文档以 GPL-3.0-or-later 发布。由于发布的可执行文件将 GPLv3+ 的 FFmpeg 静态引擎与主程序封装在一起，整个可执行文件同样按 GPLv3-or-later 分发。你可以获取、修改并再分发它；再分发时需要保留许可与源码获取方式，并遵循 GPLv3 的相应条款。

提示音由 `src/AudioService.cs` 在运行时合成，不包含第三方录音或音乐素材。界面未使用第三方 WPF 控件库、字体文件或图标包。
