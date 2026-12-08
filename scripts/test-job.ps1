# Windows interactive smoke test. Requires ffmpeg on PATH and an unlocked desktop.
[CmdletBinding()]
param([string]$ExePath = "$PSScriptRoot\..\src\RadialConvert\bin\Release\net8.0-windows\RadialConvert.exe")
$ErrorActionPreference = 'Stop'
$exe = (Get-Item -LiteralPath $ExePath).FullName
$dir = Join-Path ([IO.Path]::GetTempPath()) ('RadialConvert-ui-' + [guid]::NewGuid())
[IO.Directory]::CreateDirectory($dir) | Out-Null
$source = Join-Path $dir 'long.mp4'
Add-Type -AssemblyName UIAutomationClient,UIAutomationTypes,WindowsBase
Add-Type -TypeDefinition @'
using System;
using System.Runtime.InteropServices;
public static class WheelSmoke {
  [StructLayout(LayoutKind.Sequential)] public struct Rect { public int L,T,R,B; }
  [StructLayout(LayoutKind.Sequential)] public struct Point { public int X,Y; }
  delegate bool Visitor(IntPtr h, IntPtr data);
  [DllImport("user32")] static extern bool EnumWindows(Visitor visit, IntPtr data);
  [DllImport("user32")] static extern bool IsWindowVisible(IntPtr h);
  [DllImport("user32")] static extern uint GetWindowThreadProcessId(IntPtr h,out int process);
  [DllImport("user32")] public static extern bool GetWindowRect(IntPtr h,out Rect rect);
  [DllImport("user32")] static extern IntPtr WindowFromPoint(Point pos);
  [DllImport("user32")] static extern bool SetCursorPos(int x,int y);
  [DllImport("user32")] public static extern void mouse_event(int flags,int x,int y,int data,IntPtr extra);
  [DllImport("user32")] public static extern IntPtr SetThreadDpiAwarenessContext(IntPtr context);
  public static IntPtr Window(int id) {
    IntPtr result=IntPtr.Zero;
    EnumWindows(delegate(IntPtr h,IntPtr unused) {
      int pid; GetWindowThreadProcessId(h,out pid);
      if(pid==id && IsWindowVisible(h)){result=h;return false;} return true;
    },IntPtr.Zero);return result;
  }
  public static void Click(int pid,int x,int y) {
    int owner; GetWindowThreadProcessId(WindowFromPoint(new Point{X=x,Y=y}),out owner);
    if(owner!=pid)throw new Exception("Test point is obscured");
    SetCursorPos(x,y);mouse_event(2,0,0,0,IntPtr.Zero);mouse_event(4,0,0,0,IntPtr.Zero);
  }
}
'@
function Wheel($process) {
    for ($i=0;$i -lt 80;$i++) {
        $h=[WheelSmoke]::Window($process.Id)
        if($h -ne [IntPtr]::Zero){return $h}
        Start-Sleep -Milliseconds 100
    }
    throw 'Wheel did not appear'
}
function Press($handle,$name) {
    $root=[Windows.Automation.AutomationElement]::FromHandle($handle)
    $condition=[Windows.Automation.PropertyCondition]::new([Windows.Automation.AutomationElement]::NameProperty,$name)
    for($i=0;$i -lt 30;$i++){
        $element=$root.FindFirst([Windows.Automation.TreeScope]::Descendants,$condition)
        if($element){$element.GetCurrentPattern([Windows.Automation.InvokePattern]::Pattern).Invoke();return}
        Start-Sleep -Milliseconds 100
    }
    throw "Missing control $name"
}
$first=$null
$second=$null
$dpi=[WheelSmoke]::SetThreadDpiAwarenessContext([IntPtr](-4))
try {
    ffmpeg -nostdin -v error -f lavfi -i testsrc2=size=640x360:rate=24 -t 5 -c:v libx264 -preset ultrafast (Join-Path $dir 'seed.mp4')
    if($LASTEXITCODE){throw 'Cannot generate video'}
    ffmpeg -nostdin -v error -stream_loop 119 -i (Join-Path $dir 'seed.mp4') -c copy $source
    if($LASTEXITCODE){throw 'Cannot extend video'}
    $first=Start-Process $exe -ArgumentList ('"{0}"' -f $source) -PassThru
    $h=Wheel $first
    Start-Sleep -Milliseconds 900
    $rect=[WheelSmoke+Rect]::new()
    [void][WheelSmoke]::GetWindowRect($h,[ref]$rect)
    $entries=(Get-Content -Raw (Join-Path (Split-Path $exe) 'conversions.json')|ConvertFrom-Json).mp4
    $angle=-[Math]::PI/2 + 2*[Math]::PI*[array]::IndexOf($entries.outputExt,'webm')/$entries.Count
    $width=$rect.R-$rect.L
    [WheelSmoke]::Click($first.Id,$rect.L+$width*(0.5+0.34*[Math]::Cos($angle)),$rect.T+$width*(0.5+0.34*[Math]::Sin($angle)))
    Start-Sleep -Seconds 2
    $child=@(Get-CimInstance Win32_Process -Filter "ParentProcessId=$($first.Id) AND Name='ffmpeg.exe'")
    if($child.Count -ne 1){throw 'No running encoder'}
    $second=Start-Process $exe -ArgumentList ('"{0}"' -f $source) -PassThru
    $other=Wheel $second
    Start-Sleep -Milliseconds 500
    [void][WheelSmoke]::GetWindowRect($other,[ref]$rect)
    [WheelSmoke]::Click($second.Id,($rect.L+$rect.R)/2,($rect.T+$rect.B)/2)
    if($first.HasExited -or !(Get-Process -Id $child.ProcessId -ErrorAction SilentlyContinue)){throw 'Other wheel cancelled the active job'}
    $second.Kill();$second.WaitForExit()
    Press $h 'Hide'
    Start-Sleep -Milliseconds 300
    [void][WheelSmoke]::GetWindowRect($h,[ref]$rect)
    if(($rect.R-$rect.L) -lt 2*($rect.B-$rect.T)){throw 'Pill not displayed'}
    Press $h ([char]215).ToString()
    if(!(Get-Process -Id $child.ProcessId -ErrorAction SilentlyContinue)){throw 'First cancel killed the encoder'}
    Press $h 'Sure?'
    if(!$first.WaitForExit(8000)){throw 'Cancelled wheel did not close'}
    if(Get-Process -Id $child.ProcessId -ErrorAction SilentlyContinue){throw 'Encoder survived'}
    if(@(Get-ChildItem $dir -Filter '.radial-*').Count -or (Test-Path (Join-Path $dir 'long.webm'))){throw 'Partial output survived'}
    'Independent wheels, outside click, compact pill, confirmed cancel, process and file cleanup passed.'
} finally {
    foreach($proc in @($first,$second)){if($proc -and !$proc.HasExited){$proc.Kill();$proc.WaitForExit()}}
    [void][WheelSmoke]::SetThreadDpiAwarenessContext($dpi)
    if([IO.Path]::GetDirectoryName([IO.Path]::GetFullPath($dir)) -eq [IO.Path]::GetTempPath().TrimEnd('\')){
        Remove-Item -LiteralPath $dir -Recurse -Force
    }
}
