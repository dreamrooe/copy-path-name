# CopyPathName

Windows 右键菜单小工具：一键复制文件/文件夹的路径、名称，或同时复制路径和名称。

## 功能

选中文件、文件夹或驱动器后右键，菜单中会出现：

- **复制路径**：复制完整路径（多选时每行一个）
- **复制名称**：复制文件/文件夹名称（多选时每行一个）
- **复制路径和名称**：每个项目两行，第一行完整路径，第二行名称

在文件夹空白处或桌面空白处右键，只显示 **复制路径**（复制当前文件夹/桌面路径）。

支持多选，多选结果按选中顺序每行一个写入剪贴板。

## 使用

### 图形界面

双击 `CopyPathName.exe`，在窗口中点击「安装右键菜单」或「移除右键菜单」。

### 命令行

```cmd
CopyPathName.exe install      安装右键菜单
CopyPathName.exe uninstall    移除右键菜单
CopyPathName.exe status       查询状态（已安装返回 0，未安装返回 1）
```

安装时如果 exe 不在 `%LOCALAPPDATA%\Programs\CopyPathName\` 下，会自动复制自身到该目录并注册该路径。

## 卸载

双击 `CopyPathName.exe` 点击「移除右键菜单」，或运行 `CopyPathName.exe uninstall`。卸载只移除注册表菜单项，不删除 exe 本身。

## 兼容性

- Windows 10：菜单项直接显示在主右键菜单中。
- Windows 11：菜单项位于「显示更多选项」中。
- 依赖系统自带的 .NET Framework 4.x（Windows 10/11 默认包含）。
- exe 未做代码签名，首次运行可能触发 SmartScreen 提示，选择「仍要运行」即可。

## 构建

使用 Windows 自带的 C# 编译器（.NET Framework 4.x）：

```cmd
build.cmd
```

或手动执行：

```cmd
%SystemRoot%\Microsoft.NET\Framework64\v4.0.30319\csc.exe -nologo -target:winexe -optimize+ -r:System.Windows.Forms.dll -r:System.Drawing.dll -out:CopyPathName.exe CopyPathName.cs
```

## 文件说明

- `CopyPathName.cs`：源代码
- `CopyPathName.exe`：编译好的单文件工具（含安装、卸载、复制）
- `build.cmd`：构建脚本

## 实现说明

- 注册表位置（当前用户，无需管理员权限）：
  - `HKCU\Software\Classes\*\shell`（文件）
  - `HKCU\Software\Classes\Directory\shell`（文件夹）
  - `HKCU\Software\Classes\Directory\Background\shell`（文件夹空白处）
  - `HKCU\Software\Classes\Drive\shell`（驱动器）
  - `HKCU\Software\Classes\DesktopBackground\shell`（桌面空白处）
- 多选时 Windows 会为每个选中项各启动一次进程，程序通过临时会话文件在约 200ms 窗口内汇总所有路径后一次性写入剪贴板。
- 空白处（文件夹空白处、桌面空白处）只注册「复制路径」；文件、文件夹、驱动器注册三个菜单项。
