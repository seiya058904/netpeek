param(
    [Parameter(Mandatory=$true)][string]$Executable,
    [Parameter(Mandatory=$true)][string]$OutputDirectory,
    [switch]$FullMinute
)
$ErrorActionPreference = 'Stop'
$exe = (Resolve-Path -LiteralPath $Executable).Path
if (Test-Path -LiteralPath $OutputDirectory) { throw 'Use a fresh output directory.' }
$dir = (New-Item -ItemType Directory -Path $OutputDirectory).FullName
$lab = Join-Path $dir 'Lab.Atlas.exe'
$compiler = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
& $compiler /nologo /target:winexe /platform:x64 "/out:$lab" (Join-Path $PSScriptRoot 'PreviewLab.cs')
if ($LASTEXITCODE) { throw 'Preview fixture compilation failed.' }
$counts = [ordered]@{ Atlas='2 6 3'; Beacon='1 0 4'; Cache='3 1 0'; Delta='0 0 8'; Echo='1 4 1'
    Gateway='3 5 3'; Relay='1 0 0'; Studio='2 2 3'; Tunnel='1 8 0'; Worker='0 0 2' }
$children = @()
try {
    foreach ($name in $counts.Keys) {
        $path = Join-Path $dir "Lab.$name.exe"
        if ($path -ne $lab) { Copy-Item -LiteralPath $lab -Destination $path }
        $children += Start-Process $path -WindowStyle Hidden -WorkingDirectory $dir -ArgumentList $counts[$name] -PassThru
    }
    $argsLoad = '-NoProfile -File "{0}" -ReadyPath ready.json -StopPath stop -Connections 1024 -MaximumSeconds 180' -f (Join-Path $PSScriptRoot 'Start-EndpointLoad.ps1')
    $owner = Start-Process "$env:WINDIR\System32\WindowsPowerShell\v1.0\powershell.exe" -WindowStyle Hidden -WorkingDirectory $dir -ArgumentList $argsLoad -PassThru
    $children += $owner
    $ready = Join-Path $dir 'ready.json'
    for ($i=0; $i -lt 60 -and !(Test-Path -LiteralPath $ready); $i++) { Start-Sleep -Milliseconds 250 }
    if ($children | Where-Object { $_.HasExited }) { throw 'A loopback fixture exited early.' }
    $fixture = Get-Content -LiteralPath $ready -Encoding UTF8 -Raw | ConvertFrom-Json
    if ($fixture.ProcessId -ne $owner.Id) { throw 'Unexpected fixture owner.' }
    $seconds = if ($FullMinute) { 60 } else { 5 }
    & (Join-Path $PSScriptRoot 'run-wpf-harness.ps1') -Mode preview -Executable $exe -OutputDirectory $dir -SampleSeconds $seconds -FixtureProcessId $owner.Id -FixtureEndpointCount $fixture.ExpectedEndpoints
} finally {
    Set-Content -LiteralPath (Join-Path $dir 'stop') -Value 'done'
    foreach ($child in $children) {
        if (!$child.WaitForExit(5000)) { Write-Warning "Waiting for fixture timeout, PID $($child.Id)" }
        $child.Dispose()
    }
}
