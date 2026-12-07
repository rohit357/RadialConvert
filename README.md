# RadialConvert

RadialConvert is an MIT-licensed Windows 10/11 WPF utility for converting a local file from a wheel at the cursor. Phase 1 launches from the command line.

## Run

Install the .NET 8 SDK to build. The built app requires the .NET 8 Desktop Runtime. For enabled slices, install ImageMagick 7 (`magick.exe`) or FFmpeg (`ffmpeg.exe`) and make the executable available on PATH. RadialConvert also checks common installation folders. Restore the xUnit packages once before building or testing offline. The app runs offline.

From the repository root in PowerShell:

```powershell
dotnet build
dotnet test
.\src\RadialConvert\bin\Debug\net8.0-windows\RadialConvert.exe "C:\path\to\file.png"
```

Click a format to convert. A grey slice explains which backend to install when you hover. With more than eight outputs, select **More** to reveal the outer ring. Esc, clicking outside, or switching focus dismisses the wheel and cancels an active conversion. The center shows progress and success. Hover over **Failed** for the backend error, then select a format to retry. Conversions time out after 30 minutes.

Completed files appear beside the input. If the name is taken, the app tries `name (1).ext`, then `name (2).ext`. Image conversions use the first frame or page. Video conversions use the first video stream and optional first audio stream. MP3/WAV extraction requires an audio stream.

## Add a conversion

Edit `conversions.json` and rebuild to copy it beside the executable, or edit the deployed copy. Each input extension maps to an ordered array of slices. For example:

```json
{
  "png": [
    {
      "outputExt": "webp",
      "backend": "ImageMagick",
      "argsTemplate": ["{input}[0]", "-quality", "85", "{output}"]
    }
  ]
}
```

Use one array element per process argument. The app substitutes `{input}` and `{output}` directly, so paths need no shell quoting. Use the existing backend names `ImageMagick` and `FFmpeg` and a single-file output. New routes using these backends require only a JSON edit.
