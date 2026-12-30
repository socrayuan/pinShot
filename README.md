# pinShot

Windows 10 / 11 x64 桌面截图工具，使用 .NET Framework 4.8。解压后双击 `PinShot.exe` 即可使用。源码目录里的可执行文件在 `bin` 下。主程序可以单独运行，不需要管理员权限。

## 使用

圆角设置面板提供两组独立快捷键。点击对应行的键帽或铅笔即可修改，也可以按 Tab 或 Shift + Tab 移动焦点，按空格操作当前按钮或开关。

1. **截图并贴图** 默认使用 Ctrl + Alt + A。框选后会创建置顶贴图，并复制原图。旧版的自定义快捷键会保留。
2. **仅复制截图** 默认使用 Alt + Shift + A。框选后只复制到 Windows 剪贴板，不创建贴图、不写图片文件，也不关闭已有贴图。按 Ctrl + V 粘贴。如果第一组已使用该默认键，第二组首次使用 Ctrl + Alt + C。两组不能设成相同的键。
3. 左键拖动贴图，滚轮缩放。右键选择「提取文字」，或点一下贴图后按 **Ctrl + T**，识别成功后按 Ctrl + V 粘贴文字。右键还可复制原图、恢复原始大小或关闭。Ctrl + C 仍复制原图，双击或 Esc 关闭。贴图不自动保存到磁盘，关闭后无法从本程序恢复。剪贴板内容由 Windows 管理。
4. 录入时直接按下组合键。界面中的 PrtSc 代表 PrintScreen。输入有误时，可按提示直接重试。Esc 取消，Tab 取消并移到下一个控件。支持 Ctrl 或 Alt 搭配字母或主键盘数字，可加 Shift。也支持 F1–F11、F13–F24 和 PrintScreen，可带修饰键。系统或其他程序占用时请改用其他组合。更换失败会保留原快捷键。
5. 截图时主窗口会隐藏，桌面上的旧贴图仍会被截入。关闭主窗口也会保留托盘程序。点击托盘图标或再次运行程序即可打开主窗口。点「退出程序」会关闭所有贴图并释放快捷键。
6. 「开机启动」默认关闭。开启后，当前用户登录 Windows 时会自动运行程序并进入托盘。关闭开关只取消以后的登录启动，不退出当前进程。
7. 桌面有贴图时，通过主窗口或托盘选择「全部关闭」或「退出程序」，窗口底部会显示受影响的贴图数量。确认后才执行。按 Esc 或点「取消」保留贴图。没有贴图时，「暂无贴图」会替代关闭按钮。

按住左键拖动框选，松开完成，右键或 Esc 取消。右键点击托盘里的蓝色取景框图标，可选择两种框选方式或「全屏截图并贴图」。全屏包括所有显示器。图标也可能位于任务栏的隐藏图标菜单内。

托盘在启动、隐藏窗口和任务栏重建时检查注册，并定期恢复。若 Windows 拒绝注册，程序会保留设置窗口，可先最小化。若工作区运行的程序返回错误 5，请将发布包解压到普通的当前用户程序目录，例如 `%LOCALAPPDATA%\Programs\pinShot`，从那里启动。无需关闭系统安全功能。

## 贴图提取文字

使用「截图并贴图」创建贴图后即可提取。PinShot 用 Windows 自带的 OCR 在本机识别原图，保留识别出的换行。拖动、缩放和其他窗口遮挡都不影响识别，图片和文字不会上传。提取后贴图保留，贴图上会短暂提示复制结果。

识别期间可以继续操作。关闭这张贴图会丢弃结果。如果没有识别出文字，或检测到剪贴板内容已更改，程序会保留原有剪贴板内容。剪贴板忙时可稍后再按 Ctrl + T。

优先使用 Windows 用户语言偏好中的可用 OCR 语言，否则使用首个可用的识别语言。无法识别中文时，请在 Windows 的「设置 → 时间和语言」中检查中文语言选项和文字识别组件。结果受字体、分辨率和语言包影响，重要内容请对照原图核实。

## 设置与权限

