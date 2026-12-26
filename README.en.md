<img src="assets/icon.png" width="80" alt="AirPods Mic Fix">

# AirPods Mic Fix

[中文](README.md) · English · v1.0.0 · MIT

If your AirPods microphone cuts out during calls or dictation on Windows 11, keeping playback active may help. This free, portable tray app sends silence to the same AirPods through WASAPI while another app uses their microphone.

The app runs offline and checks Windows audio session status. It never captures sound or changes your volume or mute settings. This workaround has been tested with AirPods Pro on one Windows 11 PC. Results may vary across Bluetooth adapters and drivers.

## Get started

1. [Download the Windows ZIP](https://github.com/hcj5154-lang/AirPods-Mic-Fix/releases/latest/download/AirPodsMicFix-windows.zip). It includes the app, both guides and the MIT license. The executable is unsigned. To check your download, compare `Get-FileHash .\AirPodsMicFix-windows.zip` in PowerShell with `SHA256SUMS.txt` on the [latest release](https://github.com/hcj5154-lang/AirPods-Mic-Fix/releases/latest).
2. Connect your paired AirPods. In **Settings → System → Sound**, check that they appear under both **Input** and **Output**. Their name must include `AirPods` for automatic detection.
3. Extract the ZIP and run `AirPodsMicFix.exe`. Start a call or dictate a few sentences. The microphone icon in the system tray turns green while silent playback is active.

Windows 11 x64 includes the required .NET Framework 4.8 or later. No installation or administrator access is required. The tray menu follows your Windows display language and supports English and Chinese.

## Controls

Right-click the tray icon or run `AirPodsMicFix.exe` with one of these options.

| Tray menu | Command | Effect |
| --- | --- | --- |
| Auto (default) | `--auto` | Keeps playback active during microphone use and for about two seconds afterward. |
| Always | `--always` | Keeps playback active while connected. Uses more battery. |
| Pause | `--pause` | Stops silent playback and suspends recovery. |
| Exit | `--exit` | Closes the app. |

**Restore missing defaults** is off by default and applies only until you exit. After repeated checks confirm the AirPods are the only active input and output and all Windows default audio roles are missing, the app tries to set the AirPods as the default console output. Windows may restore other roles too.

**Start at sign-in** optionally adds an entry to your account’s `HKCU\Software\Microsoft\Windows\CurrentVersion\Run` key. It starts the app in Auto mode. To remove the app, uncheck this option, choose **Exit**, then delete the extracted folder.

## Troubleshooting

- **Waiting for one AirPods pair** — Disconnect any other AirPods, check the device name and reconnect.
- **The microphone still cuts out** — Select the AirPods microphone in your calling app and try **Always** before starting the call. If Bluetooth disconnects entirely, silent playback cannot reconnect it.

## Build from source

Run `.\build.ps1` from the repository root in Windows PowerShell. The script uses the .NET Framework C# compiler, runs the tests and writes the executable, ZIP and checksums to `dist\`.
