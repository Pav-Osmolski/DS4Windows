[CmdletBinding()]
param(
    [string]$BootstrapperSource
)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'
if ([string]::IsNullOrWhiteSpace($BootstrapperSource)) {
    $BootstrapperSource = Join-Path $PSScriptRoot `
        '../installer/DS4Windows.Bootstrapper/InstallerApplication.cs'
}

# Compile the production parser alone. No installer, WPF application, Windows
# service, scheduled task, or real setup log is loaded or changed by this test.
$source = Get-Content -LiteralPath $BootstrapperSource -Raw
$signature = 'internal static string InfrastructureFailureSummary(string helperTail,'
$start = $source.IndexOf($signature, [StringComparison]::Ordinal)
if ($start -lt 0) {
    throw 'Could not locate the production infrastructure failure parser.'
}
$end = $source.IndexOf('        private static string ReadLogTail(', `
    $start, [StringComparison]::Ordinal)
if ($end -le $start) {
    throw 'Could not locate the production infrastructure failure parser.'
}
$method = $source.Substring($start, $end - $start).Replace( `
    'internal static string InfrastructureFailureSummary(', `
    'public static string InfrastructureFailureSummary(')
$shared = Get-Content -Raw -LiteralPath (Join-Path (Split-Path -Parent $BootstrapperSource) '../InfrastructureFailure.cs')
Add-Type -TypeDefinition @"
using DS4Windows.Installation;
$shared
public static class InfrastructureSummaryTestHarness {
    public static string Classify(string text) { return InfrastructureDiagnostic.FromScript(text).ToString(); }
    public static string Early(Exception error) { return InfrastructureDiagnostic.FromException(error).ToString(); }
    $method
}
"@

$script:CaseCount = 0
$runId = '22df81db9aad4c9d97b78808babdfeaf'
$otherId = 'c26770c1fc4545e9a94f14bd6ae7e59a'
$generic = "Setup could not determine why VIIPER or USB/IP failed.`r`nChoose Copy diagnostics and review the text for personal details before sharing it with DS4Windows support."

function Invoke-Summary([string]$text, [string]$correlation = $runId) {
    return [InfrastructureSummaryTestHarness]::InfrastructureFailureSummary( `
        $text, $correlation)
}

function Assert-Summary([string]$actual, [string]$expected, [string]$message) {
    if ($actual -cne $expected) {
        throw "$message`nExpected: $expected`nActual: $actual"
    }
    $script:CaseCount++
}

function Invocation([string]$id, [string]$body, [int]$exitCode = 1) {
    $suffix = if ($exitCode -eq 1) { " reason=" + [InfrastructureSummaryTestHarness]::Classify($body) } else { '' }
    return "2026-09-09T17:15:42.7399572-05:00 === DS4Windows setup invocation $id started ===`r`n" + `
        "$body`r`n" + `
        "2026-09-09T17:15:46.9663551-05:00 === DS4Windows setup invocation $id completed with exit code $exitCode ===$suffix`r`n"
}

function Conflict([string]$taskName) {
    return "Setup could not finish: Refusing to overwrite, disable, or remove foreign root task '$taskName'. Rename or remove that task manually, then rerun Install / Repair."
}

function Expected-Conflict([string]$taskName) {
    return "Setup could not verify the existing Windows startup task '$taskName'. It was left unchanged.`r`nCheck its owner in Task Scheduler. If another app created it, resolve the name conflict with that app before choosing Retry."
}

$viiperConflict = Conflict 'RunVIIPER'
$ds4Conflict = Conflict 'RunDS4Windows'
$viiperExpected = Expected-Conflict 'RunVIIPER'
$ds4Expected = Expected-Conflict 'RunDS4Windows'
$failedRun = Invocation $runId $viiperConflict

Assert-Summary (Invoke-Summary $failedRun) $viiperExpected `
    'The completed marker must not hide the preceding child failure.'
Assert-Summary (Invoke-Summary (Invocation $runId $ds4Conflict)) $ds4Expected `
    'The other managed startup task must be identified accurately.'
Assert-Summary (Invoke-Summary (Invocation $runId `
    "Setup could not finish: Startup task 'RunVIIPER' became a foreign same-name collision during registration.")) `
    $viiperExpected 'A task ownership race must report the preserved conflicting task.'
Assert-Summary (Invoke-Summary (Invocation $runId `
    'Setup could not finish: Refusing to suspend an unverified startup task: RunDS4Windows')) `
    $ds4Expected 'Suspension must describe the same verified task ownership boundary.'
Assert-Summary (Invoke-Summary ($failedRun + (Invocation $runId $ds4Conflict))) `
    $ds4Expected 'A retry must use its own most recent invocation.'