快捷键优先保存到 `%LOCALAPPDATA%\PinShot\hotkey.txt`。如果该位置无法写入，程序会尝试在可执行文件旁保存 `PinShot.<用户 SID>.hotkey.txt`。仅复制模式分别使用同目录的 `hotkey.clipboard.txt` 和 `PinShot.<用户 SID>.hotkey.clipboard.txt`。重启时每组独立使用最近修改的有效配置。移动程序时请一并移动便携配置文件。两个位置都不可写时，新快捷键仍会立即生效，界面会提示「仅本次运行有效」。恢复写入权限后点击键帽，再次按下该组合即可重试。

先把程序放到长期使用的位置再开启自启动。程序通过当前用户的 Windows 启动文件夹管理「浮光截图.lnk」，目标为当前程序，参数为 `--tray`。如果直接写入失败且出现「通过 Windows 确认」，点击它可通过 Windows 文件操作对话框重试。Windows 仍可能因权限或策略拒绝操作，此时程序会提示失败。移动程序后可从新位置重新开启。不会覆盖其他软件的同名快捷方式。若系统设置里单独禁用了该启动项，请在 Windows 启动应用设置中检查。

若剪贴板忙，软件会重试。失败后贴图模式可右键选择「复制原图」，仅复制模式需重新截图。系统安全桌面和受保护的画面可能无法截取。

## 自动化

在当前交互登录会话内运行。命令行与图形界面使用相同的截图、贴图和快捷键逻辑，通过限制为本机同一用户和会话的命名管道通信。没有网络监听服务。命令会实际改变当前用户的窗口、快捷键和剪贴板，截图前请确认区域内没有不应复制的内容。

以下 PowerShell 示例在可执行文件所在目录运行。进程已启动时可直接调用命令。每条命令输出一行 UTF-8 JSON，退出码 0 表示请求成功，1 表示业务错误或程序未启动，2 表示通信异常。

```powershell
Start-Process .\PinShot.exe
$cli = '.\pinshot-cli.exe'
& $cli help
$state = & $cli status | ConvertFrom-Json
if (-not $state.ok) { throw $state.error.code }
$state.result | Select-Object hotkey, hotkeyActive, hotkeyStorage, clipboardHotkey, clipboardHotkeyActive, clipboardHotkeyStorage, trayRegistered, trayLocated, trayError, startupState, editingHotkey, pendingAction, pendingStartup, pins
& $cli hotkey 'Ctrl+Shift+G'
& $cli hotkey clipboard 'Alt+Shift+A'
& $cli tray repair
& $cli capture clipboard 100 100 480 300
$shot = & $cli capture 100 100 480 300 | ConvertFrom-Json
if (-not $shot.ok) { throw $shot.error.code }
$id = $shot.result.pin.id
if (-not $shot.result.copied) { Write-Warning $shot.result.copyStatus }
& $cli move $id 220 160
& $cli zoom $id 75
& $cli copy $id
$ocr = & $cli ocr $id | ConvertFrom-Json
if ($ocr.ok) { $ocr.result.text } else { Write-Warning $ocr.error.code }
& $cli ocr $id copy
& $cli close $id
```

