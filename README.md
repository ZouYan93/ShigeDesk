<div align="center">

<img src="assets/logo.png" width="82" alt="拾格标志">

# 拾格 · ShigeDesk

在 Windows 桌面整理文件、安排待办、写下日记。

[下载 Windows x64 版](https://github.com/ZouYan93/ShigeDesk/releases/latest)　·　[从源码构建](#从源码构建)　·　[反馈问题](https://github.com/ZouYan93/ShigeDesk/issues)

</div>

![拾格 1.5 的逐日月历、随手记与面板菜单](assets/month.jpg)

<sub>预览由程序绘制，使用示例图标、虚构记录和示意背景。实际文件图标来自本机 Windows，桌面保留你的壁纸。</sub>

## 开始使用

适用于 **Windows 10 / 11 x64**，需要 .NET Framework 4.8。界面语言为简体中文。

1. 从 [Releases](https://github.com/ZouYan93/ShigeDesk/releases/latest) 下载名称中含 `windows-x64` 的压缩包，完整解压到固定目录。
2. 运行 **拾格.exe**。请将 `ShigeShell.dll` 和 `ShigeIconRestore.exe` 留在同一目录。程序以普通用户权限运行，发布包未做代码签名。
3. 初次启动使用独立面板。把文件拖进常用、个人或工作分区，右键文档分区可以更换映射目录。
4. 右键任务栏托盘图标，选择 **贴到桌面**。需要随系统启动时，勾选 **登录后启动拾格**。两项均可在同一菜单关闭。

## 按天查看待办和日记

在「日记与待办」标题栏选择 **列表** 或 **月历**。首次升级保留列表，选择的模式会自动记住。

- 月历按周一到周日排成七列。每天的日期下方会显示事项标题，橙色表示待办，薄荷绿表示已完成，浅蓝色表示日记。当天有更多记录时会显示「+N」或「+」。
- 点击日期，在月历下方查看当天清单。双击日期格可添加当天的待办。点「＋ 日记」会沿用选中的日期。宽面板可在日期格内勾选，窄面板可在下方清单勾选。
- 用左右箭头翻月，「今天」返回当天，「跳转」打开日期选择。面板获得焦点后，Page Up / Page Down 或 Ctrl + 滚轮也能翻月，方向键可按天或周移动。
- 搜索和分类筛选同时作用于每日格子和当天清单。点标题栏的下载图标，选择导出当月筛选结果或全部记录，文件为 Markdown 格式。

### 在原框里搜索

点面板内的搜索框，或按 Ctrl + F，输入时即时筛选。点到其他位置或按 Enter 会保留结果并结束输入。输入时按 Esc 或点框内的 × 即可清空搜索。点菜单外的桌面、其他面板或应用窗口，主菜单和子菜单会一起收起。

![原位输入示意，使用虚构内容](assets/search.png)

## 桌面显示与通知图标

- **双击桌面空白处**可临时隐藏分区和散放图标，再次双击恢复。右键拾格通知图标，打开「双击桌面空白处」，可改成仅隐藏散放图标或关闭此功能。隐藏期间也能从设置中选择「恢复桌面图标」。图标坐标和手动关闭的面板状态都会保留。
- 使用 Win + D 或点击任务栏的「显示桌面」后，拾格检查分区层级，恢复被图标层挡住的面板。手动关闭或临时隐藏的面板维持原状态。
- 通知图标默认显示。选择「隐藏通知图标，改用桌面右键」后，可在桌面空白处点右键，选「拾格设置」。Windows 11 上可能需要打开「显示更多选项」。选择「恢复通知图标」可切回。此菜单仅写入当前用户的注册表，正常退出时移除。
- 面板「…」里的「拾格设置与退出」和命令行参数 `--settings` 也能打开设置。

## 版本更新

拾格默认每天检查一次 GitHub 正式版。首次自动检查延后一分钟。发现新版时会发出通知，点击通知或设置中的「安装更新」后下载、校验并重启拾格。隐藏通知图标时，可从首页面板的「新版」按钮或设置中安装。编辑窗口打开时，安装会暂停，完成编辑后可重新点击安装。

在「版本与更新」中可以手动检查，或关闭「每日检查更新」。自动检查通过 HTTPS 读取官方 [SHA256SUMS.txt](https://github.com/ZouYan93/ShigeDesk/releases/latest/download/SHA256SUMS.txt)，仅发送普通网络请求。更新器只替换三个运行文件，程序目录需要当前用户有写入权限。SHA-256 用于核对文件完整性，发行包未做数字签名。

## 面板管理

- **关闭一个面板**　点击右上角的 ×。保留原位置、大小和内容，下次启动仍保持关闭。
- **单独恢复**　右键托盘图标，打开「已关闭的面板」，点击想恢复的名称。
- **恢复全部**　按 Ctrl + Alt + 空格。若只想短时清空桌面，可用托盘里的「暂时隐藏面板」。
- **退出程序**　右键托盘图标，选择「退出拾格」。

## 三种桌面操作

| 想做什么 | 操作 |
| --- | --- |
| 整理文件图标 | 拖到普通分区可添加图标，原文件留在原处。跨区拖动会换组，按住 Ctrl 可保留两份引用。 |
| 管理一个文件夹 | 映射区显示真实目录。拖到空白处会复制到当前目录，拖到子文件夹图标会复制到该子目录。按住 Shift 可请求移动，以拖动提示为依据。 |
| 记录一天 | 将日记与待办放在同一条日期时间线上。点击方框切换完成状态，按文字或日期搜索，导出 Markdown。 |

拖动标题栏可移动分区，双击可折叠，拖动右下角可调尺寸。右键或点击「…」打开菜单。「面板与布局」中可以重命名、锁定、折叠、新建分区或映射文件夹。「分区色彩」会展示可选色样。

![桌面分区与文件夹映射示意（1.3.2）](assets/preview.jpg)

### 选中状态与日期选择

点击分区空白、其他面板或应用外部时，旧选区会清除。按住 Ctrl 加选，按住 Shift 连选。拖动选区时保持多选。

列表的「日期」按钮可打开日期选择器，日期下方的小圆点表示当天有记录。选择器支持滚轮换月、方向键选日、Enter 确认。点到外面或按 Esc 会关掉选择器并保留当前筛选。点击日期标签旁的 × 可查看全部日期。随手记也使用同一款日期选择器，切换待办与日记时会保留草稿。

![列表和日期选择器示意（1.4）](assets/journal.jpg)

| 快捷键 | 用途 |
| --- | --- |
| Ctrl + Alt + J | 新建记录 |
| Ctrl + Alt + 空格 | 恢复全部面板，桌面模式下会最小化其他窗口 |
| Ctrl + F | 搜索当前分区或日记 |
| Ctrl + Enter | 在编辑窗口中保存 |
| Enter / Shift + Enter | 待办模式下保存 / 换行 |
| Alt + F4 | 关闭当前面板或编辑窗口 |
| Ctrl + A / C / V | 在文件分区中全选、复制、粘贴 |
| F5 | 刷新文件分区 |
| Esc | 清除选择或退出框选 |

## 桌面模式说明

拾格使用 WinForms 和 Windows Shell，依赖 Explorer 的窗口层级。桌面可见时，程序核对面板绘制结果，随后尝试隐藏已经分组的原图标，在空白区域保留 Windows 自带的框选、右键和拖动。

- **启用时可能调整图标坐标**，以避开分区。首次调整前的坐标保存在 `desktop-positions.json`。退出时恢复图标显示区域，部分坐标会保留调整后的值。
- **Windows 全选可能包含已隐藏的桌面图标。** 使用系统删除或移动操作前，请核对所选项目。在普通分区中选择“从分区移除”可保留原文件。
- 目前按主显示器尺寸布局。Windows 自动排列图标、可用空位不足或 Explorer 版本差异均可能影响显示。若看到重叠的图标，请从托盘选择“解除固定并显示原图标”。
- `ShigeIconRestore.exe` 在启用图标裁剪时等待主进程。主进程异常退出时，辅助程序尝试恢复 Windows 图标区域。
- 映射区最多展示前 5000 项。文件复制与移动由系统执行。目录变更会触发刷新。

## 数据与卸载

日记、待办、路径与布局以本地明文保存在 `%LOCALAPPDATA%\ShigeDesk`。主文件为 `desk.json`，上一版保存在 `desk.json.bak`。备份时请退出拾格并复制整个数据目录。程序没有云同步或遥测模块。拾格按需使用 Windows 原始输入通知，判断选区、搜索框、菜单和日期选择器外的点击。开启空白处双击功能时，在桌面活动或图标临时隐藏期间也会使用该通知。点击信息仅用于本地界面状态判断，未写入文件。

手动升级时请从设置退出，替换三个运行文件后启动。卸载时关闭“登录后启动拾格”，退出程序后移除程序目录。数据目录单独保留。提交问题时请遮盖个人文件名、路径和日记内容。

## 从源码构建

在 Windows x64 环境安装 .NET Framework 4.8 和 64 位 MinGW-w64。确认 `gcc.exe` 与 `g++.exe` 位于 PATH。编译脚本使用 .NET Framework 自带的 C# 编译器。

```powershell
.\build.cmd
.\build.cmd test
```

产物位于 `release\`。测试需要有 Explorer 的交互式 Windows 会话，在临时目录验证文件复制、移动与重名处理，并读取桌面网格。测试程序使用独立配置，未对真实桌面执行拖动。运行 `.\build.cmd windows` 可额外验证窗口失焦、日期选择和编辑取消。此测试还会在 100%、125%、150%、200% 缩放下检查按钮背景与菜单尺寸，并用独立窗口模拟图标遮挡与恢复。功能测试会在临时目录验证升级和回滚，在当前用户的独立测试项验证右键命令，结束时清理。发布时仅使用三个运行文件，排除测试程序。

| 源码 | 职责 |
| --- | --- |
| `src/DeskApp.cs`、`src/Tile.cs`、`src/Glass.cs` | 面板、托盘、快捷键、透明绘制 |
| `src/Files.cs`、`src/FolderView.cpp` | 多选、拖放预览、文件操作、Shell 桌面视图 |
| `src/NativeDesk.cs`、`src/Restore.c` | 图标位置、显示区域及异常退出恢复 |
| `src/Workspace.cs`、`src/Store.cs` | 搜索、Markdown 导出与本地保存 |
| `src/Dismissal.cs`、`src/DesktopVisibility.cs` | 外部点击、桌面层级及临时隐藏 |
| `src/SettingsEntry.cs` | 当前用户的桌面设置菜单 |
| `src/UpdateChecks.cs`、`src/UpdatePackage.cs` | 检查版本、校验、替换和回滚 |
| `src/MonthView.cs`、`src/DeskMenu.cs` | 每日事项、翻月、当月导出范围及菜单样式 |
| `src/CalendarFlyout.cs`、`src/Editor.cs`、`src/InlineSearch.cs` | 月历、随手记与搜索 |
| `verify/Check.cs`、`verify/WindowCheck.cs` | 功能测试和窗口交互测试 |

## 参考资料

桌面窗口管理的设计参考了 [Rainmeter](https://github.com/rainmeter/rainmeter/blob/master/Library/Skin.cpp)、[PecoFence](https://github.com/DayuanJiang/PecoFence/blob/0f8f73ee54eeeb8d323729e627d461e1d4c7e0ad/crates/platform/src/desktop.rs)、[DeskBox](https://github.com/Tianyu199509/DeskBox/blob/e9185f35ac2e4dd3f5a1145c274aa07eca0e4335/src/DeskBox/Services/DesktopLayerBeddingPolicy.cs) 和 [zsdesk](https://github.com/qiu7824/zsdesk/blob/4b637041618352e26679d19ed2a4c84661e8fbc4/crates/zsdesk-app/src/desktop/host.rs)。Windows 开发文档见 [IFolderView2](https://learn.microsoft.com/windows/win32/api/shobjidl_core/nn-shobjidl_core-ifolderview2) 和 [IDragSourceHelper](https://learn.microsoft.com/windows/win32/api/shobjidl_core/nn-shobjidl_core-idragsourcehelper)。

## 发行包约定

正式发行版标签形如 `v1.6.0`。将三个运行文件、LICENSE 和使用说明放进 ZIP 根目录下的 `ShigeDesk/` 文件夹。发布 `ShigeDesk-v1.6.0-windows-x64.zip` 和 `SHA256SUMS.txt` 时，使用对应的版本号。校验文件仅一行，由 64 位小写十六进制 SHA-256 值、两个半角空格和 ZIP 文件名组成，使用无 BOM 的 ASCII 或 UTF-8。将正式版设为 Latest，并提供同一标签的完整源码。自行分发修改版时，请更改 `UpdatePackage.cs` 中的发布地址或关闭更新。

## 许可证

Copyright © 2026 ZouYan93. 本项目采用 [GNU General Public License v3.0 only](LICENSE)，SPDX 标识为 `GPL-3.0-only`。分发修改版时须遵守 GPL 第 3 版的条款，包括向获得程序的用户提供对应源码。程序按现状提供，详见许可证中关于担保和责任的条款。
