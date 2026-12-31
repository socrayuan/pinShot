<p align="center">
  <img src="docs/images/icon.png" width="72" height="72" alt="">
</p>

<h1 align="center">pinShot</h1>

<p align="center">
  Windows 截图工具 · 置顶贴图 · 一键复制 · 本地文字识别
</p>

<p align="center">
  <a href="https://github.com/socrayuan/pinShot/releases/download/v2.0.0/PinShot-Windows.zip"><strong>下载 Windows 版 v2.0.0</strong></a> ·
  <a href="https://github.com/socrayuan/pinShot/releases">所有版本</a> ·
  <a href="docs/cli.md">命令行手册</a> ·
  <a href="#从源码构建">从源码构建</a>
</p>

## 快速开始

适用于 **Windows 10 / 11 x64**，需要 .NET Framework 4.8。解压 `PinShot-Windows.zip`，双击 `PinShot.exe` 即可启动，无需安装或管理员权限。
完全离线运行，无需注册，无广告，无遥测。截图与 OCR 识别均在本地完成，pinShot 不上传任何截图或识别内容。

| 想做什么 | 默认快捷键 | 操作结果 |
| --- | --- | --- |
| 边看截图边工作 | <kbd>Ctrl</kbd> + <kbd>Alt</kbd> + <kbd>A</kbd> | 框选后将截图置顶，同时复制原图 |
| 把截图发到聊天窗口 | <kbd>Alt</kbd> + <kbd>Shift</kbd> + <kbd>A</kbd> | 框选后只复制图片，按 <kbd>Ctrl</kbd> + <kbd>V</kbd> 粘贴 |
| 从截图中复制文字 | <kbd>Ctrl</kbd> + <kbd>T</kbd> | 先单击一张贴图，识别完成后粘贴文字 |

按住鼠标左键拖出选区，松开完成截图。右键或按 <kbd>Esc</kbd> 取消。需要截取所有显示器时，右键单击托盘里的取景框图标，选择「全屏截图并贴图」。

## 用贴图对照内容

填表时，把参考资料截下来，拖到表单旁边。切换窗口后，贴图仍然置顶。用滚轮放大看不清的字，再按 <kbd>Ctrl</kbd> + <kbd>T</kbd> 提取文字。识别和复制图片都使用原图，缩放不会改变内容。

| 操作 | 方法 |
| --- | --- |
| 移动或缩放 | 按住左键拖动，滚动滚轮缩放 |
| 恢复原始大小 | 右键选择「恢复原始大小」 |
| 再次复制图片 | 单击贴图后按 <kbd>Ctrl</kbd> + <kbd>C</kbd>，或右键选择「复制原图」 |
| 关闭一张贴图 | 双击贴图，或选中后按 <kbd>Esc</kbd> |
| 关闭全部贴图 | 在齿轮菜单中单击「桌面贴图」，核对数量后确认。也可使用托盘菜单 |

> **截图与隐私**<br>
> pinShot 不会自动把截图保存到磁盘。关闭贴图后无法从程序中恢复，需要留存时请先粘贴到其他应用保存。截图时主窗口会隐藏，选区内已有的贴图仍会被截入。OCR 由 Windows 在本机完成，pinShot 不上传图片或识别结果。剪贴板历史和跨设备同步由 Windows 设置控制。

## 自定义快捷键和启动方式

<p align="center">
  <img src="docs/images/toolbar.png" width="164" alt="pinShot 冰雪白工具条，依次为截图并贴图、仅截图、设置，右侧上方是最小化，下方是隐藏到托盘">
  &nbsp;
  <img src="docs/images/clipboard-recording.png" width="164" alt="正在录入仅截图快捷键，第二个图标显示淡黄色发光描边">
</p>

- **查看和修改快捷键**　悬停在带鼠标指针的虚线框「截图并贴图」或空虚线框「仅截图」上，查看当前快捷键。单击图标后，淡黄色发光描边表示正在录入。按下新组合即保存，按 Esc 或再次单击取消。两组快捷键必须不同，输入无效时保留原组合。
- **设置菜单**　单击齿轮后，1 秒内将指针移入菜单。指针离开设置菜单和子菜单约 0.3 秒后，菜单会自动收起。使用键盘浏览菜单时，指针静止不会触发收起。
- **桌面贴图**　「桌面贴图」右侧显示数量，有贴图时可单击并确认全部关闭。
- **开机启动**　在「设置 → 开机启动」中选「开」或「关」，勾号表示当前状态。默认关闭。开启后下次登录 Windows 时程序进入托盘。移动程序目录后，请在新位置重新开启。
- **移动、最小化和退出**　拖动工具条左侧留白可移动窗口。右上角横线用于最小化。右下角 × 或 Alt + F4 将工具条隐藏到系统托盘，已有贴图和快捷键继续可用。单击托盘图标或再次运行 `PinShot.exe` 可恢复工具条。要完全退出，请选「设置 → 退出程序」，有贴图时会先请你确认。

