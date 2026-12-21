[CmdletBinding()]
param(
    [ValidateRange(1, 100000)] [int] $Cases = 1000,
    [ValidateRange(0, 2000000000)] [int] $Seed = (Get-Random -Minimum 0 -Maximum 2000000001),
    [ValidateRange(0, 100)] [int] $PlayRounds = 0,
    [string] $EditorPath,
    [switch] $Json,
    [switch] $Isolated
)

$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
. (Join-Path $PSScriptRoot 'RegressionResult.ps1')

function Get-MuseumEditor {
    if ($EditorPath) { return (Get-Item -LiteralPath $EditorPath).FullName }
    $versionFile = Join-Path $root 'ProjectSettings\ProjectVersion.txt'
    if ((Get-Content -LiteralPath $versionFile -Raw) -notmatch '(?m)^m_EditorVersion:\s*(\S+)') {
        throw "Cannot read the Unity version from $versionFile"
    }
    $version = $Matches[1]
    foreach ($base in @($env:LOCALAPPDATA, "$env:USERPROFILE\AppData\Local", $env:ProgramFiles)) {
        if (-not $base) { continue }
        $candidate = Join-Path $base "Unity\Hub\Editor\$version\Editor\Unity.exe"
        if (Test-Path -LiteralPath $candidate -PathType Leaf) { return $candidate }
    }
    throw "Unity $version not found. Supply -EditorPath pointing to Unity.exe."
}

$folder = Join-Path $root 'Logs\Regression'
$runId = "$(Get-Date -Format yyyyMMdd-HHmmss-fff)-$PID-$Seed"
$log = Join-Path $folder "$runId.log"
$report = Join-Path $folder "$runId.json"
$copy = $null
$unity = $null
$exitCode = $null
$project = $root
$useCopy = $Isolated -or (Test-Path -LiteralPath (Join-Path $root 'Temp\UnityLockfile'))
$timer = [Diagnostics.Stopwatch]::StartNew()
if (!$Json) {
    Write-Host "Museum regression: cases=$Cases seed=$Seed playRounds=$PlayRounds isolated=$useCopy"
    Write-Host "Log: $log"
}

try {
    [void] [IO.Directory]::CreateDirectory($folder)
    $editor = Get-MuseumEditor
    # Never close a running editor or copy its Library, user settings or locks.
    if ($useCopy) {
        $project = Join-Path $folder "project-$runId"
        $copy = New-Item -ItemType Directory -Path $project
        foreach ($name in 'Assets', 'Packages', 'ProjectSettings') {
            Copy-Item -LiteralPath (Join-Path $root $name) -Destination $project -Recurse
        }
    }
    $arguments = @('-batchmode', '-nographics', '-projectPath', ('"{0}"' -f $project),
        '-buildTarget', 'Win64', '-museumCases', $Cases, '-museumSeed', $Seed, '-logFile', ('"{0}"' -f $log))
    if ($PlayRounds -gt 0) {
        # Playthrough exits the editor after the final round.
        $arguments += '-executeMethod', 'PhantomThief.MuseumBuild.PlayMode', '-museumTest', '-museumRounds', $PlayRounds
    } else {
        $arguments += '-quit', '-executeMethod', 'PhantomThief.RegressionTests.Run'
    }

    [int] $timeoutSeconds = 300 + 120 * $PlayRounds + [math]::Ceiling($Cases / 500)
    $unity = Start-Process -FilePath $editor -ArgumentList $arguments -WorkingDirectory $project -WindowStyle Hidden -PassThru
    $null = $unity.Handle
    $timedOut = -not $unity.WaitForExit(1000 * $timeoutSeconds)
    if ($timedOut -and -not $unity.HasExited) {
        $unity.Kill()
        if (-not $unity.WaitForExit(10000)) { throw 'Unity did not stop after timeout.' }
    }
    $exitCode = $unity.ExitCode
    $lines = @()
    if (Test-Path -LiteralPath $log -PathType Leaf) { $lines = @(Get-Content -LiteralPath $log -Encoding UTF8) }
    $result = Read-MuseumRegressionLog -Lines $lines -Cases $Cases -Seed $Seed -PlayRounds $PlayRounds -ExitCode $exitCode -TimedOut $timedOut
} catch {
    $result = [ordered]@{ status = 'error'; kind = 'launch'; message = $_.Exception.Message; replay = $null }
} finally {
    if ($copy -and (!$unity -or $unity.HasExited)) {
        try {
            # Only remove the exact directory created by this invocation.
            $target = Get-Item -LiteralPath $copy.FullName -Force
            if ($target.Parent.FullName -ne $folder -or $target.Name -ne "project-$runId" -or
                ($target.Attributes -band [IO.FileAttributes]::ReparsePoint) -or
                (Get-ChildItem -LiteralPath $target.FullName -Recurse -Force -Attributes ReparsePoint)) {
                throw 'Unexpected path or links in temporary project.'
            }
            Remove-Item -LiteralPath $target.FullName -Recurse -Force
        } catch {
            $result.cleanupWarning = "Temporary project retained at $project. $($_.Exception.Message)"
        }
    }
    if ($unity) { $unity.Dispose() }
}

$result.requested = [ordered]@{ cases = $Cases; seed = $Seed; playRounds = $PlayRounds }
$result.isolated = $useCopy
$result.unityExitCode = $exitCode
$result.seconds = [math]::Round($timer.Elapsed.TotalSeconds, 2)
$result.logPath = if (Test-Path -LiteralPath $log -PathType Leaf) { $log } else { $null }
$result.reportPath = $report
$payload = $result | ConvertTo-Json -Depth 4 -Compress
try {
    [IO.File]::WriteAllText($report, $payload)
} catch {
    $result.status = 'error'
    $result.kind = 'report'
    $result.reportPath = $null
    $result.message = $_.Exception.Message
    $payload = $result | ConvertTo-Json -Depth 4 -Compress
}

if ($Json) {
    Write-Output $payload
    if ($result.status -eq 'failed') { exit 1 }
    if ($result.status -ne 'passed') { exit 2 }
} else {
    if ($result.cleanupWarning) { Write-Warning $result.cleanupWarning }
    if ($result.status -ne 'passed') {
        if ($result.replay) {
            $retry = $result.replay
            Write-Host "Replay: .\Tools\Run-Regression.ps1 -Cases $($retry.cases) -Seed $($retry.seed) -PlayRounds $($retry.playRounds)"
        }
        throw "Regression $($result.kind): $($result.message) See $report"
    }
    $lines -cmatch '^\[Museum(Regression|Test)\] PASS ' | ForEach-Object { Write-Host $_ }
}
