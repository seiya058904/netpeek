param(
    [Parameter(Mandatory=$true)][string]$Executable,
    [string]$Icon,
    [string]$PreviewDirectory
)
$ErrorActionPreference='Stop'
if (!$Icon) { $Icon=Join-Path $PSScriptRoot '..\assets\NetPeek.ico' }
Add-Type -AssemblyName System.Drawing
if (!('NetPeekShellIcon' -as [type])) {
    Add-Type @'
using System;
using System.Runtime.InteropServices;
public static class NetPeekShellIcon {
    [DllImport("shell32.dll", CharSet=CharSet.Unicode)]
    public static extern int SHDefExtractIcon(string path, int index, uint flags, out IntPtr icon, IntPtr small, uint size);
    [DllImport("user32.dll")] public static extern bool DestroyIcon(IntPtr handle);
}
'@
}
$artifact=(Resolve-Path -LiteralPath $Executable).Path
$bytes=[IO.File]::ReadAllBytes((Resolve-Path -LiteralPath $Icon).Path)
$assembly=[Reflection.Assembly]::Load([IO.File]::ReadAllBytes($artifact))
$stream=$assembly.GetManifestResourceStream('NetPeek.ico')
$copy=New-Object IO.MemoryStream
try {
    $stream.CopyTo($copy)
    if ([Convert]::ToBase64String($bytes) -cne [Convert]::ToBase64String($copy.ToArray())) { throw 'Managed icon differs from ICO' }
} finally { $copy.Dispose(); $stream.Dispose() }
if ($PreviewDirectory) { New-Item -ItemType Directory -Path $PreviewDirectory -Force | Out-Null }
$sizes=16,20,24,28,32,36,40,48,56,64,72,80,96,128,256
if ([BitConverter]::ToUInt16($bytes,4) -ne $sizes.Count) { throw 'Unexpected ICO directory size' }
for ($i=0; $i -lt $sizes.Count; $i++) {
    $size=$sizes[$i]
    $offset=6+16*$i
    if ($bytes[$offset] -ne ($size%256) -or $bytes[$offset+1] -ne ($size%256)) { throw "Missing $size px frame" }
    $handle=[IntPtr]::Zero
    $status=[NetPeekShellIcon]::SHDefExtractIcon($artifact,0,0,[ref]$handle,[IntPtr]::Zero,$size)
    if ($status -ne 0 -or !$handle.ToInt64()) { throw "Shell extraction failed at $size px" }
    try {
        $iconObject=[Drawing.Icon]::FromHandle($handle)
        $image=$iconObject.ToBitmap()
        try {
            $eye=$image.GetPixel([int]($size*0.30),[int]($size*0.50))
            $face=$image.GetPixel([int]($size*0.50),[int]($size*0.50))
            if ($image.Width -ne $size -or $image.Height -ne $size -or $image.GetPixel(0,0).A -gt 40 -or
                $eye.G -gt 120 -or $eye.A -lt 220 -or $face.R -lt 200 -or $face.G -lt 200) { throw "Invalid shell mark or alpha at $size px" }
            if ($PreviewDirectory) { $image.Save((Join-Path (Resolve-Path $PreviewDirectory).Path "$size.png"),[Drawing.Imaging.ImageFormat]::Png) }
        } finally { $image.Dispose(); $iconObject.Dispose() }
    } finally { [void][NetPeekShellIcon]::DestroyIcon($handle) }
}
Write-Host "PASS embedded ICO and all $($sizes.Count) Windows Shell sizes"