<p align="center">
  <img src="docs/images/settings.png" width="242" alt="设置菜单包含桌面贴图、开机启动和退出程序，开机启动子菜单中已勾选关">
</p>

<details>
<summary>可用的按键和配置文件位置</summary>

字母和主键盘数字需搭配 Ctrl 或 Alt，也可以加 Shift。F1–F11、F13–F24 和 PrintScreen（PrtSc）可单独使用或加修饰键。按 Esc 取消录入，按 Tab 取消并移到下一项。可用 Tab 或 Shift + Tab 移动焦点，按空格操作选中的按钮。用方向键浏览菜单，按 Enter 确认。

升级时会保留原有快捷键。若「截图并贴图」已经占用 Alt + Shift + A，「仅截图」在首次配置时会改用 Ctrl + Alt + C。

| 模式 | 首选位置 | 首选位置不可写时，保存在程序目录 |
| --- | --- | --- |
| 截图并贴图 | `%LOCALAPPDATA%\PinShot\hotkey.txt` | `PinShot.<用户 SID>.hotkey.txt` |
| 仅复制截图 | `%LOCALAPPDATA%\PinShot\hotkey.clipboard.txt` | `PinShot.<用户 SID>.hotkey.clipboard.txt` |

每组独立读取最近修改的有效配置。移动程序时请一并移动程序目录中的配置文件。若两处都不可写，新组合仅本次运行有效。恢复写入权限后，重新录入同一组合即可保存。

</details>

## 常见问题

**按快捷键没有反应？** 悬停在相应的虚线框图标上查看提示。若快捷键已被占用，换一个组合，或从托盘菜单启动框选。Windows 安全桌面或受保护的画面可能无法截取。

**识别不出中文？** 在 Windows「设置 → 时间和语言」中检查中文语言选项和文字识别组件。pinShot 优先使用用户语言列表中可用的 OCR 语言。请用清晰的原图识别，并对照原图核实重要内容。

**粘贴出来的内容没变？** 识别期间关闭贴图会丢弃结果。如果未识别到文字，或识别期间复制了其他内容，pinShot 会保留剪贴板现有内容。剪贴板忙时，可在贴图上重试「提取文字」或「复制原图」。仅复制模式需要重新截图。

<details>
<summary>托盘图标或开机启动异常</summary>

先检查任务栏的隐藏图标。程序会在任务栏重建后尝试恢复图标。若 Windows 拒绝注册，程序会保留主窗口，可先最小化。若从工作区运行时出现错误 5，可以把压缩包解压到 `%LOCALAPPDATA%\Programs\pinShot` 后重试。

开机启动只影响当前用户。启动快捷方式名为 `PinShot.lnk`。新版可识别旧版启动项，查询时保留原文件，重新选择「开」后会更新名称。写入失败时，若出现「通过 Windows 确认」，可按提示重试。程序不会覆盖其他软件的同名快捷方式。若已开启但登录后没有运行，请检查 Windows 的「启动应用」设置。选择「关」不会退出当前进程。

</details>

## 命令行与自动化

压缩包中的 `pinshot-cli.exe` 可查询状态、截图、管理贴图和识别文字。在解压目录打开 PowerShell，启动主程序后运行以下示例，查看当前贴图及其编号。查询不会改动剪贴板。

```powershell
.\pinshot-cli.exe help
$state = .\pinshot-cli.exe status | ConvertFrom-Json
if (-not $state.ok) { throw $state.error.code }
$state.result.pins | Select-Object id, imageWidth, imageHeight, zoom, ocrStatus
```

每条命令返回一行 UTF-8 JSON。完整的命令、示例、退出码及错误处理见 [命令行手册](docs/cli.md)。

## 从源码构建

先退出正在运行的 pinShot，再从项目根目录运行 PowerShell。构建脚本使用 Windows 自带的 .NET Framework 64 位 C# 编译器和 WinMetadata，无需下载外部包或另装 Windows SDK。

```powershell
.\build.ps1
.\bin\PinShot.exe
```

主程序和命令行工具输出到 `bin\`。仅使用图形界面时，单独运行 `PinShot.exe` 即可。

<details>
<summary>运行测试</summary>

在交互式 Windows 桌面上执行。先退出主程序，尤其是运行单实例和托盘测试之前。

| PowerShell 命令 | 检查内容 |
| --- | --- |
| `.\obj\Tests.exe` | 截图、贴图、双快捷键、OCR 流程、配置回退及面板交互，在 `obj\` 生成预览图 |
| `.\obj\Tests.exe --ocr-test` | 用合成图片和空白图验证 Windows OCR，需要英文识别组件 |
| `.\obj\Tests.exe --tray-test` | 测试托盘注册、恢复和任务栏重建，需要可用的系统托盘 |
| `.\tests\Smoke.ps1` | 启动实际程序，检查 CLI、单实例、状态、错误处理和退出 |

窗口测试会短暂显示测试表单并截取其中的纯色色块。默认测试用模拟剪贴板检查失败路径，用 `obj\` 下的临时文件验证启动项，不修改实际启动文件夹。

</details>
