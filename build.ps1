param([string]$OutputDirectory = 'bin')
$ErrorActionPreference = 'Stop'
Set-Location -LiteralPath $PSScriptRoot
$fx = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319'
$compiler = Join-Path $fx 'csc.exe'
New-Item -ItemType Directory -Force -Path $OutputDirectory,obj | Out-Null
function Invoke-Compiler {
    & $compiler /nologo /optimize+ /codepage:65001 /warn:4 /warnaserror+ @args
    if ($LASTEXITCODE -ne 0) { throw "Compilation failed ($LASTEXITCODE)" }
}
Invoke-Compiler /out:obj\Icon.exe tools\Icon.cs
& .\obj\Icon.exe
if ($LASTEXITCODE -ne 0) { throw 'Icon generation failed' }
$shared = @('/r:System.Web.Extensions.dll', 'src\Protocol.cs')
$metadata = Join-Path $env:WINDIR 'System32\WinMetadata'
$gui = $shared + @('/r:System.Windows.Forms.dll', '/r:System.Drawing.dll', '/r:Microsoft.VisualBasic.dll',
    '/r:System.Runtime.dll', "/r:$metadata\Windows.Foundation.winmd", "/r:$metadata\Windows.Graphics.winmd",
    "/r:$metadata\Windows.Globalization.winmd", "/r:$metadata\Windows.Media.winmd", 'src\Ocr.cs',
    "/r:$fx\WPF\WindowsBase.dll", "/r:$fx\WPF\PresentationFramework.dll",
    "/r:$fx\WPF\PresentationCore.dll", '/r:System.Xaml.dll',
    '/resource:src\Panel.xaml,Panel.xaml', '/win32manifest:src\app.manifest',
    '/win32icon:obj\PinShot.ico', 'src\App.cs', 'src\Desktop.cs', 'src\Hotkey.cs', 'src\Settings.cs', 'src\TrayIcon.cs')
Invoke-Compiler /target:winexe "/out:$OutputDirectory\PinShot.exe" @gui
Invoke-Compiler "/out:$OutputDirectory\pinshot-cli.exe" @shared src\Cli.cs
Invoke-Compiler /out:obj\Tests.exe /main:PinShot.Tests @gui tests\Tests.cs
Write-Host "Built $OutputDirectory\PinShot.exe and $OutputDirectory\pinshot-cli.exe"
