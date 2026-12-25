<div align="center">

<img src="assets/podflow.png" alt="PodFlow Icon" width="96" height="96" />

# PodFlow

**A fast, modern, 100% native Windows freeware manager for Apple iPod Classic, Video, Nano, and Mini - zero iTunes required.**

[![Release](https://img.shields.io/github/v/release/graythalon/ipog?style=for-the-badge&color=0ea5e9&label=Download)](https://github.com/graythalon/ipog/releases/latest)
[![Platform](https://img.shields.io/badge/Windows-10%20%2F%2011%20Native%20WPF-2563eb?style=for-the-badge&logo=windows&logoColor=white)](https://github.com/graythalon/ipog/releases/latest)
[![Zero iTunes](https://img.shields.io/badge/iTunes-Not%20Required-10b981?style=for-the-badge)](#features)
[![License](https://img.shields.io/badge/License-MIT-64748b?style=for-the-badge)](LICENSE)

<br />

<img src="docs/images/01-music-library-dark.png" alt="PodFlow Music Library" width="900" />

</div>

---

## Features

- **100% Native Windows Desktop App** - Compiled directly to a lightweight native C# / WPF executable (`~550 KB`, `.NET Framework 4.8`, built into Windows 10/11). No Electron, no browser wrapper, no Apple iTunes installation required.
- **Full iPod Classic 6G / 6.5G / 7G Support (Hash58)** - Auto-detects your iPod's 16-character FireWire GUID directly from Windows USB hardware descriptors / `SysInfoExtended` and cryptographically signs `iTunesDB` with **Hash58** so Classic 6G/6.5G/7G and Nano 3G/4G never show *"0 Songs"*.
- **Native `ArtworkDB` + RGB565 `.ithmb` Cover Engine** - Reads, preserves, and writes real iPod Classic artwork databases (`56×56`, `128×128`, `320×320` RGB565LE thumbnails) for both music and videos with sparse deduplication, automatic MP3 (`APIC`) / M4A (`covr`) extraction, and automatic video poster frame capture.
- **One-Click Online Album & Video Art Fetch with Verification** - Automatically pulls high-resolution music covers plus Movie, TV Show, Music Video, and Podcast posters from Apple iTunes & Deezer (zero API keys needed), falls back to crisp video frame capture for personal clips, and lets you review, approve, skip, cycle matches, grab video frames, search manually, or pick local images **before** writing anything to your iPod.
- **Hardware-Safe iPod Video Converter & Category Manager** - Converts any `.mp4`, `.mkv`, `.avi`, `.mov`, `.webm`, `.wmv`, or `.flv` into guaranteed iPod-compatible **H.264 Constrained Baseline Level 3.0** (`-f ipod` M4V with Apple UUID atom, `0` B-frames, `1` ref frame, `yuv420p`, `faststart`, AAC-LC stereo), auto-captures cover art, and organizes videos into native iPod **Movies**, **TV Shows** (Show Name, Season #, Episode #), **Music Videos**, and **Video Podcasts**.
- **Safe Atomic Writes, Immutable Backups & Real Safe Eject** - Creates a permanent `iTunesDB.podflow_orig` & `ArtworkDB.podflow_orig` backup before its first write, keeps 5 rolling snapshots, streams large files in gentle 256 KB chunks with a clean `Flush(true)` for 1.8" iPod hard drives, and verifies volume lock/dismount before ejecting.
- **6 Built-In Themes & 6 Accents** - Dark, Light, OLED Black, Classic Silver, U2 Edition, and Forest, paired with 6 accent colors.

---

## Quick Start (Download & Run)

1. Go to the [**Latest Release**](https://github.com/graythalon/ipog/releases/latest) page.
2. Download one of the two packages:
   - **`PodFlow-v1.0.2-Windows-Portable.zip` (Recommended)** - Includes `PodFlow.exe` + bundled `tools\ffmpeg.exe` for instant video & FLAC/OGG audio conversion. Extract the ZIP and double-click `PodFlow.exe`.
   - **`PodFlow.exe` (Standalone, ~550 KB)** - Lightweight standalone binary if you only manage MP3/M4A music & album art (or already have `ffmpeg` in your Windows `PATH`).
3. Plug in your iPod via USB - PodFlow detects it automatically.

> **Note on Windows SmartScreen**: Because PodFlow is free open-source software without a paid code-signing certificate, Windows SmartScreen may show *"Windows protected your PC"* on first launch. Click **More info → Run anyway**, or build directly from source in 2 seconds using [`build.bat`](build.bat).

---

## Step-by-Step User Guide

### 1. Connect Your iPod & Browse Music

Plug in your iPod via USB (make sure **Disk Use** is enabled). PodFlow automatically detects your drive letter, reads your model and storage usage, verifies your FireWire GUID (green dot = Hash58 ready), and loads your full music library with cover thumbnails and real `Fxx/XXXX.mp3` file paths.

- **Add music**: Click **`+ Add Music`** or **drag and drop** `.mp3`, `.m4a`, `.wav`, `.aac`, `.flac`, or `.ogg` files anywhere onto the window. FLAC/OGG files are auto-converted to iPod-native AAC.
- **Play directly from your iPod**: Double-click any song or click the blue play button to preview using the persistent bottom player.
- **Export back to PC**: Click **`Export`** to copy your iPod library to any folder on your computer organized cleanly as `Artist\Album\01 - Title.ext`.
- **Browse raw files**: Switch to the **Files** tab to inspect every physical file on the iPod mapped to its song title, or reveal it in Windows Explorer.

<div align="center">
<img src="docs/images/01-music-library-dark.png" alt="Step 1: Music Library" width="880" />
</div>

---

### 2. Fetch, Verify & Customize Album & Video Art

Open the **Artwork** tab in the left sidebar. PodFlow groups your songs by album and your videos by movie / TV series / music video / video podcast (showing items missing art first, with a **`Videos`** filter pill) and automatically preserves or recovers existing covers.

1. Click **`Fetch Missing`** (top-right) to pull music covers and Movie/TV/Music Video posters online - for personal videos without an online poster, PodFlow automatically captures a crisp frame from the video.
2. **Verify before saving** - nothing is written to your iPod until you click **Apply**:
   - **Green border (`Ready`)**: Approved cover queued to save.
   - **Amber border (`Skipped`)**: Ignored cover that will not be written.
   - Use the **4 quick icons** under each card:
     - **✓** Toggle **Ready / Skipped**
     - **↻** Cycle to the **next online match** (or capture the next scene frame on videos)
     - **🔍** Open the visual **Choose Cover** search picker (includes **`Grab Frame`** for videos)
     - **📁** Pick a `.jpg` / `.png` / `.bmp` cover from your PC
3. Click the green **`Apply (N)`** button to encode all RGB565 `.ithmb` thumbnails, update `ArtworkDB`, and re-sign `iTunesDB` in one step.

<div align="center">
<img src="docs/images/02-artwork-review-dark.png" alt="Step 2: Artwork Verification Grid" width="880" />
</div>

#### Manual Cover Picker (`Choose Cover`)
Click any album or video cover (or the **🔍** button) to open **Choose Cover**. Type any custom artist, album, movie, or TV show keywords, press **Enter**, and click any cover to stage it - or click **`Grab Frame`** (on videos) / **`From PC`** to pick a local image file.

<div align="center">
<img src="docs/images/03-cover-picker.png" alt="Step 2b: Choose Cover Modal" width="880" />
</div>

---

### 3. Manage iPod Video Categories & Video Art

Switch to the **Videos** tab to organize your videos across all native iPod Classic video menus: **Movies**, **TV Shows**, **Music Videos**, and **Video Podcasts**.

- **Filter by category**: Use the category bar (`All`, `Movies`, `TV Shows`, `Music Videos`, `Video Podcasts`) at the top. Clicking **`+ Add Video`** while viewing a category automatically assigns newly added videos to that category.
- **Instant category switching**: Click the category badge pill on any video row (e.g. `Movie` or `TV Show · S1E2`) to move it between Movies, TV Shows, Music Videos, and Video Podcasts right away.
- **Built-in video playback**: Double-click any video to watch in the slide-down player with overlay **Play/Pause**, **Stop**, and **Close** controls (or press `Space` / `Esc`).

<div align="center">
<img src="docs/images/07-videos-categories.png" alt="Step 3: Video Categories and Artwork" width="880" />
</div>

---

### 4. Edit Track Tags, TV Show Seasons & Cover Art

Click the **pencil icon** on any song or video to open **Edit Track**. You can update Title, Artist, Album, Genre, and **Category** (`Music`, `Movie`, `TV Show`, `Music Video`, `Video Podcast`, `Podcast`). Selecting **`TV Show`** unlocks native iPod **TV Show**, **Season**, and **Episode** fields (`MHOD 19/20` + `season_nr`/`episode_nr`). On videos, click **`Frame`** to capture and cycle scene frames right from the video, or use **`Search Art`** / **`File`**.

<div align="center">
<img src="docs/images/04-edit-track.png" alt="Step 4: Edit Track Modal" width="880" />
</div>

---

### 5. Convert & Transfer Videos for iPod Classic

iPod Classic hardware cannot play modern 1080p/4K, MKV, or High-Profile H.264 videos. PodFlow handles conversion and cover art automatically:

- **Quick way**: Drag and drop any video onto PodFlow, or click **`+ Add Video`** in the **Videos** tab. PodFlow converts it to hardware-safe iPod M4V and automatically captures a crisp poster frame (or preserves embedded cover art).
- **Full control**: Open the **Convert** tab, drop or click to select a video, pick a preset, choose its iPod **Category** (`Movie`, `TV Show`, `Music Video`, or `Video Podcast` - with **Show Name**, **Season**, and **Episode** for TV Shows), and optionally pick a custom cover image:
  - `iPod Classic · 640×480 H.264 (Best)` - Crisp TV-out & Classic 5.5G/6G/7G quality
  - `iPod Classic · 640×360 Widescreen` - 16:9 movies with zero distortion
  - `iPod 5G/Classic · 320×240 (Small)` - Native LCD resolution, smallest file size
  - `Legacy MPEG-4 · 640×480` - Maximum legacy compatibility
- Keep **`Transfer to iPod automatically`** checked and click **`Convert`**.

<div align="center">
<img src="docs/images/05-video-converter.png" alt="Step 5: Video Converter" width="880" />
</div>

---

### 6. Database Repair, Hash58 Signing, Backups & Safe Eject

Click **`Repair`** in the top-left device card at any time to open **Database & Signing**:

- **Hash58 Status**: Shows whether your iPod Classic / Nano FireWire GUID was detected automatically (or lets you type/paste your 16-hex-character USB serial manually if ever needed).
- **`Rebuild Database`**: Scans every audio/video file inside `iPod_Control\Music`, preserves existing tags & artwork, and rebuilds a fresh, Hash58-signed `iTunesDB` + `ArtworkDB` - ideal if your iPod ever shows *"0 Songs"* while storage is full.
- **`Restore Backup`**: Restores your untouched original `iTunesDB.podflow_orig` (and `ArtworkDB.podflow_orig`) in one click.
- **Safe Eject**: Always click the **⏏** eject icon in the device card (or Windows Safely Remove Hardware) before unplugging your iPod.

You can also switch between **Light / Dark** via the top-right sun/moon icon, or pick any of the **6 themes & 6 accent swatches** at the bottom-left of the sidebar.

<div align="center">
<img src="docs/images/06-database-repair-light.png" alt="Step 5: Light Theme and Database Repair Modal" width="880" />
</div>

---

## Supported iPod Models

| Model | Generation | Music & Art | Native Video | Signing |
|---|---|:---:|:---:|---|
| **iPod Classic 7th Gen** | 2009 (160 GB slim - MC293/MC297) | ✅ Full | ✅ H.264 640×480 | Hash58 (Auto) |
| **iPod Classic 6.5th Gen** | 2008 (120 GB - MB562/MB565) | ✅ Full | ✅ H.264 640×480 | Hash58 (Auto) |
| **iPod Classic 6th Gen** | 2007 (80/160 GB - MB029/MB145/MB147/MB150) | ✅ Full | ✅ H.264 640×480 | Hash58 (Auto) |
| **iPod Video 5G / 5.5G** | 2005-2006 (30/60/80 GB) | ✅ Full | ✅ H.264 640×480 | Standard |
| **iPod Nano 3rd & 4th Gen** | 2007-2008 | ✅ Full | ✅ H.264 | Hash58 (Auto) |
| **iPod Nano 1st & 2nd Gen** | 2005-2006 | ✅ Full | - | Standard |
| **iPod Mini 1st & 2nd Gen** | 2004-2005 | ✅ Full | - | Standard |

---

## Building from Source

No Visual Studio installation is required - Windows 10/11 already includes the `.NET Framework 4.8` C# compiler (`csc.exe`).

```cmd
git clone https://github.com/graythalon/ipog.git
cd ipog
build.bat
```

This compiles `PodFlow.exe` in ~2 seconds. For video transcoding when running from source, place `ffmpeg.exe` inside `tools\ffmpeg.exe` (or ensure `ffmpeg` is on your Windows `PATH`).

### Project Layout

```text
ipog/
├── assets/                       # Multi-res Windows .ico & embedded PNG icon
├── docs/images/                  # User guide screenshots
├── src/
│   ├── Program.cs                # [STAThread] WPF application entry point
│   ├── MainWindow.cs             # Native WPF UI, Artwork grid, Cover Picker, Media Player
│   ├── Database/
│   │   ├── ItunesDbHash58.cs     # Hash58 cryptographic signer for Classic 6G/6.5G/7G & Nano
│   │   ├── ItunesDbParser.cs     # Binary iTunesDB parser (mhbd/mhsd/mhit/mhod/playlists)
│   │   ├── ItunesDbWriter.cs     # Binary iTunesDB generator (v0x30, mhod 52/53, mhla/mhli)
│   │   └── ArtworkDbManager.cs   # ArtworkDB + RGB565LE .ithmb engine & ID3/MP4 art extractor
│   ├── Models/
│   │   ├── IpodDevice.cs         # USB drive detector, model identifier & storage monitor
│   │   ├── IpodHardwareProbe.cs  # Win32 USB FireWire GUID probe & safe volume lock/eject
│   │   ├── TrackItem.cs          # Track metadata & lazy WPF thumbnail model
│   │   ├── AlbumArtGroup.cs      # Smart album grouping & verification state model
│   │   └── Playlist.cs           # Playlist model
│   ├── Storage/
│   │   ├── IpodFileManager.cs    # Durable atomic sync, backups, Fxx distribution & export
│   │   └── OnlineArtworkFetcher.cs # iTunes + Deezer cover search & JPEG normalizer
│   ├── Converter/
│   │   ├── TranscodePreset.cs    # iPod Classic hardware-safe FFmpeg encoding presets
│   │   └── VideoConverter.cs     # Async FFmpeg runner with live progress/FPS/ETA
│   └── UI/
│       ├── ThemeManager.cs       # 6 themes + 6 dynamic accents
│       └── ModernControls.cs     # Custom Fluent WPF templates, scrollbars, sliders, icons
├── build.bat                     # One-click native .NET 4.8 compiler script
├── start.bat                     # Quick launcher
├── PodFlow.csproj                # MSBuild / Visual Studio project file
├── LICENSE                       # MIT License
└── THIRD_PARTY_NOTICES.md        # BSD 3-Clause Hash58 & FFmpeg notices
```

---

## License

Released under the [MIT License](LICENSE). See [THIRD_PARTY_NOTICES.md](THIRD_PARTY_NOTICES.md) for third-party acknowledgments (including the BSD 3-Clause `libgpod` Hash58 port and optional bundled `ffmpeg.exe`).
