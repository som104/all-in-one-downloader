# All In One Downloader (Windows)

**YouTube Playlist Downloader** • **Spotify Playlist Downloader** • **Keypad Phone (3GP / 240p MP4 / MP3 / AMR) Downloader**

`#youtube-playlist-downloader` `#spotify-playlist-downloader` `#keypad-phone-downloader` `#3gp-converter` `#mp3-downloader` `#mp4-downloader` `#all-in-one-downloader` `#windows-software`

A lightweight, standalone Windows desktop application (C# / WPF) to download **YouTube** and **public Spotify** playlists, albums, videos, and songs in 1 click—with live per-song percentage tracking, Pause & Resume, auto-organized save folders, and dedicated **Keypad Phone** formats (Nokia, JioPhone, Itel, Lava, Samsung Guru, KaiOS, and classic feature phones).

> **Note:** Built with `.NET Framework 4.x` (`csc.exe`), `yt-dlp`, `FFmpeg`, and `Deno` — no Python installation required. For Spotify links, public track metadata is matched against publicly available non-DRM YouTube streams.

---

## Features

- **YouTube & Spotify Auto-Detection:** Paste any YouTube playlist/video or public Spotify playlist/album/track URL.
- **Selective Song Checklist & Live Per-Song `%`:** Choose individual songs/videos from a playlist with checkboxes (`Select All` / `Deselect All`) and watch live `0%` → `100% ✓` progress directly inside each song row.
- **All Formats & Qualities:**
  - **Audio Only:** `MP3` (320 / 192 / 128 kbps), `M4A`, `OPUS`, `FLAC`, `WAV`
  - **Video:** `MP4`, `MKV`, `WEBM` (360p up to 4K/8K)
  - **Keypad Phone Mode:** `3GP` (240p MPEG4 + AAC / 144p H.263 + AMR), `MP4` (240p / 360p Baseline H.264 for JioPhone / Nokia 4G / KaiOS), `MP3` (64k / 96k / 128k small size), `AMR` (12.2 kbps)
- **Auto Save Folders:** Automatically organizes downloads into `Downloads\All In One Downloads\MP3`, `\Video`, `\Keypad Phone`, etc.
- **Pause & Resume:** Pause mid-playlist or mid-track and resume cleanly from where you left off.
- **Windows Setup Installer:** `AllInOneDownloader-Setup.exe` installs cleanly without admin rights, creates Desktop & Start Menu shortcuts, and registers an uninstaller in Windows Settings.

---

## Download & Install (Windows)

Download the latest release from the **Releases** tab:
- **`AllInOneDownloader-Setup.exe`** — 1-click Windows installer (automatically creates Desktop & Start Menu shortcuts).
- **`AllInOneDownloader-Setup.zip`** — zipped installer for easy sharing.

---

## Build from Source

Requires Windows 10/11 (`.NET Framework 4.x` is built in).

```powershell
# 1. Download yt-dlp, FFmpeg, FFprobe, and Deno into tools\
powershell -ExecutionPolicy Bypass -File .\download_tools.ps1

# 2. Generate app icon (optional, app.ico is included)
powershell -ExecutionPolicy Bypass -File .\generate_icon.ps1

# 3. Compile standalone app
powershell -ExecutionPolicy Bypass -File .\build.ps1

# 4. (Optional) Build Windows Setup Installer & ZIP
powershell -ExecutionPolicy Bypass -File .\build_installer.ps1
```

---

## Tags

`#youtube-playlist-downloader` `#spotify-playlist-downloader` `#keypad-phone` `#keypad-phone-downloader` `#3gp` `#mp3` `#mp4` `#all-in-one-downloader` `#windows` `#yt-dlp`
