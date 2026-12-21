# Exercise AI result handling without launching Unity or needing archived logs.
$ErrorActionPreference = 'Stop'
. (Join-Path $PSScriptRoot 'RegressionResult.ps1')

function Test-MuseumResult {
    param([string[]] $Lines, [string] $Status, $Kind, [int] $Code = 0, [int] $Rounds = 0, [switch] $Timeout)
    $result = Read-MuseumRegressionLog -Lines $Lines -Cases 10 -Seed 13000 -PlayRounds $Rounds -ExitCode $Code -TimedOut $Timeout
    if ($result.status -cne $Status -or $result.kind -cne $Kind -or
        ($Status -ne 'passed' -and !$result.message) -or ($Status -ne 'failed' -and $result.replay)) {
        throw "Expected $Status/$Kind. Got $($result | ConvertTo-Json -Compress)"
    }
    return $result
}

$start = '[MuseumRegression] START cases=10 seed=13000 version=0.14'
$model = '[MuseumRegression] PASS cases=10 seed=13000'
$play = '[MuseumTest] PASS rounds=2 640x480'
$ok = Test-MuseumResult @($start, $model) passed $null
if ($ok.version -ne '0.14' -or !$ok.modelPassed -or $null -ne $ok.playPassed) { throw 'Incorrect model summary' }
$ok = Test-MuseumResult @($model, $play) passed $null -Rounds 2
if (!$ok.playPassed) { throw 'Missing play result' }

$fault = '[MuseumRegression] FAIL case=7/10 seed=13006 stage=3 phase=Playing attempts=1 action=resume decode ' +
    [char]0x2014 + ' Digit slots changed on return'
$bad = Test-MuseumResult @($start, $fault) failed model -Code 1
if ($bad.replay.seed -ne 13006 -or $bad.replay.cases -ne 1 -or $bad.replay.playRounds -ne 0 -or
    $bad.stage -ne 3 -or $bad.action -ne 'resume decode') { throw 'Incorrect single-case replay' }
$bad = Test-MuseumResult @($model, '[MuseumTest] FAIL round=2/3 stage=5 Escape') failed play -Code 1 -Rounds 3
if ($bad.replay.playRounds -ne 2 -or $bad.stage -ne 5) { throw 'Incorrect play replay' }
$null = Test-MuseumResult @($start, 'InvalidOperationException: Guide', '  at PhantomThief.ModelTests.RunChecks ()') failed fixed -Code 1
$null = Test-MuseumResult @($model, $play) error timeout -Timeout -Rounds 2
$null = Test-MuseumResult @($model, $play) error process -Code 1 -Rounds 2
$null = Test-MuseumResult @($model, $play) error incomplete -Rounds 1
$null = Test-MuseumResult @($model) error incomplete -Rounds 2
$null = Test-MuseumResult @('[MuseumRegression] PASS cases=10 seed=12') error incomplete
$null = Test-MuseumResult @('Assets/Example.cs(3,4): error CS1002: ; expected') error compile -Code 1
Write-Output 'Regression result checks passed.'