| 命令 | 作用与返回值 |
| --- | --- |
| `help` | 列出命令，无需启动主程序 |
| `status` | 返回快捷键、注册结果、配置来源、开机启动状态、主窗口可见及最小化状态、框选进度、上次复制结果、虚拟桌面与显示器边界、当前贴图列表 |
| `show` / `hide` / `minimize` | 显示、隐藏到托盘或最小化主窗口，返回状态 |
| `hotkey Ctrl+Alt+A` | 注册并尝试保存快捷键，返回状态。请同时检查 `hotkeyActive` 和 `hotkeyStorage` |
| `hotkey clipboard Alt+Shift+A` | 单独设置仅复制快捷键。返回 `clipboardHotkey`、`clipboardHotkeyActive` 和 `clipboardHotkeyStorage`，含义与贴图快捷键相同 |
| `tray repair` | 检查并重新注册缺失的托盘图标，返回状态。失败时返回 `tray_unavailable`，可用 `show` 找回窗口 |
| `capture clipboard select` | 启动仅复制框选。返回 `selecting` 和 `mode`，轮询 `status` 判断结果 |
| `capture clipboard full` / `capture clipboard X Y WIDTH HEIGHT` | 全屏或指定区域仅复制，成功返回尺寸和复制结果，不产生贴图 |
| `startup on` / `startup off` | 为当前用户开启或关闭登录自启动，返回状态。重复调用不会重复创建快捷方式 |
| `startup on confirm` / `startup off confirm` | 显式请求 Windows 文件操作界面处理启动项，可能需要用户确认。仅在交互桌面使用，客户端最多等待 180 秒 |
| `capture select` | 启动交互框选，立即返回 `selecting`。轮询 `status`，查看 `lastSelection` 和 `lastSelectedId` |
| `cancel` | 取消当前框选、快捷键录入或关闭确认，返回状态。无待取消操作时返回 `not_selecting` |
| `capture full` | 截取整个虚拟桌面，返回贴图与复制结果 |
| `capture X Y WIDTH HEIGHT` | 无需鼠标，截取指定矩形，最小 2 × 2 像素，返回贴图与复制结果 |
| `move ID X Y` | 设置贴图左上角，保留至少一部分在屏幕内，返回贴图信息 |
| `zoom ID PERCENT` | 缩放显示，范围为整数 1–400，100 恢复原始大小，返回贴图信息 |
| `copy ID` | 复制原始图片，返回贴图信息 |
| `ocr ID` | 识别贴图，返回 `id`、`text`、`copied=false`、`copyStatus=skipped`，不改剪贴板 |
| `ocr ID copy` | 与右键「提取文字」相同，识别后尝试复制文字，返回文字及复制结果 |
| `close ID` / `close all` | 关闭一张或所有贴图，返回状态 |
| `quit` | 退出程序，返回 `stopping` |

文字识别命令同步等待结果，客户端最多等待 60 秒。成功示例为

```json
{"ok":true,"result":{"id":1,"text":"PinShot Test 2026\r\n提取文字","copied":true,"copyStatus":"ok"}}
```

识别成功但未复制时仍会返回文字。请检查 `copied` 和 `copyStatus`，其中 `clipboard_busy` 表示写入失败，`clipboard_changed` 表示识别期间剪贴板已更新，程序跳过写入。`status` 的 `pins[].ocrStatus` 只含最近一次提取的状态，不含正文。初始为 `none`，识别中为 `pending`，成功为 `ok`，其余值为上述复制问题或下表中的识别错误码。

| 错误码 | 含义 |
| --- | --- |
| `no_text` | 未识别到文字 |
| `ocr_unavailable` | 未找到可用的 Windows OCR 语言 |
| `ocr_failed` | 系统识别失败或超时 |
| `busy` / `selecting` | 当前贴图正在识别，或有操作、框选尚未完成 |
| `not_found` | 贴图不存在或已关闭 |

仅复制指定区域成功时会返回以下结构。

```json
{"ok":true,"result":{"mode":"clipboard","pin":null,"copied":true,"copyStatus":"ok","imageWidth":480,"imageHeight":300}}
```

`status` 的 `editingMode` 和 `lastSelectionMode` 分别表示正在编辑的快捷键与最近一次交互框选模式，值为 `pin`、`clipboard` 或 `null`。仅复制框选成功后检查 `lastSelection=completed`、`lastCopy=ok`，此时 `lastSelectedId=null`。仅复制失败时，同步请求返回 `clipboard_busy`，异步框选返回 `lastSelection=failed`、`lastCopy=clipboard_busy`。取消框选不会更改上次复制结果。

`trayRegistered` 反映最近一次托盘注册检查结果，`trayLocated` 表示 Windows 能否返回有效图标位置，`trayError` 是最近的注册错误码，0 表示无已知错误。注册成功不代表图标固定在任务栏外层。图标注册失败时 `hide` 会返回 `tray_unavailable` 并保留窗口。

例如，运行 `& $cli startup on` 后检查 `result.startup`，使用 `& $cli startup off` 关闭。直接运行 `PinShot.exe --tray` 可测试托盘启动，不更改自启动设置。

使用 `& $cli status` 查看界面交互状态。`editingHotkey` 表示正在录入快捷键，`pendingAction` 为 `close_all`、`quit` 或 `null`，`pendingStartup` 为等待 Windows 确认的 `on`、`off` 或 `null`。例如，若 `result.pendingAction` 是 `close_all`，可执行 `& $cli cancel` 保留贴图，或明确执行 `& $cli close all` 关闭全部贴图。命令行的 `close all` 和 `quit` 是直接执行指令，不会再弹出交互确认。对启动项使用上表中的 `confirm` 命令。

