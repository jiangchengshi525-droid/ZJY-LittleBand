<h1 align="center">小小乐队 · LittleBand</h1>
<p align="center">把任务栏变成舞台，让生、醒、糊、远、亮、虎陪你打字。</p>
<p align="center">
  <img alt="Windows x64" src="https://img.shields.io/badge/Windows-x64-1677CB">
  <img alt=".NET Framework 4.x" src="https://img.shields.io/badge/.NET_Framework-4.x-6444AB">
  <img alt="C# Zero-Dependency" src="https://img.shields.io/badge/C%23-Zero--Dependency-16836D">
  <a href="LICENSE"><img alt="MIT License" src="https://img.shields.io/badge/License-MIT-C06A26"></a>
</p>

![六人同屏演奏](docs/images/ensemble.png)

## 快速上场 · v6.32

在仓库首页右侧的 **Releases** 打开 v6.32，下载完整版 ZIP 并解压。双击 **LittleBand6.exe** 即可免安装运行，单独带走这一个文件也能用。

想要桌面和开始菜单快捷方式？运行 `一键安装到桌面.bat`，按 Y 添加开机自启，按 N 跳过。安装版可用 `卸载小小乐队.bat` 移除。

## 认识六位成员

| 接班顺序 | 成员 | 舞台角色 |
| :---: | :---: | --- |
| 01 | 生 | 红衬衫吉他手 |
| 02 | 醒 | 黄夹克歌手 |
| 03 | 糊 | 粉西装歌手 |
| 04 | 远 | 黑风衣歌手 |
| 05 | 亮 | 蓝白手风琴手 |
| 06 | 虎 | 蕾丝衬衫歌手 |

## 从独奏到六人合奏

右键小人打开选角面板，选 **2 人、3 人或全员 6 人** 同屏演奏。独奏时双击小人，让下一位拍肩接班。点「调顺序」可重新排队。暖白圆角 WPF 托盘菜单里还能暂停互动、切换鼠标穿透和退出。

| 选角与接班 | 托盘菜单 |
| :---: | :---: |
| ![选角](docs/images/picker.png) | ![托盘](docs/images/tray_menu.png) |

### 坐在任务栏上，也能跟着节奏演奏

拖到底边松手，六位成员都有自己的坐姿演奏和眨眼动作。敲键时音符飘起，停下来就安静陪伴。

![六人坐栏动作分解](docs/images/sitbar_anim.png)

### 拎起来，找个喜欢的角落

长按拎起，左右移动时小人随惯性摆动。靠近四边查看实时落点，松手即可坐栏或扒边探头。滚动滚轮调整大小。

![拎起姿势](docs/images/lift.png)
![四边落点实时预览](docs/images/snap_preview.png)

## 从源码一键编译

在 Windows x64 上使用 Windows PowerShell 和 .NET Framework 4.x 自带的 C# 编译器。需要系统提供 `%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe` 和 WPF 组件。无需 Visual Studio 或 NuGet 依赖。

克隆后在仓库根目录执行：

```powershell
.\小小乐队\build.ps1
```

图片和动画帧会嵌入 `小小乐队\LittleBand6.exe`。需要回归测试时，在仓库根目录执行：

```powershell
$test = Start-Process .\小小乐队\LittleBand6.exe -ArgumentList '--test' -Wait -PassThru
$test.ExitCode
```

退出码 0 表示通过。打开程序目录内的 `动作预览.html` 和测试截图即可检查动作。

## 隐私与文件安全

桌宠纯离线运行，不联网，只感应敲键节奏，不记录任何按键内容。

**把文档拖给小人会实际移走文件。** 程序逐项检查整批路径，拒绝非本地固定盘、通配符、程序自身及其上级目录，以及 Windows、桌面、文档等受保护目录本身。任一项不合格就拒绝整批操作。通过后交给 Windows 回收站处理。只投放确定不要的文件，误投请立即从托盘打开回收站检查，能否恢复取决于系统设置。

## 项目结构

```text
LittleBand-GitHub/
├── 小小乐队/           五份 C# 源码、band.ico、build.ps1
├── 音乐桌宠六人组/     六位成员主图
├── 坐栏/  顶趴/  左趴/  右趴/  拎起/
├── 站姿/  侧走/  侧走B/  接班/  回头/
├── 过渡视频帧/         每人 20 帧
├── 走路视频帧/         每人 16 帧
├── docs/images/        主页展示图
├── scripts/            安装、卸载与使用说明
└── LICENSE             MIT
```
