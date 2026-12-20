# Orbit for macOS

The macOS edition of Orbit, built with [Avalonia 12](https://avaloniaui.net/) on .NET 10 for both **Apple Silicon (`osx-arm64`)** and **Intel (`osx-x64`)** Macs. It is the same app as the Windows and Linux versions — same window, views, tabs, fuzzy search, quick preview, archives, disk space map, media conversion, locked folders, themes, and icon packs — with native macOS integrations and `⌘` Command shortcuts.

## Install

1. Download **`Orbit-1.0.4-osx-arm64.zip`** (Apple Silicon: M1/M2/M3/M4) or **`Orbit-1.0.4-osx-x64.zip`** (Intel Mac) from the [Releases page](https://github.com/danny19862025/orbit-file-manager/releases/latest).
2. Double-click the `.zip` to unpack **`Orbit.app`**, then drag **`Orbit.app`** into **`/Applications`**.
3. **First launch (unsigned app):** Because Orbit is not yet notarised with an Apple Developer certificate, macOS Gatekeeper may warn on first launch. Either **Control-click `Orbit.app` › Open**, or clear the quarantine flag once in Terminal:

```sh
xattr -cr /Applications/Orbit.app
```

Everything Orbit needs is bundled inside `Orbit.app` — no .NET runtime install required.

### Optional CLI command (`orbit`)

To launch Orbit from Terminal (e.g. `orbit .` or `orbit --space ~/Downloads`), symlink the binary inside the app bundle:

```sh
sudo ln -sf /Applications/Orbit.app/Contents/MacOS/orbit /usr/local/bin/orbit
```

### Optional Homebrew helpers

macOS already includes `sips`, `qlmanage`, `diskutil`, `hdiutil`, `open`, and `osascript` out of the box (so HEIC/AVIF/TIFF/BMP/GIF conversion, PDF & video thumbnails, DMG/ISO mounting, and Finder/Mail integration work with zero extra installs). Install these optional helpers for inline video playback and video/audio conversion:

```sh
brew install mpv ffmpeg poppler rclone
```

| Tool | Used for |
|---|---|
| `mpv` | Playing videos and music inline inside Quick Preview |
| `ffmpeg` | Video & audio conversion (`MP4`, `WEBM`, `GIF`, `MP3`, `M4A`, `OGG`, `WAV`) |
| `poppler` (`pdftoppm`, `pdfinfo`) | Multi-page PDF preview inside Quick Preview |
| `rclone` | Optional cloud drive mounts |

## What's different on macOS

| Area | On macOS |
|---|---|
| Shortcuts | Native **`⌘` Command** shortcuts (`⌘K` Find anything, `⌘T` / `⌘W` tabs, `⌘\` split pane, `⌘I` Properties, `⌘⌫` Move to Trash, `⌘⇧.` hidden files, `Space` Quick preview). |
| Trash | Uses your Mac's **`~/.Trash`** and per-volume `.Trashes/<uid>`, with Restore, Delete permanently, and Empty Trash. |
| Drives & disk images | Lists `/` (*Macintosh HD*) and mounted **`/Volumes/*`** drives, **Eject** via `diskutil`, and **Mount** `.dmg` / `.iso` / `.img` images via `hdiutil`. |
| Network & cloud | Native macOS **SMB** & **WebDAV** mounting into `/Volumes`, built-in **SSH.NET SFTP**, plus automatic detection of **iCloud Drive** and `~/Library/CloudStorage` (Google Drive, OneDrive, Dropbox). |
| Appearance & vibrancy | **System / Wallpaper** theme follows macOS Dark/Light mode and System Settings Accent Colour live; **Translucent window** uses native macOS vibrancy. |
| Finder & Terminal | **Open in Finder**, **Reveal in Finder** (`open -R`), **Finder Get Info**, and **Open in Terminal** (Ghostty, iTerm2, Warp, WezTerm, Alacritty, kitty, or Terminal.app). |
| Vaults & settings | Locked folders (`.orbitlock`) and `settings.json` use the exact same format across Windows, Linux, and macOS. |

## Where Orbit keeps its data

| Path | Contents |
|---|---|
| `~/Library/Application Support/Orbit/settings.json` | All settings (same format as Windows & Linux). |
| `~/Library/Application Support/Orbit/error.log` | Error log, if any. |
| `~/Library/Caches/Orbit/search-index.bin` | *Find anything* search index (safe to delete). |

## Build from source

Requires the [.NET 10 SDK](https://dotnet.microsoft.com/download).

```sh
dotnet run --project macos                  # run from source on macOS
macos/build-release.sh osx-arm64            # dist/Orbit-<version>-osx-arm64.zip (+ .dmg on macOS)
macos/build-release.sh osx-x64              # dist/Orbit-<version>-osx-x64.zip (+ .dmg on macOS)
```
