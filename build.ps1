$ErrorActionPreference = "Stop"

$Root = Split-Path -Parent $MyInvocation.MyCommand.Path
$Csc = "C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
$WpfDir = "C:\Windows\Microsoft.NET\Framework64\v4.0.30319\WPF"
$FxDir = "C:\Windows\Microsoft.NET\Framework64\v4.0.30319"
$OutExe = Join-Path $Root "AllInOneDownloader.exe"
$IconPath = Join-Path $Root "app.ico"

$SourceFiles = Get-ChildItem -Path (Join-Path $Root "src") -Filter "*.cs" | ForEach-Object { $_.FullName }

$ArgsList = @(
    "/nologo",
    "/target:winexe",
    "/platform:x64",
    "/optimize+",
    "/out:$OutExe"
)
if (Test-Path $IconPath) {
    $ArgsList += "/win32icon:$IconPath"
}
$ArgsList += @(
    "/reference:$FxDir\System.dll",
    "/reference:$FxDir\System.Core.dll",
    "/reference:$FxDir\System.Drawing.dll",
    "/reference:$FxDir\System.Web.Extensions.dll",
    "/reference:$FxDir\System.Windows.Forms.dll",
    "/reference:$FxDir\System.Xaml.dll",
    "/reference:$WpfDir\WindowsBase.dll",
    "/reference:$WpfDir\PresentationCore.dll",
    "/reference:$WpfDir\PresentationFramework.dll"
) + $SourceFiles

& $Csc @ArgsList
if ($LASTEXITCODE -ne 0) {
    throw "Compilation failed with exit code $LASTEXITCODE"
}

Write-Host "Built successfully: $OutExe"
