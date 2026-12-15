# Captures the charts app's four tabs for itch.io, as itch/screenshots/charts-app/dark-0*.png.
#
# Unlike render.ps1, this photographs the real window rather than building pages, so it needs
# the app running first (dark is its default theme) and HITRAN data in data/:
#
#   $p = Start-Process artifacts\charts-native\climatecolumn-charts.exe -PassThru
#   # wait until the first sweep finishes and the CPU goes quiet, then:
#   .\itch\screenshots\src\shoot-charts.ps1 -ProcessId $p.Id -OutDir itch\screenshots\charts-app `
#       -Prefix dark -Tabs 'CO₂ response','Both gases','Methane','Absorption bands'
#
# It resizes the window so its visible frame is exactly 1920x1080, selects each tab through UI
# Automation, waits for that tab's sweep to finish (the CPU going quiet), and saves a PrintWindow
# capture cropped to the DWM frame, so the invisible resize borders are not in the image.
# Both gases and Methane each run their own sweep first, a few minutes apiece. Leave the window
# alone while it runs: the pointer's hover readout would be captured too, and closing the window
# ends the run. -ToggleTheme presses the theme button first, for light screenshots.
param([int] $ProcessId, [string] $OutDir, [string[]] $Tabs, [string] $Prefix, [switch] $ToggleTheme)

Add-Type -AssemblyName UIAutomationClient, UIAutomationTypes
Add-Type -ReferencedAssemblies System.Drawing -TypeDefinition @'
using System; using System.Drawing; using System.Runtime.InteropServices;
public static class Win {
  [StructLayout(LayoutKind.Sequential)] public struct RECT { public int L, T, R, B; }
  [DllImport("user32.dll")] public static extern bool GetWindowRect(IntPtr h, out RECT r);
  [DllImport("user32.dll")] public static extern bool MoveWindow(IntPtr h, int x, int y, int w, int hh, bool p);
  [DllImport("user32.dll")] public static extern bool ShowWindow(IntPtr h, int c);
  [DllImport("user32.dll")] public static extern bool PrintWindow(IntPtr h, IntPtr dc, uint f);
  [DllImport("dwmapi.dll")] public static extern int DwmGetWindowAttribute(IntPtr h, int a, out RECT r, int s);
  public static RECT Frame(IntPtr h) { RECT r; DwmGetWindowAttribute(h, 9, out r, 16); return r; }
  public static void Fit(IntPtr h, int w, int hh) {
    ShowWindow(h, 9);
    RECT o, f; GetWindowRect(h, out o); f = Frame(h);
    int extraW = (o.R - o.L) - (f.R - f.L), extraH = (o.B - o.T) - (f.B - f.T);
    MoveWindow(h, 0 - (f.L - o.L), 0, w + extraW, hh + extraH, true);
  }
  public static string Shot(IntPtr h, string path) {
    RECT o, f; GetWindowRect(h, out o); f = Frame(h);
    using (var full = new Bitmap(o.R - o.L, o.B - o.T)) {
      using (var g = Graphics.FromImage(full)) { var dc = g.GetHdc(); PrintWindow(h, dc, 2); g.ReleaseHdc(dc); }
      var crop = new Rectangle(f.L - o.L, f.T - o.T, f.R - f.L, f.B - f.T);
      using (var b = full.Clone(crop, full.PixelFormat)) { b.Save(path, System.Drawing.Imaging.ImageFormat.Png); return b.Width + "x" + b.Height; }
    }
  }
}
'@

function Wait-Idle([int] $Id) {
    $quiet = 0
    for ($t = 0; $t -lt 600; $t += 3) {
        $c1 = (Get-Process -Id $Id).CPU; Start-Sleep 3; $d = (Get-Process -Id $Id).CPU - $c1
        if ($d -lt 0.3) { $quiet++ } else { $quiet = 0 }
        if ($quiet -ge 2) { return $t }
    }
    return -1
}

$p = Get-Process -Id $ProcessId
$h = $p.MainWindowHandle
[Win]::Fit($h, 1920, 1080)
Start-Sleep 1
$root = [Windows.Automation.AutomationElement]::FromHandle($h)
$C = [Windows.Automation.TreeScope]::Descendants

function Find([string] $name, $type) {
    $cond = New-Object Windows.Automation.AndCondition(
        (New-Object Windows.Automation.PropertyCondition([Windows.Automation.AutomationElement]::NameProperty, $name)),
        (New-Object Windows.Automation.PropertyCondition([Windows.Automation.AutomationElement]::ControlTypeProperty, $type)))
    $root.FindFirst($C, $cond)
}

if ($ToggleTheme) {
    $b = Find 'Dark' ([Windows.Automation.ControlType]::Button)
    if ($b) { $b.GetCurrentPattern([Windows.Automation.InvokePattern]::Pattern).Invoke(); Start-Sleep 1; 'theme toggled' } else { 'no Dark button' }
}

$i = 0
foreach ($tab in $Tabs) {
    $i++
    $el = Find $tab ([Windows.Automation.ControlType]::TabItem)
    if (-not $el) { "tab not found: $tab"; continue }
    $el.GetCurrentPattern([Windows.Automation.SelectionItemPattern]::Pattern).Select()
    $waited = Wait-Idle $ProcessId
    Start-Sleep 1
    $file = Join-Path $OutDir ('{0}-{1:00}-{2}.png' -f $Prefix, $i, ($tab -replace '[^A-Za-z0-9]+', '-').Trim('-').ToLower())
    "$tab -> $(Split-Path $file -Leaf) $([Win]::Shot($h, $file)) after ${waited}s"
}
