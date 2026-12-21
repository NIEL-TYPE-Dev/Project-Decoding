# Interpret only this invocation's log. Unity licensing diagnostics can contain
# the word "error" even when both suites finish successfully.
function Read-MuseumRegressionLog {
    param(
        [string[]] $Lines,
        [int] $Cases, [int] $Seed, [int] $PlayRounds,
        [int] $ExitCode, [bool] $TimedOut
    )

    $modelPass = $Lines -ccontains "[MuseumRegression] PASS cases=$Cases seed=$Seed"
    $playPass = [bool]($Lines -cmatch "^\[MuseumTest\] PASS rounds=$PlayRounds ")
    $result = [ordered]@{
        status = 'error'; kind = 'incomplete'; version = $null
        modelPassed = $modelPass; playPassed = $null
        stage = $null; action = $null; message = $null; replay = $null
    }
    if ($PlayRounds -gt 0 -and $modelPass) { $result.playPassed = $playPass }
    $start = $Lines -cmatch '^\[MuseumRegression\] START ' | Select-Object -First 1
    if ($start -cmatch ' version=(\S+)') { $result.version = $Matches[1] }
    $failure = $Lines -cmatch '^\[Museum(Regression|Test)\] FAIL' | Select-Object -First 1
    $exception = $Lines -cmatch '^[\w.]+Exception: ' | Select-Object -First 1
    $compile = $Lines -cmatch 'error CS\d+:' | Select-Object -First 1

    if ($TimedOut) {
        $result.kind = 'timeout'
        $result.message = 'Unity exceeded the time limit.'
    } elseif ($compile) {
        $result.kind = 'compile'
        $result.message = $compile
    } elseif ($failure -cmatch '^\[MuseumRegression\] FAIL case=(\d+)/\d+ seed=(\d+) stage=(\d+) .*?action=(.*?) \u2014 (.*)$') {
        $result.status = 'failed'
        $result.kind = 'model'
        $result.case = [int]$Matches[1]
        $result.replay = @{ cases = 1; seed = [int]$Matches[2]; playRounds = 0 }
        $result.stage = [int]$Matches[3]
        $result.action = $Matches[4]
        $result.message = $Matches[5]
    } elseif ($failure -cmatch '^\[MuseumTest\] FAIL round=(\d+)/\d+ stage=(\d*) (.*)$') {
        $result.status = 'failed'
        $result.kind = 'play'
        $result.round = [int]$Matches[1]
        if ($Matches[2]) { $result.stage = [int]$Matches[2] }
        $result.replay = @{ cases = $Cases; seed = $Seed; playRounds = $result.round }
        $result.message = $Matches[3]
    } elseif ($start -and !$modelPass -and $exception -and ($Lines -cmatch '^\s+at PhantomThief\.ModelTests\.')) {
        $result.status = 'failed'
        $result.kind = 'fixed'
        $result.message = $exception
        $result.replay = @{ cases = 1; seed = $Seed; playRounds = 0 }
    } elseif ($ExitCode -ne 0) {
        $result.kind = 'process'
        if ($failure) { $result.message = $failure }
        elseif ($exception) { $result.message = $exception }
        else { $result.message = "Unity exited with code $ExitCode." }
    } elseif ($failure -or !$modelPass -or ($PlayRounds -gt 0 -and !$playPass)) {
        $result.message = 'Missing or inconsistent Unity completion markers.'
    } else {
        $result.status = 'passed'
        $result.kind = $null
    }
    return $result
}