Assert-Summary (Invoke-Summary ($failedRun + (Invocation $runId `
    'System.InvalidOperationException: failure before child startup'))) `
    $generic 'An early retry failure must not resurrect the previous task conflict.'
Assert-Summary (Invoke-Summary ($failedRun + (Invocation $runId `
    'Setup complete. VIIPER is ready for DS4Windows.' 0))) `
    $generic 'A successful retry must not reuse its earlier failure.'
Assert-Summary (Invoke-Summary ((Invocation $otherId $ds4Conflict) + $failedRun)) `
    $viiperExpected 'An outgoing bundle must not override the current bundle diagnostic.'
Assert-Summary (Invoke-Summary ((Invocation $runId 'No captured child failure.') + `
    (Invocation $otherId $ds4Conflict))) $generic `
    'An unrelated later invocation must not leak into the current invocation.'
Assert-Summary (Invoke-Summary (Invocation $otherId $viiperConflict)) $generic `
    'A log from a different setup transaction must not become the current diagnostic.'
Assert-Summary (Invoke-Summary $failedRun '') $generic `
    'A missing correlation ID must not select arbitrary log history.'
Assert-Summary (Invoke-Summary $failedRun 'invalid') $generic `
    'An invalid correlation ID must fail closed to the generic diagnostic.'
Assert-Summary (Invoke-Summary '') $generic `
    'A missing or unreadable helper log must retain a usable generic diagnostic.'
Assert-Summary (Invoke-Summary "$viiperConflict`r`n=== DS4Windows setup invocation $runId completed with exit code 1 ===") `
    $generic 'A truncated tail without the invocation start must not infer ownership.'
Assert-Summary (Invoke-Summary (Invocation $runId `
    'Setup could not finish: private token=not-for-setup-page; C:\Users\private\secret.txt')) `
    $generic 'Unknown exception text and user paths must remain out of the setup page.'
Assert-Summary (Invoke-Summary (Invocation $runId `
    ($viiperConflict + "`r`nSetup could not finish: a different final failure"))) `
    $generic 'Only the final failure within one invocation may explain its result.'
Assert-Summary (Invoke-Summary (Invocation $runId `
    ($viiperConflict + ' Sensitive command arguments must stay in the log.'))) `
    $viiperExpected 'Known diagnostics must not copy raw remainder text into the setup page.'
Assert-Summary (Invoke-Summary (Invocation $runId (Conflict 'UnrelatedTask'))) `
    $generic 'Only the two managed task names may enter the task-conflict diagnostic.'
Assert-Summary (Invoke-Summary (Invocation $runId `
    'Setup could not finish: Refusing to suspend an unverified startup task: RunVIIPERExtra')) `
    $generic 'A task name beginning with RunVIIPER is not the managed task.'
Assert-Summary (Invoke-Summary (Invocation $runId `
    'Setup could not finish: Refusing to suspend an unverified startup task: RunDS4Windows-copy')) `
    $generic 'A task name beginning with RunDS4Windows is not the managed task.'
Assert-Summary (Invoke-Summary $failedRun $runId.ToUpperInvariant()) `
    $viiperExpected 'Canonical GUID casing must not change correlation.'
Assert-Summary (Invoke-Summary $failedRun.Replace("`r`n", "`n")) `
    $viiperExpected 'Log line endings must not change the parsed result.'

$policy = 'Setup could not finish: Windows application control blocked viiper.exe from starting (Windows error 4551).'
$signature = 'Setup could not finish: Windows could not verify the digital signature of viiper.exe (Windows error 577).'
$eventDetails = 'Check the Code Integrity event in Event Viewer or ask your administrator to review it. Open log shows the Windows error code.'
Assert-Summary (Invoke-Summary (Invocation $runId "$policy private log data")) `
    "Windows application control blocked VIIPER from starting.`r`n$eventDetails" `
    'A policy denial must surface without echoing any raw log suffix.'
Assert-Summary (Invoke-Summary (Invocation $runId $signature)) `
    "Windows could not verify the digital signature of VIIPER.`r`nDownload the full Setup installer again from the DS4Windows GitHub releases page and run it. If it still fails, check the Code Integrity event in Event Viewer." `
    'A signature validation failure must surface without assuming which policy applied.'
Assert-Summary (Invoke-Summary ((Invocation $runId $policy) + (Invocation $runId 'Setup could not finish: a port was unavailable'))) `
    $generic 'A retry must not reuse an earlier application-control denial.'


# Exercise classification from the helper through to the text shown on screen.
$ready = 'VIIPER installed, but Setup could not verify it is ready. '
$cases = @{
    Package = 'The offline DS4Windows package is incomplete: missing VIIPER'
    Account = 'Installer user context is incomplete'
    Permission = 'Administrator permission is required.'
    Busy = 'Another DS4Windows VIIPER setup is already running.'
    ViiperRunning = 'Unable to stop the existing VIIPER backend before replacement.'
    Citrix = 'The ctxusbm service does not point to a known Citrix USB monitor.'
    UsbipRuntime = 'Windows could not load the USB/IP runtime files after installation.'
    UsbipAttached = 'Foreign USBIP port(s) 1'
    UsbipRestart = 'Identified USB/IP leftovers were removed.'
    UsbipIdentity = 'The exact usbip-win2 AppId record has unexpected package identity metadata. No driver transition was started.'
    UsbipCleanup = 'USB/IP components still remain after cleanup.'
    UsbipInstall = 'usbip-win2 setup failed with exit code 1603.'
    UsbipRemove = 'usbip-win2 uninstall failed with exit code 1603.'
    ViiperKey = 'The managed VIIPER key could not be provisioned for the signed-in Windows account.'
    UsbPort = $ready + 'Could not connect to loopback USB/IP port 3240.'
    ApiPort = $ready + 'Could not connect to loopback API port 3241.'
    PortOwner = $ready + 'Both loopback ports accepted connections, but Windows did not report their owners.'
    Ping = $ready + 'The installed VIIPER accepted the API connection but did not return a valid ping response.'
    Commit = 'Infrastructure readiness readback failed'
}
foreach ($case in $cases.GetEnumerator()) {
    $text = "Setup could not finish: $($case.Value) C:\Users\private\secret.txt"
    Assert-Summary ([InfrastructureSummaryTestHarness]::Classify($text)) $case.Key 'Wrong setup failure classification.'
    $message = Invoke-Summary (Invocation $runId $text)
    if ($message -eq $generic -or $message -match 'private|secret' -or $message -notmatch '^.+\r\n.+$') {
        throw "Expected a safe heading and action for $($case.Key). Got $message"
    }
}
Assert-Summary (Invoke-Summary (Invocation $runId 'Setup could not finish: USBIP files are present, but their installed version cannot be determined.')) `
    (Invoke-Summary (Invocation $runId "Setup could not finish: $($cases.UsbipIdentity)")) 'Unknown versions also require identity guidance.'
$steps = [ordered]@{
    ViiperStage = '1 of 4 - Installing VIIPER 0.1.25'
    UsbipStage = '2 of 4 - Checking usbip-win2 0.9.8.1'
    LaunchStage = '3 of 4 - Verifying launch policy'
    VerifyStage = '4 of 4 - Verifying runtime readiness'
}
$progress = ''
foreach ($step in $steps.GetEnumerator()) {
    $progress += "== Step $($step.Value) ==`r`n"
    Assert-Summary ([InfrastructureSummaryTestHarness]::Classify($progress + 'Setup could not finish: unknown')) `
        $step.Key 'Report the last stage reached without guessing the cause.'
}
Assert-Summary ([InfrastructureSummaryTestHarness]::Classify('FullyQualifiedErrorId : UnauthorizedAccess, PSSecurityException')) `
    'ScriptPolicy' 'A script policy denial can occur before setup starts.'
Assert-Summary ([InfrastructureSummaryTestHarness]::Early([UnauthorizedAccessException]::new())) `
    'Permission' 'Handle early errors before the script starts.'
$prefix = "=== DS4Windows setup invocation $runId"
Assert-Summary (Invoke-Summary "$prefix failed === reason=Package`r`nprivate details") `
    (Invoke-Summary (Invocation $runId "Setup could not finish: $($cases.Package)")) 'Early failure markers are supported.'
Assert-Summary (Invoke-Summary ($failedRun + "$prefix started ===")) $generic 'Never reuse a reason during a retry.'
Assert-Summary (Invoke-Summary ($failedRun + (Invocation $runId $viiperConflict 3010))) $generic 'Restart is not failure.'
Assert-Summary (Invoke-Summary ($failedRun.TrimEnd() + ' private details')) $generic 'Reject malformed reason codes.'
$long = Invocation $runId ($viiperConflict + "`r`n" + ('x' * 15000))
Assert-Summary (Invoke-Summary $long.Substring($long.Length - 12000)) $viiperExpected `
    'A correlated reason remains usable when the initial error has scrolled out of the log tail.'

Write-Output "Infrastructure failure summary regression checks passed ($script:CaseCount cases)."
