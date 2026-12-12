<img src="assets/logo.png" width="128" alt="RadialConvert logo">

# RadialConvert — right-click file converter for Windows

Convert images, audio, and video directly from Windows File Explorer. Right-click a file, choose **Convert...**, and select an output format from the radial menu at your cursor. RadialConvert processes files locally and saves the result beside the original. If the output name is taken, it adds a number.

**[Download for Windows x64](https://github.com/rohit357/RadialConvert/releases)** · [Installation](#install-on-windows) · [Supported formats](#supported-formats) · [Portable use](#portable-use)

⭐ If RadialConvert saves you a few clicks, click **Star** at the top right to help others find it.

![RadialConvert motion demo showing the Explorer right-click workflow and WebP to JPG, WAV to MP3, and MP4 to GIF conversions](assets/radialconvert-motion.gif)

## What can I convert?

| Task | Example | Tool |
| --- | --- | --- |
| Change an image format | Convert WebP to PNG or PNG to JPG | ImageMagick |
| Extract audio from a video | Save the audio from MP4 or WebM as MP3 or WAV | FFmpeg |
| Convert video or make a GIF | Convert MKV to MP4 or turn an MP4 clip into an animated GIF | FFmpeg |
| Convert an audio file | Convert FLAC to MP3 or Opus to WAV | FFmpeg |

For compatible video streams, RadialConvert can change the container without re-encoding. Longer jobs show progress and can run in a compact pill while you work.

## Install on Windows

1. Download the **win-x64 setup executable** from [GitHub Releases](https://github.com/rohit357/RadialConvert/releases).
2. Run setup as your normal Windows user. It includes the .NET desktop runtime and adds **Convert...** to Explorer for supported files.
3. Install the backend for your files. For audio and video, install FFmpeg. For images, install ImageMagick.

```powershell
winget install Gyan.FFmpeg
winget install ImageMagick.ImageMagick
```

A grey format on the wheel means its backend is unavailable. Hover over it for installation help.

## How to convert a file in Explorer

![Real Windows Explorer walkthrough showing the Convert context menu, the radial format picker, and conversion progress](assets/radialconvert-demo.gif)

1. Right-click a single supported file. On Windows 11, choose **Show more options** or select the file and press **Shift+F10**.
2. Select **Convert...**, then click a format. Before choosing, Esc, an outside click, or switching focus dismisses the wheel. Active conversions keep running when you work elsewhere.
3. **Hide** collapses the wheel into a draggable progress pill. Click it to expand. Click **×** or press Esc twice within three seconds to cancel. A separate launch opens its own wheel. Up to two FFmpeg jobs run at once.
4. When conversion finishes, choose **Open** or **Show in folder**. The result closes after four seconds of unhovered time. A failure stays open with **Copy details**. If the output folder denies creation, choose **Save there** to retry in Documents/Converted.

FFmpeg estimates percentage and ETA using the duration reported by ffprobe. Place ffprobe.exe beside ffmpeg.exe to enable duration detection. When duration is missing, progress is indeterminate. Timeouts scale with duration. Compatible container changes copy streams and fall back to encoding when needed. A forcibly interrupted job can leave a temporary file until the next conversion in that output folder.

## Supported formats

<!-- formats:start -->
| Input | Outputs |
| --- | --- |
| png | jpg, webp, bmp, tiff, ico |
| jpg | png, webp, bmp, tiff, ico |
| jpeg | png, webp, bmp, tiff, ico |
| webp | png, jpg, bmp, tiff, ico |
| bmp | png, jpg, webp, tiff, ico |
| tiff | png, jpg, webp, bmp, ico |
| ico | png, jpg, webp, bmp, tiff |
| mp4 | mkv, webm, mov, avi, mp3, wav, gif |
| mkv | mp4, webm, mov, avi, mp3, wav, gif |
| webm | mp4, mkv, mov, avi, mp3, wav, gif |
| mov | mp4, mkv, webm, avi, mp3, wav, gif |
| avi | mp4, mkv, webm, mov, mp3, wav, gif |
| mp3 | wav, flac, ogg, opus |
| wav | mp3, flac, ogg, opus |
| flac | mp3, wav, ogg, opus |
| ogg | mp3, wav, flac, opus |
| opus | mp3, wav, flac, ogg |
<!-- formats:end -->

Both JPG and JPEG inputs are supported. Other image formats offer one JPG output. Image conversion uses the first frame or page. Audio extraction requires an audio stream in the source video.

## Portable use

Extract the entire portable zip to a permanent folder. From that folder:

```powershell
.\RadialConvert.exe "C:\media\sample.png"
.\RadialConvert.exe --install-shell
```

The command-line file conversion works without shell registration. The two shell flags run silently. A zero exit code indicates success.

## Uninstall

For a setup installation, uninstall **RadialConvert** from Windows Settings under Apps. For a portable copy, run the following before moving or deleting its folder:

```powershell
.\RadialConvert.exe --uninstall-shell
```

The app tracks its per-user Explorer keys in `%LOCALAPPDATA%\RadialConvert\installed-keys.txt`. Updating an existing verb saves its previous values in a sibling registry backup.

## Add a conversion

Edit `conversions.json` next to the executable, or edit the repository copy and rebuild. Under the input extension, add an output entry with one array element per process argument:

```json
{"outputExt":"webp","backend":"ImageMagick","argsTemplate":["{input}[0]","-quality","85","{output}"]}
```

Use `FFmpeg` or `ImageMagick`. The app supplies the input and output paths as arguments. Re-register after adding input extensions. Unregister first when removing input extensions. After editing the repository matrix, regenerate the table with `.\scripts\update-formats.ps1`.

## Development and packaging

Use the .NET 8 SDK on Windows. Packaging also requires Inno Setup 6. The release version is set in `Directory.Build.props`.

```powershell
dotnet build -c Release
dotnet test -c Release --no-build
.\scripts\package.ps1
```

The packaging script writes the installer, portable zip and SHA256SUMS.txt under `artifacts\release\<version>`. Each matching version tag triggers the GitHub release workflow.

## Known limitations

- Windows 10 and clean-machine installation are untested.
- Measured startup is about 0.45 seconds on the development machine.
- Windows 11 uses the classic context menu. Top-level menu integration is planned for a later phase.
- Select one file at a time. The release packages target Windows x64.
- The installer is unsigned. Windows SmartScreen may display a warning.

Created by [rohit357](https://github.com/rohit357). RadialConvert is distributed under the [MIT license](LICENSE). See [third-party notices](THIRD_PARTY_NOTICES.md) for the runtime and external tools.
