param([string]$BinDirectory = (Join-Path $PSScriptRoot "..\bin"))
$ErrorActionPreference = 'Stop'
Set-Location -LiteralPath $BinDirectory
if (Get-Process -Name PinShot -ErrorAction SilentlyContinue) {
    throw 'Exit PinShot before running the IPC smoke test.'
}
function Invoke-PinShot {
    $response = & .\pinshot-cli.exe @args | ConvertFrom-Json
    if ($LASTEXITCODE -ne 0 -or -not $response.ok) { throw $response.error.code }
    return $response.result
}
$process = Start-Process -FilePath .\PinShot.exe -PassThru -WindowStyle Hidden
try {
    if (-not $process.WaitForInputIdle(6000)) { throw 'Startup timeout' }
    $status = Invoke-PinShot status
    if (-not $status.visible -or -not $status.hotkey) { throw 'Startup state' }
    if (-not $status.hotkeyStorage -or -not $status.startupState) { throw 'Missing configuration status' }
    if ($status.editingHotkey -ne $false -or $status.pendingAction -or $status.pendingStartup) { throw 'Unexpected UI state' }
    if (!$status.clipboardHotkey -or !$status.clipboardHotkeyStorage -or $status.editingMode) { throw 'Clipboard hotkey state' }
    $help = & .\pinshot-cli.exe help | ConvertFrom-Json
    if ($help.version -ne '2.0.0' -or $status.version -ne $help.version) { throw 'Version mismatch' }
    if ($help.commands -notcontains 'ocr ID [copy]') { throw 'Missing OCR command' }
    if ($help.commands -notcontains 'menu settings|startup' -or $help.commands -notcontains 'edit pin|clipboard') { throw 'Missing toolbar commands' }
    if (!$status.toolbar.width -or !$status.toolbar.height) { throw 'Missing toolbar bounds' }
    $moved = Invoke-PinShot move toolbar 100 80
    if ($moved.toolbar.x -ne 100 -or $moved.toolbar.y -ne 80) { throw 'Toolbar move failed' }
    if ((Invoke-PinShot menu settings).openMenu -ne 'settings') { throw 'Settings menu failed' }
    if ((Invoke-PinShot cancel).openMenu) { throw 'Menu still open' }
    if ($status.startupState -in 'on','off','other_path') {
        if ((Invoke-PinShot menu startup).openMenu -ne 'startup') { throw 'Startup menu failed' }
        if ((Invoke-PinShot cancel).openMenu) { throw 'Submenu still open' }
    }
    if ((Invoke-PinShot edit clipboard).editingMode -ne 'clipboard') { throw 'Clipboard editor failed' }
    if ((Invoke-PinShot cancel).editingHotkey) { throw 'Editor still active' }
    $badEditor = & .\pinshot-cli.exe edit invalid | ConvertFrom-Json
    if ($LASTEXITCODE -ne 1 -or $badEditor.error.code -ne 'invalid_argument') { throw 'Unknown editor accepted' }
    $missingPin = & .\pinshot-cli.exe ocr 1 | ConvertFrom-Json
    if ($LASTEXITCODE -ne 1 -or $missingPin.error.code -ne 'not_found') { throw 'Missing OCR target accepted' }
    if (!(Invoke-PinShot tray repair).trayRegistered) {throw 'Missing tray registration'}
    $sameKey = & .\pinshot-cli.exe hotkey clipboard $status.hotkey | ConvertFrom-Json
    if ($LASTEXITCODE -ne 1 -or $sameKey.error.code -ne 'hotkey_conflict') {throw 'Duplicate hotkey accepted'}
    $badCopy = & .\pinshot-cli.exe capture clipboard 0 0 0 0 | ConvertFrom-Json
    if ($LASTEXITCODE -ne 1 -or $badCopy.error.code -ne 'invalid_region') {throw 'Invalid clipboard area accepted'}
    $idleCancel = & .\pinshot-cli.exe cancel | ConvertFrom-Json
    if ($LASTEXITCODE -ne 1 -or $idleCancel.error.code -ne 'not_selecting') { throw 'Unexpected cancel response' }
    $badStartup = & .\pinshot-cli.exe startup invalid | ConvertFrom-Json
    if ($LASTEXITCODE -ne 1 -or $badStartup.error.code -ne 'invalid_argument') { throw 'Invalid startup argument accepted' }
    if (-not (Invoke-PinShot minimize).minimized) { throw 'Minimize failed' }
    $hidden = Invoke-PinShot hide
    if ($hidden.visible -or !$hidden.trayRegistered) { throw 'Hide failed' }
    $second = Start-Process -FilePath .\PinShot.exe -PassThru -WindowStyle Hidden
    if (-not $second.WaitForExit(5000) -or -not (Invoke-PinShot status).visible) { throw 'Single instance failed' }
    $invalid = & .\pinshot-cli.exe capture 0 0 0 0 | ConvertFrom-Json
    if ($LASTEXITCODE -ne 1 -or $invalid.error.code -ne 'invalid_region') { throw 'Validation failed' }
} finally {
    if (-not $process.HasExited) {
        if (-not (Invoke-PinShot quit).stopping -or -not $process.WaitForExit(5000)) { throw 'Shutdown failed' }
    }
}
$process = Start-Process -FilePath .\PinShot.exe -ArgumentList '--tray' -PassThru -WindowStyle Hidden
try {
    if (-not $process.WaitForInputIdle(6000)) { throw 'Tray startup timeout' }
    $trayStatus = Invoke-PinShot status
    if ($trayStatus.visible -or !$trayStatus.trayRegistered) { throw 'Tray startup failed' }
    if (-not (Invoke-PinShot show).visible) { throw 'Cannot show tray panel' }
} finally {
    if (-not $process.HasExited) {
        if (-not (Invoke-PinShot quit).stopping -or -not $process.WaitForExit(5000)) { throw 'Tray shutdown failed' }
    }
}
Write-Host 'PASS: CLI, validation, single instance, tray startup, quit'
