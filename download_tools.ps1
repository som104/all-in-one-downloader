$ErrorActionPreference = "Stop"

$Root = Split-Path -Parent $MyInvocation.MyCommand.Path
$ToolsDir = Join-Path $Root "tools"
$TmpDir = Join-Path $Root "_tmp_tools"
New-Item -ItemType Directory -Force -Path $ToolsDir, $TmpDir | Out-Null

Write-Host "Downloading yt-dlp.exe..."
curl.exe -L --fail -o (Join-Path $ToolsDir "yt-dlp.exe") "https://github.com/yt-dlp/yt-dlp/releases/latest/download/yt-dlp.exe"

Write-Host "Downloading FFmpeg & FFprobe..."
$ffZip = Join-Path $TmpDir "ffmpeg.zip"
curl.exe -L --fail -o $ffZip "https://github.com/yt-dlp/FFmpeg-Builds/releases/latest/download/ffmpeg-master-latest-win64-gpl.zip"
Expand-Archive -Path $ffZip -DestinationPath $TmpDir -Force
Get-ChildItem -Path $TmpDir -Recurse -Include "ffmpeg.exe", "ffprobe.exe" | Copy-Item -Destination $ToolsDir -Force

Write-Host "Downloading Deno JS runtime..."
$denoZip = Join-Path $TmpDir "deno.zip"
curl.exe -L --fail -o $denoZip "https://github.com/denoland/deno/releases/latest/download/deno-x86_64-pc-windows-msvc.zip"
Expand-Archive -Path $denoZip -DestinationPath $TmpDir -Force
Copy-Item (Join-Path $TmpDir "deno.exe") -Destination (Join-Path $ToolsDir "deno.exe") -Force

Remove-Item -Recurse -Force $TmpDir
Write-Host "All tools downloaded into $ToolsDir"
