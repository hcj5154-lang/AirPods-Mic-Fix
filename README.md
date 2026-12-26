<img src="assets/icon.png" width="80" alt="">

# AirPods Mic Fix

[English](README.en.md) · Windows 11 · 中文 / English · MIT

**AirPods 还显示已连接，语音输入却说到一半就停了？** 如果播放音乐时麦克风能正常工作，暂停播放后又断音，可以试试这个小工具。它在应用使用 AirPods 麦克风时向同一副耳机播放静音，帮助 Windows 保持音频通道。

**[下载 Windows 免安装版 ZIP](https://github.com/hcj5154-lang/AirPods-Mic-Fix/releases/latest/download/AirPodsMicFix-windows.zip)**　·　[单独下载 EXE](https://github.com/hcj5154-lang/AirPods-Mic-Fix/releases/latest/download/AirPodsMicFix.exe)　·　[版本说明与校验文件](https://github.com/hcj5154-lang/AirPods-Mic-Fix/releases/latest)

## 第一次使用

1. 在 Windows 里连接 AirPods。进入「设置 → 系统 → 声音」，确认输入和输出都能看到这副耳机。请保留蓝牙设备名中的 `AirPods`。
2. 把 ZIP 解压到固定文件夹，双击 `AirPodsMicFix.exe`。程序在任务栏右下角运行，没有主窗口。看不到麦克风图标时，展开隐藏的托盘图标。
3. 保持「自动」模式，打开常用的语音输入或会议软件，选择 AirPods 麦克风，连续说 20 秒。图标从蓝色变绿表示静音播放已启动，应用释放麦克风约两秒后恢复蓝色。

图标变绿只说明播放通道已打开。请用语音转写结果或通话对方的反馈确认收音是否连贯。

## 右键菜单

| 选项 | 用途 |
| --- | --- |
| 自动 | 默认模式。只有应用在使用耳机麦克风时才保持输出。 |
| 持续保持输出 | 提前打开静音播放，适合自动模式下开头仍丢字的情况。耳机耗电可能增加。 |
| 暂停 | 暂停保持输出和默认设备恢复。双击图标可在暂停与自动之间切换。 |
| 丢失默认设备时尝试恢复 | 默认关闭，本次运行有效。仅在唯一可用的输入、输出属于同一副 AirPods，且 Windows 连续多次找不到任何默认音频设备时，尝试重新选中耳机的常规播放输出。 |
| 登录时启动 | 默认关闭。勾选后写入当前用户的 Windows 启动项，下次登录以自动模式启动。 |
| 退出 | 关闭程序和静音播放。 |

## 适用范围与隐私

- 面向 Windows 11 x64，使用 .NET Framework 4.8 和 Windows 自带音频接口。原型在一台使用 AirPods Pro 的电脑上验证过，其他型号和驱动组合的效果可能不同。
- 工具读取本机音频端点信息和麦克风会话的活动状态。它不打开录音流，不保存语音，不联网，也不更改系统音量或驱动。
- 使用蓝牙麦克风时，音质仍可能切换到通话模式。耳机真正断开蓝牙、没电或被另一台设备接管时，请先重新连接。配对和重连可参考独立项目 [轻连](https://github.com/hcj5154-lang/QingLian-AirPods)。
- 同时连接多副耳机时，请将同一副 AirPods 设为默认输入和输出。无法唯一匹配时，程序会等待。若只需解决麦克风断音，保持默认设备恢复关闭即可。
- 默认设备恢复使用未公开的 Windows 接口，部分系统可能不支持。恢复后若应用仍收不到声音，请重新选择麦克风或重新开始语音输入。
- 移动或删除程序之前，先取消「登录时启动」，再点「退出」。删除解压的文件即可，蓝牙配对会保留。

## 校验和构建

发布的 EXE 未做代码签名。可在下载目录运行以下 PowerShell 命令，与同一版本发布页的 `SHA256SUMS.txt` 核对。

```powershell
Get-FileHash .\AirPodsMicFix-windows.zip -Algorithm SHA256
```

在 64 位 Windows 上下载源码并解压，从项目根目录运行以下命令。构建脚本调用系统自带的 C# 编译器，运行模拟测试，将可执行文件、ZIP 和校验文件写入 `dist`。无需 NuGet 或 Visual Studio。

```powershell
.\build.ps1
.\dist\AirPodsMicFix.exe
```

命令行支持 `--auto`、`--always`、`--pause` 和 `--exit`。重复运行会控制已有实例。使用 [Issues](https://github.com/hcj5154-lang/AirPods-Mic-Fix/issues) 反馈问题时，建议注明 Windows 版本、耳机型号、使用的应用和复现步骤。请遮盖姓名、蓝牙地址和设备编号。

[MIT 许可证](LICENSE) · 独立社区项目，与 Apple 或 Microsoft 无隶属关系。
