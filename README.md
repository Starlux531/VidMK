# VidMK

**Windows 内存优化与显存监测工具**　·　TechCore.SZX　·　by Jack Bluesonar

[下载 v1.0.2 便携版](https://github.com/Starlux531/VidMK/releases/download/v1.0.2/VidMK-1.0.2-win-x64.zip)　·　[版本说明](https://github.com/Starlux531/VidMK/releases/tag/v1.0.2)　·　[使用手册](docs/guide.md)

VidMK 把物理内存、系统提交量和显存占用放在同一个窗口里。长时间运行游戏、剪辑、渲染或多任务工作时，你可以观察哪个指标先接近上限，选择合适的优化方式，或把卡顿前后的变化记录到一份 CSV。

| 深色 · 星轨 | 浅色 · 软糖 |
| :---: | :---: |
| ![星轨皮肤的双环监测图和进程面板](docs/images/orbit.png) | ![软糖皮肤的双卡监测图和优化按钮](docs/images/candy.png) |

*两张界面图使用示例读数。应用提供十套皮肤，记住上次选择的外观、窗口大小和位置。*

## 界面语言 · Languages

在右上角皮肤旁的语言菜单选择语言，切换后立即生效并自动保存。首次启动会匹配 Windows 显示语言，未匹配时使用英语。

**Quick start** — Extract the entire [Windows x64 ZIP](https://github.com/Starlux531/VidMK/releases/download/v1.0.2/VidMK-1.0.2-win-x64.zip) and run `VidMK.exe` on Windows 10 or 11 with .NET Framework 4.8. Use the top-right language menu to switch languages. Click **ⓘ** in the status bar for full messages and saved recordings. **Strong** affects all running programs and can cause temporary stuttering.

简体中文 · 繁體中文 · English · 日本語 · 한국어 · Deutsch · Français · Español · Português (Brasil) · Italiano · Русский · Polski · Türkçe · Bahasa Indonesia · Tiếng Việt · ไทย · Nederlands · Українська

## 第一次使用

1. 在 [Releases](https://github.com/Starlux531/VidMK/releases/latest) 中下载文件名以 `win-x64.zip` 结尾的便携包。GitHub 另列的 `Source code` 是源码。
2. 将整个压缩包解压到同一个文件夹，双击 `VidMK.exe`。支持 64 位 Windows 10 / 11，需要 .NET Framework 4.8。日常监测可以用普通权限运行。
3. 选择「关注进程」，观察专用显存、共享 GPU 内存和系统提交量。最小化后仍会监测，双击托盘图标可恢复窗口。
4. 升级时先右键托盘图标退出旧版，再启动新版。已有设置会从 `%LOCALAPPDATA%\VidMK` 读取。

想让 VidMK 随 Windows 启动，可以勾选主界面底部的「开机自启动」。该选项默认关闭，仅对当前用户生效。下次登录后 VidMK 会在托盘监测，双击图标即可打开窗口。取消勾选即可关闭。

物理内存或专用显存使用率达到 **90%** 时，对应仪表会随皮肤变换颜色和动效。回落后自动恢复。关闭「动效」可保留静态提示。自动优化仍按你设置的物理内存阈值运行。

底栏保持单行。点击左下角 **ⓘ** 或状态文字可展开完整结果，按 Esc 或点击浮层外部即可收起。长消息、记录结果和排除设置都不会挤动监测区与优化按钮。

底部的「系统提醒」可关闭 Windows 托盘通知。窗口内的显存和系统提交量警告仍显示在状态栏，悬停可查看详情。

## 选择优化方式

| 模式 | 适用时机 | 影响范围 |
| --- | --- | --- |
| 温和优化 | 正在工作或游戏，希望减少后台常驻内存 | 分批整理低活跃度后台进程的工作集。可在「排除设置」中预览候选进程或加入保护名单。 |
| 强力优化 | 内存告急，能接受暂时卡顿 | 需要管理员授权。整理全系统工作集、请求写回修改页、清空待机缓存。前台及排除名单内的程序也会受到影响。 |

**建议先从温和优化开始。** 两种操作都针对系统内存。VidMK 会在操作约 1.5 秒后复测可用内存和专用显存，显存读数也可能随应用或驱动活动发生变化。若系统提交量持续接近上限，请先保存工作，检查仍在增长的进程。

自动优化每次启动默认关闭。开启后，温和模式要求物理内存使用率连续 10 秒达到阈值，强力模式要求连续 30 秒。默认阈值为 85%，可在主界面调整。详见[自动优化与保护规则](docs/guide.md#自动优化)。

## 记录一次卡顿

勾选「记录 CSV」，复现问题后取消勾选。在弹出的详情中点击「定位文件」即可选中本次记录。想对照卡顿时的帧提交间隔，可提前为关注进程开启「帧间隔」。此功能使用随包提供的 PresentMon，需要管理员授权。

- 每次记录只写一个 CSV，保存在 `%LOCALAPPDATA%\VidMK\Logs`。采样目标为每秒 4 次。
- 先看末行 `summary` 的关键峰值和时间，再筛选 `note` 非空的行，定位压力变化和优化结果。
- 文件开头包含 AI 诊断提示词和电脑基础配置。VidMK 不会自动上传文件。分享前请检查硬件型号、采样时间和进程 PID 等内容。

## 从源码构建

在 Windows PowerShell 中进入项目根目录，使用系统的 .NET Framework 4.8 编译器构建，无需还原 NuGet 包。

```powershell
.\build.ps1 -Stage -Test
.\build\VidMK.exe
```

测试仅对专门创建的测试子进程实际整理工作集，强力操作采用模拟结果。更多检查见[实现与验证](docs/guide.md#实现与验证)。

源码仓库不含第三方可执行文件。要启用帧间隔采集或制作完整便携包，请从 [PresentMon 2.6.1](https://github.com/GameTechDev/PresentMon/releases/tag/v2.6.1) 取得 `PresentMon-2.6.1-x64.exe`，放到 VidMK 可执行文件旁。打包时将其放在项目根目录，运行 `.\package.ps1`。脚本会核对 PresentMon 的 SHA-256，并输出便携包和校验文件。

[PresentMon 许可](PresentMon-LICENSE.txt) · [第三方声明](PresentMon-THIRD_PARTY.txt)
