param(
    [Parameter(Mandatory=$true)][string]$BaselineExecutable,
    [Parameter(Mandatory=$true)][string]$CandidateExecutable,
    [Parameter(Mandatory=$true)][string]$OutputDirectory,
    [Parameter(Mandatory=$true)][string]$FixtureReadyPath,
    [ValidateRange(5,120)][int]$Seconds=8,
    [ValidatePattern('^[AB]+$')][string]$Order='ABBABAAB'
)
$ErrorActionPreference='Stop'
if (-not ('StandaloneCounters' -as [type])) {
    Add-Type @'
using System;
using System.Runtime.InteropServices;
public static class StandaloneCounters {
    [DllImport("kernel32.dll", SetLastError=true)]
    private static extern bool QueryProcessCycleTime(IntPtr process, out ulong cycles);
    [DllImport("user32.dll")] public static extern bool IsIconic(IntPtr hwnd);
    [DllImport("user32.dll")] public static extern bool IsWindowVisible(IntPtr hwnd);
    public static ulong Read(IntPtr handle) {
        ulong cycles;
        if (!QueryProcessCycleTime(handle, out cycles)) throw new System.ComponentModel.Win32Exception();
        return cycles;
    }
}
'@
}
$paths=@{ A=(Resolve-Path -LiteralPath $BaselineExecutable).Path; B=(Resolve-Path -LiteralPath $CandidateExecutable).Path }
$fixture=Get-Content -LiteralPath $FixtureReadyPath -Raw -Encoding UTF8 | ConvertFrom-Json
function Confirm-Load {
    $owner=Get-Process -Id $fixture.ProcessId
    $tcp=[Net.NetworkInformation.IPGlobalProperties]::GetIPGlobalProperties().GetActiveTcpConnections()
    $count=@($tcp | Where-Object { $_.State -eq 'Established' -and $_.LocalEndPoint.Port -eq $fixture.LocalPort -and $_.LocalEndPoint.Address.Equals([Net.IPAddress]::Loopback) }).Count
    if ($count -ne $fixture.Connections -or $owner.StartTime.ToUniversalTime() -gt ([datetime]$fixture.StartedAtUtc).ToUniversalTime()) { throw 'Fixture changed.' }
}
New-Item -ItemType Directory -Force -Path $OutputDirectory | Out-Null
$dir=(Resolve-Path -LiteralPath $OutputDirectory).Path
$results=Join-Path $dir 'standalone.json'
if (Test-Path -LiteralPath $results) { throw 'Use a fresh output directory.' }
$runs=@()
foreach ($letter in $Order.ToCharArray()) {
    Confirm-Load
    $label=[string]$letter
    $path=$paths[$label]
    $hash=(Get-FileHash -LiteralPath $path).Hash
    $report=Join-Path $dir ("run-$($runs.Count)-$label.json")
    $p=Start-Process -FilePath $path -ArgumentList @('--benchmark',('"{0}"' -f $report),$Seconds) -PassThru
    $clock=[Diagnostics.Stopwatch]::StartNew()
    $samples=@()
    try {
        while (!$p.WaitForExit(250)) {
            if ($clock.Elapsed.TotalSeconds -gt 2*$Seconds+30) { throw 'Benchmark overran.' }
            $p.Refresh()
            $hwnd=$p.MainWindowHandle
            if (!$hwnd -or ![StandaloneCounters]::IsWindowVisible($hwnd)) { continue }
            $samples+=[pscustomobject]@{Ms=$clock.Elapsed.TotalMilliseconds; Minimized=[StandaloneCounters]::IsIconic($hwnd)
                Cycles=[StandaloneCounters]::Read($p.Handle); Private=$p.PrivateMemorySize64; WS=$p.WorkingSet64; Handles=$p.HandleCount}
        }
        $metrics=Get-Content -LiteralPath $report -Raw -Encoding UTF8 | ConvertFrom-Json
        if ($p.ExitCode -ne 0 -or !$metrics.Success -or $metrics.ProcessId -ne $p.Id -or (Get-FileHash -LiteralPath $path).Hash -ne $hash) { throw 'Invalid benchmark result.' }
        Confirm-Load
        $run=[ordered]@{Label=$label;SHA256=$hash;FrameMs=$metrics.StartupMilliseconds;DataMs=$metrics.FirstSnapshotMilliseconds
            Endpoints=$metrics.EndpointCount;Applications=$metrics.ApplicationCount;Applied=$metrics.SamplesApplied;FixtureEndpoints=$fixture.ExpectedEndpoints}
        foreach($phase in 'Visible','Minimized') {
            $rows=@($samples | Where-Object { $_.Minimized -eq ($phase -eq 'Minimized') })
            $afterWarmup=@($rows | Where-Object { $_.Ms -ge $rows[0].Ms+1800 })
            if ($afterWarmup.Count -lt 2) { throw "Missing $phase observations." }
            $end=$afterWarmup[0].Ms+$Seconds*1000
            $steady=@($afterWarmup | Where-Object { $_.Ms -le $end })
            if ($steady.Count -lt $afterWarmup.Count) { $steady+=$afterWarmup[$steady.Count] }
            $elapsed=($steady[-1].Ms-$steady[0].Ms)/1000
            if ($elapsed -lt $Seconds-0.6 -or $elapsed -gt $Seconds+1) { throw "Invalid $phase measurement ($elapsed seconds)." }
            $run[$phase]=[ordered]@{Seconds=$elapsed;Samples=$rows.Count;CyclesPerSecond=($steady[-1].Cycles-$steady[0].Cycles)/$elapsed
                PeakPrivate=($rows.Private | Measure-Object -Maximum).Maximum;PeakWS=($rows.WS | Measure-Object -Maximum).Maximum
                StartPrivate=$rows[0].Private;EndPrivate=$rows[-1].Private;StartHandles=$rows[0].Handles;EndHandles=$rows[-1].Handles}
        }
        $runs += [pscustomobject]$run
        ConvertTo-Json -InputObject $runs -Depth 6 | Set-Content -LiteralPath $results -Encoding UTF8
        Write-Host "$label $($run.FrameMs) / $($run.DataMs) ms"
    } finally {
        if (!$p.HasExited -and !$p.WaitForExit(5000)) { $p.Kill() }
        $p.Dispose()
    }
}