`hotkeyStorage` 取值为 `default`（内置默认值）、`file`（用户配置）、`portable`（程序目录）或 `session`（仅当前进程）。`hotkeyActive` 表示系统已注册快捷键。`startup` 为布尔值，表示是否存在指向当前程序的启动快捷方式。`startupState` 取值为 `on`、`off`、`other_path`（旧位置）、`conflict`（同名文件）或 `unavailable`（无法读取）。这些字段反映快捷方式的状态，无法保证系统策略允许登录后实际启动。

所有坐标和尺寸均为虚拟桌面物理像素，主显示器左上角为 (0, 0)，其他屏幕可用负坐标。贴图的 `width` 和 `height` 包括两侧各一像素的外框。原图尺寸见 `imageWidth` 和 `imageHeight`。ID 仅在当前进程内有效。以下为成功截图示例。

```json
{"ok":true,"result":{"mode":"pin","pin":{"id":1,"x":99,"y":99,"width":482,"height":302,"imageWidth":480,"imageHeight":300,"zoom":100},"copied":true,"copyStatus":"ok"}}
```

贴图创建成功但剪贴板写入失败时仍会返回 `ok=true`，此时 `copied=false`、`copyStatus=clipboard_busy`，可按 ID 重试复制。交互框选的 `lastSelection` 取值为 `none`、`pending`、`completed`、`cancelled` 或 `failed`。框选完成后核对 `lastSelectedId` 和 `lastCopy`。后者反映最近一次复制尝试，值为 `none`、`ok` 或 `clipboard_busy`。

```json
{"ok":false,"error":{"code":"not_found","message":"贴图不存在。"}}
```

错误码包括参数或范围错误 `invalid_argument`、`invalid_region`、`offscreen`，快捷键错误 `invalid_hotkey`、`hotkey_unavailable`、`hotkey_conflict`（两组相同），托盘错误 `tray_unavailable`，启动项错误 `startup_failed`、`startup_conflict`、`startup_cancelled`，状态错误 `not_found`、`selecting`、`not_selecting`、`busy`，以及 `clipboard_busy`、`capture_failed`、`operation_failed`、`not_running`、`ipc_failed`。通信失败时先查状态再决定是否重复操作。

## 源码构建与验证

界面回归测试覆盖紧凑面板的文字对比度、键盘焦点、控件尺寸、小屏滚动和四键组合显示，并在 `obj` 下生成主窗口、快捷键输入错误、启动项冲突和批量关闭确认的预览图。测试同时验证双快捷键的独立配置、仅复制模式、取消、冲突和剪贴板失败。

在项目根目录使用 PowerShell。构建使用 Windows 自带的 .NET Framework 64 位 C# 编译器，无需下载外部包。重新构建前请先退出旧程序。

```powershell
.\build.ps1
.\obj\Tests.exe
.\obj\Tests.exe --ocr-test
.\obj\Tests.exe --tray-test
.\tests\Smoke.ps1
```

默认测试覆盖提取菜单、Ctrl + T、原图读取、多行文字、重复请求、错误恢复和关闭贴图后的结果丢弃。`--ocr-test` 还用合成的中英文截图和空白图调用真实 Windows OCR，需要可识别英文的语言组件。构建时直接引用系统 WinMetadata，无需另装 Windows SDK。

窗口测试需要交互桌面，会短暂显示测试表单，截取其中的纯色色块，并用合成图测试框选和拖动。它通过 OLE 检查 CF_BITMAP 图片格式，并模拟剪贴板占用，不会替换系统剪贴板。测试使用项目的 obj 目录验证配置回退、旧版设置加载、重启恢复、启停快捷方式和同名文件冲突，不修改实际启动文件夹。`--tray-test` 要求测试程序能正常注册托盘图标，测试会移除自己的图标并向测试窗口模拟任务栏重建消息。Smoke.ps1 要求当前没有正在运行的 PinShot，负责验证真实命令行、单实例、托盘启动、状态、错误处理与退出。若需手动验收跨应用粘贴，截取一个区域后关闭贴图，在画图中按 Ctrl + V 核对原图。
