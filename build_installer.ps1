$ErrorActionPreference = "Stop"

$Root = Split-Path -Parent $MyInvocation.MyCommand.Path
$Csc = "C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
$WpfDir = "C:\Windows\Microsoft.NET\Framework64\v4.0.30319\WPF"
$FxDir = "C:\Windows\Microsoft.NET\Framework64\v4.0.30319"
$IconPath = Join-Path $Root "app.ico"

& (Join-Path $Root "build.ps1")
if ($LASTEXITCODE -ne 0) { throw "Main app build failed" }

$StageDir = Join-Path $Root "_installer_stage"
if (Test-Path $StageDir) { Remove-Item -Recurse -Force $StageDir }
New-Item -ItemType Directory -Force -Path (Join-Path $StageDir "tools") | Out-Null

$UninstallExe = Join-Path $StageDir "Uninstall.exe"
$UninstallArgs = @(
    "/nologo", "/target:winexe", "/platform:x64", "/optimize+", "/out:$UninstallExe", "/win32icon:$IconPath",
    "/reference:$FxDir\System.dll", "/reference:$FxDir\System.Core.dll", "/reference:$FxDir\System.Xaml.dll",
    "/reference:$WpfDir\WindowsBase.dll", "/reference:$WpfDir\PresentationCore.dll", "/reference:$WpfDir\PresentationFramework.dll",
    (Join-Path $Root "installer\Uninstall.cs")
)
& $Csc @UninstallArgs
if ($LASTEXITCODE -ne 0) { throw "Uninstall.exe build failed" }

Copy-Item (Join-Path $Root "AllInOneDownloader.exe") -Destination (Join-Path $StageDir "AllInOneDownloader.exe") -Force
Copy-Item (Join-Path $Root "tools\*") -Destination (Join-Path $StageDir "tools\") -Force

$PayloadZip = Join-Path $Root "_payload.zip"
if (Test-Path $PayloadZip) { Remove-Item -Force $PayloadZip }
Add-Type -AssemblyName System.IO.Compression.FileSystem
[System.IO.Compression.ZipFile]::CreateFromDirectory($StageDir, $PayloadZip, [System.IO.Compression.CompressionLevel]::Optimal, $false)

$SetupExe = Join-Path $Root "AllInOneDownloader-Setup.exe"
if (Test-Path $SetupExe) { Remove-Item -Force $SetupExe }

$SetupArgs = @(
    "/nologo", "/target:winexe", "/platform:x64", "/optimize+", "/out:$SetupExe", "/win32icon:$IconPath", "/resource:$PayloadZip,payload.zip",
    "/reference:$FxDir\System.dll", "/reference:$FxDir\System.Core.dll", "/reference:$FxDir\System.Drawing.dll",
    "/reference:$FxDir\System.IO.Compression.dll", "/reference:$FxDir\System.IO.Compression.FileSystem.dll",
    "/reference:$FxDir\System.Windows.Forms.dll", "/reference:$FxDir\System.Xaml.dll",
    "/reference:$WpfDir\WindowsBase.dll", "/reference:$WpfDir\PresentationCore.dll", "/reference:$WpfDir\PresentationFramework.dll",
    (Join-Path $Root "installer\Setup.cs")
)
& $Csc @SetupArgs
if ($LASTEXITCODE -ne 0) { throw "Setup.exe build failed" }

Remove-Item -Recurse -Force $StageDir
Remove-Item -Force $PayloadZip

$SetupZip = Join-Path $Root "AllInOneDownloader-Setup.zip"
$ZipStage = Join-Path $Root "_setup_zip_stage"
if (Test-Path $ZipStage) { Remove-Item -Recurse -Force $ZipStage }
if (Test-Path $SetupZip) { Remove-Item -Force $SetupZip }
New-Item -ItemType Directory -Force -Path $ZipStage | Out-Null
Copy-Item $SetupExe -Destination (Join-Path $ZipStage "AllInOneDownloader-Setup.exe") -Force
[System.IO.Compression.ZipFile]::CreateFromDirectory($ZipStage, $SetupZip, [System.IO.Compression.CompressionLevel]::NoCompression, $false)
Remove-Item -Recurse -Force $ZipStage

Write-Host "Setup EXE created: $SetupExe ($([Math]::Round((Get-Item $SetupExe).Length / 1MB, 2)) MB)"
Write-Host "Setup ZIP created: $SetupZip ($([Math]::Round((Get-Item $SetupZip).Length / 1MB, 2)) MB)"
