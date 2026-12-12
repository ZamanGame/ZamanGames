param(
    [Parameter(Mandatory = $true)][string]$Setup,
    [Parameter(Mandatory = $true)][string]$OutDir
)

# Walks the installer's own pages on a real Windows desktop: a real press on the real button, and a
# picture of each page. The pages after the first were never seen before, and a silent install says
# nothing about how they look.
#
# Run with Windows PowerShell (5.1): the UI Automation client assemblies ship with .NET Framework and
# are not loadable from PowerShell 7.

Add-Type -AssemblyName System.Drawing
Add-Type -AssemblyName UIAutomationClient
Add-Type -AssemblyName UIAutomationTypes

Add-Type @"
using System;
using System.Runtime.InteropServices;
public static class NativeClick {
    [DllImport("user32.dll")] public static extern bool SetCursorPos(int x, int y);
    [DllImport("user32.dll")] public static extern void mouse_event(uint flags, uint dx, uint dy, uint data, UIntPtr extra);
    [DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr hWnd);
    [DllImport("user32.dll")] public static extern bool GetWindowRect(IntPtr hWnd, out RECT rect);
    [StructLayout(LayoutKind.Sequential)] public struct RECT { public int Left, Top, Right, Bottom; }
}
"@

New-Item -ItemType Directory -Force -Path $OutDir | Out-Null

function Get-Window($process) {
    for ($i = 0; $i -lt 40; $i++) {
        $process.Refresh()
        if ($process.HasExited) { throw "the installer exited before its window appeared" }
        if ($process.MainWindowHandle -ne [IntPtr]::Zero) { return $process.MainWindowHandle }
        Start-Sleep -Milliseconds 500
    }
    throw "the installer window never appeared"
}

function Save-WindowShot([IntPtr]$handle, [string]$name) {
    $rect = New-Object NativeClick+RECT
    [void][NativeClick]::GetWindowRect($handle, [ref]$rect)
    $width = $rect.Right - $rect.Left
    $height = $rect.Bottom - $rect.Top
    if ($width -le 0 -or $height -le 0) { throw "the installer window has no size" }
    $bitmap = New-Object System.Drawing.Bitmap $width, $height
    $graphics = [System.Drawing.Graphics]::FromImage($bitmap)
    $graphics.CopyFromScreen($rect.Left, $rect.Top, 0, 0, (New-Object System.Drawing.Size $width, $height))
    $graphics.Dispose()
    $path = Join-Path $OutDir $name
    $bitmap.Save($path, [System.Drawing.Imaging.ImageFormat]::Png)
    $bitmap.Dispose()
    $bytes = (Get-Item $path).Length
    Write-Host "::warning::installer page $name : ${width}x${height}, $bytes bytes"
    return $path
}

function Press-Button([IntPtr]$handle, [string]$automationId) {
    $root = [System.Windows.Automation.AutomationElement]::FromHandle($handle)
    $condition = New-Object System.Windows.Automation.PropertyCondition(
        [System.Windows.Automation.AutomationElement]::AutomationIdProperty, $automationId)
    $button = $null
    for ($i = 0; $i -lt 20 -and $null -eq $button; $i++) {
        $button = $root.FindFirst([System.Windows.Automation.TreeScope]::Descendants, $condition)
        if ($null -eq $button) { Start-Sleep -Milliseconds 300 }
    }
    if ($null -eq $button) { throw "no button with automation id '$automationId' on this page" }

    $rect = $button.Current.BoundingRectangle
    $x = [int]($rect.X + $rect.Width / 2)
    $y = [int]($rect.Y + $rect.Height / 2)
    Write-Host "::warning::pressing '$($button.Current.Name)' at $x,$y (rect $([int]$rect.X),$([int]$rect.Y) $([int]$rect.Width)x$([int]$rect.Height))"

    [void][NativeClick]::SetForegroundWindow($handle)
    Start-Sleep -Milliseconds 300
    [void][NativeClick]::SetCursorPos($x, $y)
    Start-Sleep -Milliseconds 200
    [NativeClick]::mouse_event(0x0002, 0, 0, 0, [UIntPtr]::Zero)
    [NativeClick]::mouse_event(0x0004, 0, 0, 0, [UIntPtr]::Zero)
    Start-Sleep -Milliseconds 800
}

$process = Start-Process -FilePath $Setup -PassThru
$handle = Get-Window $process

# A picture taken the instant the window appears can catch a half-painted page; 900 ms costs
# nothing and the page is complete in the frame.
Start-Sleep -Milliseconds 900
Save-WindowShot $handle '01-welcome.png' | Out-Null
Press-Button $handle '1'

# The directory page is photographed the instant it opens, and the run that did that produced a
# picture of an empty page: the header was painted and the path box and buttons were not. The press
# on the next line found the button at its rect a moment later, so the page was fine and the picture
# was early. It gets a moment to finish painting before the shutter.
Start-Sleep -Milliseconds 900
Save-WindowShot $handle '02-directory.png' | Out-Null
Press-Button $handle '1'

# The install itself is quick: the progress page is photographed straight away, before it turns into
# the finish page, otherwise the picture is a second copy of the finish page.
# Late enough that the bar has filled: at 400 ms the install had barely started and the picture
# showed an empty track, which reads as a broken page rather than a page at work.
Start-Sleep -Milliseconds 900
Save-WindowShot $handle '03-installing.png' | Out-Null

# The last page has its own button, and pressing it closes the installer.
for ($i = 0; $i -lt 40; $i++) {
    if ($process.HasExited) { break }
    Start-Sleep -Milliseconds 500
}
if (-not $process.HasExited) {
    Save-WindowShot $handle '04-finish.png' | Out-Null
    # The window can close between the check and the press, and a dead handle throws. The picture is
    # already taken at that point, so the press is allowed to fail.
    try { Press-Button $handle '1' } catch { Write-Host "::warning::the installer closed before the finish button was pressed" }
    Start-Sleep -Seconds 2
}

if (-not $process.HasExited) { try { $process.Kill() } catch { } }

$missing = @('01-welcome.png', '02-directory.png', '03-installing.png', '04-finish.png') |
    Where-Object { -not (Test-Path (Join-Path $OutDir $_)) }
if ($missing.Count -gt 0) {
    Write-Host ("::error::installer pages that were not captured: " + ($missing -join ', '))
    exit 1
}

Write-Host "::warning::installer pages written to $OutDir"
