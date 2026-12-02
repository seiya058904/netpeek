param(
    [Parameter(Mandatory=$true)][string]$BaselineExecutable,
    [Parameter(Mandatory=$true)][string]$CandidateExecutable,
    [Parameter(Mandatory=$true)][string]$OutputPath
)
$ErrorActionPreference = 'Stop'
$framework = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319'
$bin = Join-Path $PSScriptRoot 'bin'
New-Item -ItemType Directory -Force -Path $bin | Out-Null
$references = @('System.dll','System.Core.dll','System.Web.Extensions.dll','WPF\WindowsBase.dll','WPF\PresentationCore.dll','WPF\PresentationFramework.dll') |
    ForEach-Object { '/reference:' + (Join-Path $framework $_) }
$targets = @{}
foreach ($label in @('A','B')) {
    $path = if ($label -eq 'A') { $BaselineExecutable } else { $CandidateExecutable }
    $artifact = (Resolve-Path -LiteralPath $path).Path
    $probe = Join-Path $bin "PipelinePerformanceProbe_$label.exe"
    & (Join-Path $framework 'csc.exe') /nologo /target:exe /platform:x64 /optimize+ /warnaserror+ /main:ArtifactTestBootstrap "/out:$probe" "/reference:$artifact" $references (Join-Path $PSScriptRoot 'ArtifactTestBootstrap.cs') (Join-Path $PSScriptRoot 'PipelinePerformanceProbe.cs')
    if ($LASTEXITCODE -ne 0) { throw "Pipeline probe compilation failed for $label." }
    $targets[$label] = @{ Path = $artifact; Probe = $probe; Hash = (Get-FileHash -LiteralPath $artifact).Hash }
}
$runs = foreach ($label in @('A','B','B','A','B','A','A','B')) {
    $target = $targets[$label]
    $output = @(& $target.Probe $target.Path PipelinePerformanceProbe)
    if ($LASTEXITCODE -ne 0) { throw "Pipeline probe failed for $label." }
    if ((Get-FileHash -LiteralPath $target.Path).Hash -ne $target.Hash) { throw "Executable $label changed during the comparison." }
    [pscustomobject]@{ Label = $label; ExecutableSha256 = $target.Hash; Result = ($output[-1] | ConvertFrom-Json) }
}
$destination = [IO.Path]::GetFullPath($OutputPath)
New-Item -ItemType Directory -Force -Path (Split-Path -Parent $destination) | Out-Null
[pscustomobject]@{
    Method = 'Four alternating runs per executable. Native table reads use live local connections. History and UI store (without WPF) replay the first complete capture with a fixed clock and one retained historical group. Allocation uses CLR AppDomain Resource Monitoring. Each phase reports 120 measurements. Raw endpoints are never written.'
    Runs = @($runs)
} | ConvertTo-Json -Depth 9 | Set-Content -LiteralPath $destination -Encoding UTF8
$runs | ForEach-Object {
    $result = $_.Result
    [pscustomobject]@{ Label = $_.Label; Endpoints = $result.Current; History = $result.RetainedHistory;
        CaptureP95Ms = $result.Capture.P95Ms; CaptureBytes = $result.Capture.AllocatedBytes;
        HistoryP95Ms = $result.HistoryPublication.P95Ms; StoreP95Ms = $result.StoreApply.P95Ms }
} | Format-Table
