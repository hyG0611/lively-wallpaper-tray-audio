# Lively Wallpaper · 托盘音量控制

在 Lively 原有的托盘菜单里开关壁纸声音、调节音量，并在取消静音时恢复上一次的音量。

**C# · .NET 9 · Windows Forms · Windows x64**

[查看本次改动](https://github.com/hyG0611/lively-wallpaper-tray-audio/commit/50f2652a0e9f4384573a85380fc864a2abc85342) · [交互测试](tests/TrayAudio/Program.cs) · [上游功能建议 #3372](https://github.com/lively-community/lively/issues/3372)

## 为什么把音量放进托盘

开启「仅在桌面播放声音」后，打开设置窗口就可能让壁纸静音，调节音量时很难判断实际效果。现在可以从原有的托盘图标直接操作，调完回到桌面试听。静音时动画仍可继续播放，系统音量和其他应用的声音保持不变。

## 实现

| 交互 | 实现位置 |
| --- | --- |
| 右键打开 Lively 菜单 | [Systray.cs](src/Lively/Lively/Services/Systray.cs#L92) 使用 `ToolStripControlHost` 承载控件，沿用现有的 `NotifyIcon`。 |
| 在设置中改变音量后再打开菜单 | [Sync](src/Lively/Lively/Services/MusicControls.cs#L95) 重新读取 `AudioVolumeGlobal`，同步控件数值和菜单主题。 |
| 拖动 0–100% 滑块 | [Set](src/Lively/Lively/Services/MusicControls.cs#L106) 即时更新内存中的音量，[EndDrag](src/Lively/Lively/Services/MusicControls.cs#L150) 在拖动结束时提交一次，避免每次移动鼠标都写入配置文件。 |
| 静音后重新启动 | [Commit](src/Lively/Lively/Services/MusicControls.cs#L118) 单独保存静音前的非零音量，再次开启时可恢复。 |

控件复用 Lively 的播放策略，继续遵守仅桌面播放和全屏暂停设置。

## 运行测试

在 Windows 上安装 .NET 9 SDK 后，从仓库根目录运行以下命令。

```powershell
dotnet run --project tests/TrayAudio/TrayAudio.csproj -c Release
```

测试项目直接编译控件源码，通过内存变量模拟 Lively 的音量设置。测试覆盖菜单挂载、拖动与保存次数、静音记忆、音量边界、外部设置同步和深浅色绘制。测试不需要安装 Lively，也不会改动实际的壁纸或音量。

## 构建核心项目

```powershell
dotnet build src/Lively/Lively/Lively.csproj -c Release -p:Platform=x64 -r win-x64 --no-self-contained
```

这条命令构建桌面核心项目。完整桌面应用还需要 WinUI 前端及播放器插件，详见[上游构建说明](https://github.com/lively-community/lively/wiki/Building)。本仓库保留 2.2.1.0 的依赖版本以便复现改动。NuGet 审核对其中的 Magick.NET-Q8-AnyCPU 14.8.1 给出了安全警告，部署前请先评估并更新依赖。

## 来源与许可

本项目是 hyG0611 基于 [Lively Wallpaper v2.2.1.0](https://github.com/lively-community/lively/tree/6860a4093fc50058c4815908658a4391c4449935) 的个人二次开发，沿用 [GPL v3](LICENSE)。原始代码归 rocksdanister 及上游贡献者所有。首个提交保留上游源码快照，后续提交单独记录 AI 辅助实现的托盘功能和测试。仓库不含壁纸包、音轨、用户配置或编译产物。
