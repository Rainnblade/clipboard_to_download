# Clipboard to Download

A small Windows tray app that saves the image or text on your clipboard to your Downloads
folder. It's useful when a website's upload dialog wants a file, but all you have is a
screenshot or some copied text on the clipboard.

## Download

1. Go to the [latest release](https://github.com/Rainnblade/clipboard_to_download/releases/latest)
   and download `ClipboardToDownload.exe`.
2. Run it. You don't need to install anything; it runs from wherever you put the file.

Windows may show **"Windows protected your PC"** the first time, because the app isn't
code-signed. Click **More info → Run anyway**. The full source is in this repository if
you'd rather [build it yourself](#build).

## Use

- **Left-click the tray icon** to save what's on the clipboard.
- **Press your hotkey** from anywhere to do the same. The first time you start the app, a
  welcome window explains how to use it and lets you pick a hotkey, or *Skip* to use only
  the tray icon. You can set or change the hotkey later with right-click → *Set hotkey...*.
- Images are saved as `clipboard_YYYY-MM-DD_HH-mm-ss.png` in your Downloads folder, and text
  as `clipboard_YYYY-MM-DD_HH-mm-ss.txt` (UTF-8). If the clipboard holds both, the image wins.
  Turn text saving off with right-click → *Save text too*.
  Click the notification to open that file in Explorer.
- Forgot how it works? Right-click the tray icon → *Help*.

The app saves screenshots, images copied from browsers or apps (keeping transparency when
the source provides PNG data), and image files copied in File Explorer.

The hotkey is stored in `%APPDATA%\ClipboardToDownload\hotkey.txt`. Delete that file to see the
welcome window again.

## Build

You only need Windows. The C# compiler that comes with Windows (.NET Framework 4) builds it.

```powershell
.\build.ps1        # from PowerShell
```
```bash
./build.sh         # from WSL
```

The output is `bin\ClipboardToDownload.exe`.

## Start with Windows

Press `Win+R`, run `shell:startup`, and put a shortcut to `ClipboardToDownload.exe` in that folder.

## Making a release

Push a version tag and GitHub Actions builds the `.exe` and attaches it to a release:

```bash
git tag v1.0.1
git push origin v1.0.1
```
