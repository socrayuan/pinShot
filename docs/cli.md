# pinShot 命令行手册

[返回项目首页](../README.md) · [命令速查](#命令速查) · [状态字段](#状态字段) · [错误处理](#错误处理)

`pinshot-cli.exe` 和图形界面共用截图、贴图、OCR 和设置逻辑。命令通过本机命名管道发送给同一 Windows 用户、同一登录会话内的主程序，无需网络服务。请在当前用户的交互式桌面中运行。

## 第一次调用

在解压目录或构建后的 `bin\` 中打开 PowerShell。运行 `.\pinshot-cli.exe help` 可离线查看命令列表。其他命令需要先启动 `PinShot.exe`，也可运行 `.\PinShot.exe --tray` 直接进入托盘，不改变开机启动设置。

```powershell
$cli = '.\pinshot-cli.exe'
$state = & $cli status | ConvertFrom-Json
if (-not $state.ok) { throw $state.error.code }
$state.result | Select-Object hotkey, hotkeyActive, clipboardHotkey, clipboardHotkeyActive, selecting
$state.result.pins | Select-Object id, x, y, imageWidth, imageHeight, zoom, ocrStatus
```

用 `(./pinshot-cli.exe help | ConvertFrom-Json).version` 查看 CLI 版本，用 `(./pinshot-cli.exe status | ConvertFrom-Json).result.version` 查看运行中的主程序版本。2.0 版返回 `2.0.0`。

每条命令输出一行 UTF-8 JSON。成功时读取 `result`，只有 `help` 将命令列表放在顶层的 `commands`。失败时读取 `error.code` 和 `error.message`。在 PowerShell 中用 `$LASTEXITCODE` 获取退出码。

| 退出码 | 含义 |
| --- | --- |
| `0` | 请求成功。框选是否完成、剪贴板是否写入仍需分别判断 |
| `1` | 请求被拒绝、操作失败或主程序未启动 |
| `2` | 通信异常，结果可能未知。先查询状态再决定是否重试 |

## 命令速查

下表省略了 `.\pinshot-cli.exe` 前缀。命令区分大小写，`ID`、坐标、尺寸和缩放比例都用整数。贴图编号只在当前进程内有效。

| 命令 | 作用与返回值 |
| --- | --- |
| `help` | 返回顶层 `commands` 数组，无需启动主程序 |
| `status` | 查询窗口、快捷键、启动项、框选进度、剪贴板操作结果、屏幕和贴图列表 |
| `show` / `hide` / `minimize` | 显示、隐藏到托盘或最小化主窗口，返回状态 |
| `edit pin` / `edit clipboard` | 显示工具条并开始录入「截图并贴图」或「仅截图」快捷键，返回状态。要直接修改组合，可使用下方 `hotkey` 命令 |
| `menu settings` / `menu startup` | 显示工具条并打开齿轮菜单或开机启动子菜单，返回状态。仅打开菜单不会修改启动项。若指针未移入，菜单约 1 秒后收起。移入后离开两级菜单约 0.3 秒也会收起，可用 `status` 复查 `openMenu` |
| `hotkey Ctrl+Alt+A` | 注册并尝试保存快捷键，返回状态。请同时检查 `hotkeyActive` 和 `hotkeyStorage` |
| `hotkey clipboard Alt+Shift+A` | 单独设置仅复制快捷键。返回 `clipboardHotkey`、`clipboardHotkeyActive` 和 `clipboardHotkeyStorage`，含义与贴图快捷键相同 |
| `tray repair` | 检查并重新注册缺失的托盘图标，返回状态。失败时返回 `tray_unavailable`，可用 `show` 找回窗口 |
| `capture clipboard select` | 启动仅复制框选。返回 `selecting` 和 `mode`，轮询 `status` 判断结果 |
| `capture clipboard full` / `capture clipboard X Y WIDTH HEIGHT` | 全屏或指定区域仅复制，成功返回尺寸和复制结果，不产生贴图 |
| `startup on` / `startup off` | 为当前用户开启或关闭登录自启动，返回状态。重复调用不会重复创建快捷方式。若识别到旧版启动项，`startup on` 将它更新为 `PinShot.lnk`，`startup off` 可直接关闭。查询 `status` 不会修改文件 |
| `startup on confirm` / `startup off confirm` | 显式请求 Windows 文件操作界面处理启动项，可能需要用户确认。仅在交互桌面使用，客户端最多等待 180 秒 |
| `capture select` | 启动交互框选，立即返回 `selecting` 和 `mode`。轮询 `status`，查看 `lastSelection` 和 `lastSelectedId` |
| `cancel` | 关闭设置菜单，或取消当前框选、快捷键录入或关闭确认，返回状态。无待取消操作时返回 `not_selecting` |
| `capture full` | 截取整个虚拟桌面，返回贴图与复制结果 |
| `capture X Y WIDTH HEIGHT` | 无需鼠标，截取指定矩形，最小 2 × 2 像素，返回贴图与复制结果 |
| `move toolbar X Y` | 显示并移动工具条，左上角须位于屏幕内。例如 `move toolbar 100 80`，返回含 `toolbar` 的状态 |
| `move ID X Y` | 设置贴图左上角，保留至少一部分在屏幕内，返回贴图信息 |
| `zoom ID PERCENT` | 缩放显示，范围为整数 1–400，100 恢复原始大小，返回贴图信息 |
| `copy ID` | 复制原始图片，返回贴图信息 |
| `ocr ID` | 识别贴图，返回 `id`、`text`、`copied=false`、`copyStatus=skipped`，不改剪贴板 |
| `ocr ID copy` | 与右键「提取文字」相同，识别后尝试复制文字，返回文字及复制结果 |
| `close ID` / `close all` | 关闭一张或所有贴图，返回状态 |
| `quit` | 退出程序，返回 `stopping` |

**注意**　`close all` 和 `quit` 会直接关闭贴图，不再弹出确认。需要保留贴图时，用 `cancel` 取消窗口里待确认的批量操作。只有需要用户通过 Windows 确认启动项变更时才使用 `startup on confirm` 或 `startup off confirm`。

## 示例

### 查看工具条状态和修改快捷键

```powershell
$cli = '.\pinshot-cli.exe'
$state = & $cli status | ConvertFrom-Json
if (-not $state.ok) { throw $state.error.code }
$state.result | Select-Object hotkey, clipboardHotkey, editingMode, openMenu, startupState
& $cli menu startup
& $cli cancel
& $cli edit clipboard
& $cli hotkey clipboard Alt+Shift+A
```

最后一条命令会尝试保存新的「仅截图」快捷键。成功后检查 `clipboardHotkeyActive`、`clipboardHotkeyStorage` 和 `editingMode`。组合被占用或重复时，原快捷键不变，可重新提交或用 `cancel` 结束录入。要直接修改开机启动设置，可调用 `startup on` 或 `startup off`。工具条右上角横线对应 `minimize`，右下角 × 和 Alt + F4 对应 `hide`。隐藏到托盘后 `visible=false`，贴图和快捷键保留。用 `show` 恢复工具条，`quit` 才会退出进程。

### 识别已有贴图，不改剪贴板

先运行 `status`，将下面的 `1` 换成目标贴图的 `id`。需要复制识别结果时，在命令末尾加 `copy`。

```powershell
$id = 1
$ocr = .\pinshot-cli.exe ocr $id | ConvertFrom-Json
if (-not $ocr.ok) { throw $ocr.error.code }
$ocr.result.text
```

`ocr ID copy` 的成功响应示例为

```json
{"ok":true,"result":{"id":1,"text":"PinShot Test 2026\r\n提取文字","copied":true,"copyStatus":"ok"}}
```

客户端最多等待 60 秒。识别成功后即使复制失败，仍能读取 `result.text`。未要求复制时 `copyStatus` 为 `skipped`。若识别期间剪贴板已更新，结果为 `clipboard_changed`，程序保留新内容。若写入失败则为 `clipboard_busy`。

### 截取指定区域并移动贴图

示例会截取主屏幕上从 (100, 100) 开始的 480 × 300 像素区域，并尝试覆盖剪贴板。请先确认区域内容适合复制。

```powershell
$cli = '.\pinshot-cli.exe'
$shot = & $cli capture 100 100 480 300 | ConvertFrom-Json
if (-not $shot.ok) { throw $shot.error.code }
$id = $shot.result.pin.id
if (-not $shot.result.copied) { Write-Warning $shot.result.copyStatus }
& $cli move $id 220 160
& $cli zoom $id 75
```

`capture` 的成功响应示例为

```json
{"ok":true,"result":{"mode":"pin","pin":{"id":1,"x":99,"y":99,"width":482,"height":302,"imageWidth":480,"imageHeight":300,"zoom":100,"ocrStatus":"none"},"copied":true,"copyStatus":"ok"}}
```

即使 `copied=false`，只要贴图创建成功，`ok` 仍为 `true`。可以用 `copy ID` 重试。使用 `capture clipboard 100 100 480 300` 只复制图片，写入失败时会直接返回 `clipboard_busy` 错误。成功时没有贴图编号。

```json
{"ok":true,"result":{"mode":"clipboard","pin":null,"copied":true,"copyStatus":"ok","imageWidth":480,"imageHeight":300}}
```

### 等待用户框选

`capture select` 和 `capture clipboard select` 会立即返回。以下示例启动仅复制框选，最多轮询 30 秒。超时后脚本停止等待，仍可用 `cancel` 取消正在进行的选择。

```powershell
$cli = '.\pinshot-cli.exe'
$started = & $cli capture clipboard select | ConvertFrom-Json
if (-not $started.ok) { throw $started.error.code }
$deadline = (Get-Date).AddSeconds(30)
do {
    Start-Sleep -Milliseconds 250
    $reply = & $cli status | ConvertFrom-Json
    if (-not $reply.ok) { throw $reply.error.code }
    $state = $reply.result
} while ($state.selecting -and (Get-Date) -lt $deadline)
$state | Select-Object selecting, lastSelectionMode, lastSelection, lastSelectedId, lastCopy
```

先看 `selecting` 是否已变为 `false`，再判断 `lastSelection`。仅复制模式成功时，`lastSelectionMode=clipboard`、`lastSelection=completed`、`lastCopy=ok` 且 `lastSelectedId=null`。写入剪贴板失败时，`lastSelection=failed`、`lastCopy=clipboard_busy`。取消框选不会更新上次复制结果。

## 状态字段

`status` 返回当前状态。所有屏幕坐标和尺寸使用虚拟桌面的物理像素，主屏幕左上角为 (0, 0)，其他显示器可有负坐标。截图矩形须在虚拟桌面内，与至少一个显示器相交。

| 字段 | 读法 |
| --- | --- |
| `version` | 主程序版本号，旧版本可能没有这个字段 |
| `desktop`、`screens[]` | 虚拟桌面和每台显示器的 `x`、`y`、`width`、`height` |
| `pins[]` | 贴图的 `id`、位置、大小和 `zoom` 百分比。显示尺寸包含每边 1 像素的边框，原图尺寸看 `imageWidth` 和 `imageHeight` |
| `pins[].ocrStatus` | `none`、`pending`、`ok`、复制问题或识别错误码，不含正文 |
| `selecting`、`lastSelectionMode` | 是否正在框选，最近一次框选模式为 `pin`、`clipboard` 或 `null` |
| `lastSelection`、`lastSelectedId` | `none`、`pending`、`completed`、`cancelled` 或 `failed`。贴图模式完成后读取编号 |
| `lastCopy` | 最近一次复制尝试的结果，取值为 `none`、`ok` 或 `clipboard_busy` |
| `visible`、`minimized` | 主窗口是否可见、是否最小化 |
| `toolbar` | 可见工具条的 `x`、`y`、`width` 和 `height`，隐藏或最小化时为 `null` |
| `openMenu` | 设置菜单为 `settings`，开机启动子菜单为 `startup`，未展开为 `null` |
| `editingHotkey`、`editingMode` | 是否正在录入快捷键，编辑对象为 `pin`、`clipboard` 或 `null` |
| `pendingAction`、`pendingStartup` | 前者为 `close_all`、`quit` 或 `null`，后者为待 Windows 确认的 `on`、`off` 或 `null` |
| `hotkey`、`clipboardHotkey` | 两组快捷键的当前组合。用 `hotkeyActive`、`clipboardHotkeyActive` 判断是否注册成功 |
| `hotkeyStorage`、`clipboardHotkeyStorage` | `default` 内置默认值、`file` 用户配置、`portable` 程序目录、`session` 仅当前进程 |
| `trayRegistered`、`trayLocated`、`trayError` | 最近一次注册结果、能否定位图标、注册错误码（0 表示无已知错误）。图标可能在隐藏菜单中 |
| `startup`、`startupState` | 快捷方式是否指向当前程序。状态为 `on`、`off`、`other_path` 旧位置、`conflict` 同名冲突或 `unavailable` 无法读取。系统策略仍可能阻止自启动 |

## 错误处理

```json
{"ok":false,"error":{"code":"not_found","message":"贴图不存在。"}}
```

| 错误码 | 建议处理 |
| --- | --- |
| `not_running`、`ipc_failed` | 检查主程序、用户和登录会话。通信中断时先查询状态，避免重复截图或关闭窗口 |
| `invalid_argument`、`invalid_region`、`offscreen` | 核对参数、尺寸和屏幕边界 |
| `not_found` | 用 `status` 刷新贴图列表，检查目标是否已关闭 |
| `selecting`、`busy`、`not_selecting` | 等待当前操作结束，或检查是否还有可取消的操作 |
| `focus_failed` | 工具条未取得键盘焦点，切换到 pinShot 后重试录入，或使用 `hotkey` 直接指定组合 |
| `invalid_hotkey`、`hotkey_unavailable`、`hotkey_conflict` | 检查按键格式、系统占用及两组快捷键是否重复 |
| `tray_unavailable` | 用 `show` 找回主窗口，再尝试 `tray repair` |
| `startup_failed`、`startup_conflict`、`startup_cancelled` | 检查启动文件夹权限及同名项，尊重用户取消操作的选择 |
| `no_text`、`ocr_unavailable`、`ocr_failed` | 检查图片清晰度、Windows 语言组件和识别范围 |
| `clipboard_busy` | 等待剪贴板空闲，有贴图时按编号重试复制 |
| `capture_failed`、`operation_failed` | 检查交互桌面是否可用，并读取 `error.message` |
