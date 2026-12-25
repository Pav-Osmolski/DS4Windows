[CmdletBinding()]
param(
    [Parameter(Mandatory = $true)]
    [string]$BackendScript
)

Set-StrictMode -Version Latest
$ErrorActionPreference = "Stop"

$backendPath = (Resolve-Path -LiteralPath $BackendScript).Path
$tokens = $null
$parseErrors = $null
$ast = [Management.Automation.Language.Parser]::ParseFile(
    $backendPath, [ref]$tokens, [ref]$parseErrors)
if ($parseErrors.Count -gt 0) {
    throw "Backend installer has PowerShell parse errors: " +
        (($parseErrors | ForEach-Object Message) -join "; ")
}

function Get-BackendFunctionDefinition([string]$name) {
    $definition = $ast.Find({
        param($node)
        $node -is [Management.Automation.Language.FunctionDefinitionAst] -and
            $node.Name -eq $name
    }, $true)
    if (-not $definition) {
        throw "Backend installer function is missing: $name"
    }
    return $definition.Extent.Text
}

# Import the literal needed by the extracted startup functions without running
# the installer's top-level code (which would touch real machine state).
$argumentAssignments = @($ast.FindAll({
    param($node)
    $node -is [Management.Automation.Language.AssignmentStatementAst] -and
        $node.Left -is [Management.Automation.Language.VariableExpressionAst] -and
        $node.Left.VariablePath.UserPath -eq 'script:ViiperDefaultServerArguments'
}, $true))
if ($argumentAssignments.Count -ne 1 -or
        $argumentAssignments[0].Right -isnot [Management.Automation.Language.CommandExpressionAst] -or
        $argumentAssignments[0].Right.Expression -isnot [Management.Automation.Language.StringConstantExpressionAst]) {
    throw 'Backend startup arguments must have one literal definition.'
}
$script:ViiperDefaultServerArguments = $argumentAssignments[0].Right.Expression.Value
if ($script:ViiperDefaultServerArguments -ne
        'server --usb.retained-import-authority-id=4923336367393615921') {
    throw 'Backend startup arguments lost the required retained-import authority.'
}
$script:ViiperManagedKeyArgument = ""
Invoke-Expression (Get-BackendFunctionDefinition 'Set-ViiperLoopbackPorts')
Set-ViiperLoopbackPorts 3241 3242

foreach ($functionName in @(
        "ConvertTo-VersionFromObject",
        "Get-UsbipUninstallEntry",
        "Set-UsbipReplacementBoundary",
        "Remove-MismatchedUsbipPackage",
        "Resolve-UsbipReplacementBoundary",
        "Test-Ds4WindowsOwnedUsbipPort",
        "Suspend-StartupTasksUntilInfrastructureReady",
        "Set-InfrastructureStartupFailClosed")) {
    Invoke-Expression (Get-BackendFunctionDefinition $functionName)
}

# Parse the new upstream port output and the older quoted form without running
# any installer top-level code or touching the installed USB/IP driver.
foreach ($case in @(
        @{ Line = '-> serial: '; Owned = $true },
        @{ Line = '-> serial: DS4W0123456789A'; Owned = $true },
        @{ Line = '-> serial: foreign'; Owned = $false },
        @{ Line = "-> serial: 'foreign'"; Owned = $false },
        @{ Line = "-> serial ''"; Owned = $true },
        @{ Line = "-> serial 'DS4W0123456789A'"; Owned = $true },
        @{ Line = "-> serial 'foreign'"; Owned = $false },
        @{ Line = '-> serial foreign'; Owned = $false })) {
    foreach ($location in @('localhost:3241/17-4', 'remote.example:3241/17-4',
            'localhost:3240/17-4', 'localhost:3241/x1-protected')) {
        $block = "Port 07: device in use at high-speed`n -> usbip://$location`n $($case.Line)`n -> mode: low-latency"
        $expected = $case.Owned -and $location -eq 'localhost:3241/17-4'
        if ((Test-Ds4WindowsOwnedUsbipPort $block) -ne $expected) {
            throw "USB-IP cleanup ownership mismatch: $location / $($case.Line)"
        }
    }
}
foreach ($serial in @('', 'foreign', 'DS4W0123456789A')) {
    $block = "Port 07: device in use at high-speed`n -> usbip://localhost:13241/17-4`n -> serial: $serial"
    if ((Test-Ds4WindowsOwnedUsbipPort $block 13241) -ne ($serial -eq 'DS4W0123456789A')) {
        throw "Alternate USB/IP endpoint ownership did not require a DS4Windows serial."
    }
    if (Test-Ds4WindowsOwnedUsbipPort $block 13242) {
        throw "USB/IP cleanup accepted an unconfigured alternate port."
    }
}
Write-Host "USB-IP cleanup rejects foreign imports in both port-output formats."

& {
    Invoke-Expression (Get-BackendFunctionDefinition 'Test-UsbipRuntime')
    $script:UsbipExecutableSha256 = 'test hash'
    $script:UsbipLibrarySha256 = 'test hash'
    function Test-Path { return $true }
    function Test-FileSha256 { return $true }
    function Split-Path { return 'C:\Fixture' }
    function Write-SetupLog { }
    function Invoke-UsbipRuntimeFixture {
        Set-Variable -Name LASTEXITCODE -Scope 1 -Value -1073741515
    }

    if ((Test-UsbipRuntime 'Invoke-UsbipRuntimeFixture') -or
            $script:UsbipRuntimeProbeState -ne 'missing-runtime-dll') {
        throw 'USB/IP did not distinguish a missing runtime DLL from a driver failure.'
    }
}

$testRoot = Join-Path ([IO.Path]::GetTempPath()) (
    "DS4Windows-Usbip-Reboot-Test-" + [Guid]::NewGuid().ToString("N"))
New-Item -ItemType Directory -Path $testRoot | Out-Null

try {
    $usbipRoot = Join-Path $testRoot "USBip"
    New-Item -ItemType Directory -Path $usbipRoot | Out-Null
    $script:CanonicalUsbipPath = Join-Path $usbipRoot "usbip.exe"
    $uninstaller = Join-Path $usbipRoot "unins000.exe"
    [IO.File]::WriteAllBytes($script:CanonicalUsbipPath, [byte[]](0))
    [IO.File]::WriteAllBytes($uninstaller, [byte[]](0))
    $script:UsbipReplacementStatePath = Join-Path $testRoot `
        "usbip-replacement-pending.json"
    $script:InstallerLogRoot = Join-Path $testRoot "Installer logs"
    $script:UsbipReplacementPhaseOne = $false
    $script:RebootRecommended = $false
    $script:UsbipRuntimeReady = $true
    $script:RebootBoundaryPending = $false
    $script:CurrentTestBoot = "boot-a"
    $script:PostRebootChecks = 0
    $script:FakeUninstallExitCode = 0

    function Get-WindowsBootSessionId {
        return $script:CurrentTestBoot
    }
    function Assert-UsbipPostRebootState {
        $script:PostRebootChecks++
    }
    function Write-SetupLog {
        param([string]$message, $color)
    }
    $script:FakeStartupTasks = @{
        RunVIIPER = $true
        RunDS4Windows = $true
    }
    function Test-HighestLogonTask {
        param(
            [string]$taskName,
            [string]$executablePath,
            [string]$arguments,
            [string]$workingDirectory,
            [bool]$requireEnabled = $true
        )
        return $script:FakeStartupTasks.ContainsKey($taskName) -and
            (-not $requireEnabled -or
            $script:FakeStartupTasks[$taskName])
    }
    function Test-ManagedStartupTaskMarker {
        param($registered)
        return $null -ne $registered
    }
    function Test-ManagedStartupTaskOwnership {
        param($registered, [string]$taskName)
        return $null -ne $registered
    }
    function Save-ManagedStartupTaskBackup {
        param($registered, [string]$taskName, [switch]$IncludeMarked)
        if (-not $registered -or -not $IncludeMarked) {
            throw "Reboot containment must preserve the marked task before disabling it."
        }
    }
    function Test-HighestLogonTaskDefinition {
        return $true
    }
    function Get-RootScheduledTask {
        param([string]$taskName)
        if (-not $script:FakeStartupTasks.ContainsKey($taskName)) {
            return $null
        }
        return [pscustomobject]@{
            TaskPath = "\"
            TaskName = $taskName
            Description = "DS4Windows managed startup task v1"
            Settings = [pscustomobject]@{
                Enabled = $script:FakeStartupTasks[$taskName]
            }
        }
    }
    function Disable-ScheduledTask {
        param(
            [string]$TaskPath,
            [string]$TaskName,
            $ErrorAction
        )
        $script:FakeStartupTasks[$TaskName] = $false
    }
    function Get-ScheduledTask {
        param(
            [string]$TaskPath,
            [string]$TaskName,
            $ErrorAction
        )
        return [pscustomobject]@{
            Settings = [pscustomobject]@{
                Enabled = $script:FakeStartupTasks[$TaskName]
            }
        }
    }
    function Start-Process {
        param(
            [string]$FilePath,
            [object]$ArgumentList,
            [string]$WindowStyle,
            [switch]$PassThru
        )
        $script:CapturedUninstallArguments = [string]$ArgumentList
        if ($WindowStyle -ne 'Hidden') {
            throw "USB-IP uninstaller must not open an interactive window."
        }
        if (-not [string]::Equals((Resolve-Path -LiteralPath $FilePath).Path,
                (Resolve-Path -LiteralPath $uninstaller).Path,
                [StringComparison]::OrdinalIgnoreCase)) {
            throw "Replacement test attempted an unexpected executable."
        }
        $process = [pscustomobject]@{
            ExitCode = $script:FakeUninstallExitCode
        }
        $process | Add-Member ScriptMethod WaitForExit {
            param([int]$milliseconds)
            return $true
        }
        $process | Add-Member ScriptMethod Refresh { }
        return $process
    }

    # Model the verified UDE / missing filter repair path. Query only fixture
    # records and never invoke a real uninstaller or read the host registry.
    & {
        $version = [Version]'0.9.8.1'
        $record = [pscustomobject]@{
            QuietUninstallString = '"' + $uninstaller + '"'
            DisplayName = "USBip 0.9.8.1"
            DisplayVersion = "0.9.8.1"
            Publisher = "usbip-win2"
            InstallLocation = "$usbipRoot\"
            PSPath = 'Fixture'
        }
        function Get-UsbipUninstallRecords { $records }
        $records = @($record)
        foreach ($name in @('USBip version 0.9.8.1', 'USBip 0.9.8.1')) {
            $record.DisplayName = $name
            if ((Get-UsbipUninstallEntry $version) -ne $record) {
                throw "Expected to recognise the exact registration for $name."
            }
        }
        foreach ($case in @(
            @{ Field = 'DisplayName'; Value = 'USBip 0.9.8.10' },
            @{ Field = 'DisplayName'; Value = 'USBip 0.9.8.1 other' },
            @{ Field = 'DisplayName'; Value = 'USBip version 0.9.7.7' },
            @{ Field = 'Publisher'; Value = 'other' },
            @{ Field = 'InstallLocation'; Value = $testRoot },
            @{ Field = 'InstallLocation'; Value = '' }
        )) {
            $candidate = $record.PSObject.Copy()
            $candidate.$($case.Field) = $case.Value
            $records = @($candidate)
            $rejected = $false
            try { [void](Get-UsbipUninstallEntry $version) }
            catch { $rejected = $_.Exception.Message.StartsWith('The exact usbip-win2 AppId record') }
            if (-not $rejected) { throw "Accepted unexpected $($case.Field) in USB/IP registration." }
        }
        $records = @($record, $record)
        try {
            [void](Get-UsbipUninstallEntry $version)
            throw 'Accepted duplicate USB/IP registrations.'
        }
        catch {
            if (-not $_.Exception.Message.StartsWith('Multiple uninstall records')) { throw }
        }
        $records = @($record)
        if ($null -ne (Get-UsbipUninstallEntry ([Version]'0.9.7.7'))) {
            throw 'An unrelated installed version matched the USB/IP registration.'
        }
        Invoke-Expression (Get-BackendFunctionDefinition 'Get-UsbipDriverIntegrity')
        function Get-CimInstance($className, $Filter) {
            if ($Filter -eq "Name='usbip2_ude'") { [pscustomobject]@{ PathName = $udePath } }
        }
        function Resolve-SystemDriverPath($path) { $path }
        $udePath = Join-Path $usbipRoot 'usbip2_ude.sys'
        [IO.File]::WriteAllBytes($udePath, [byte[]](1))
        $script:UsbipUdeDriverSha256 = (Get-FileHash -LiteralPath $udePath -Algorithm SHA256).Hash
        $script:UsbipFilterDriverSha256 = 'unused'
        $drivers = Get-UsbipDriverIntegrity
        if ($drivers.Safe -or $drivers.Message -notmatch 'usbip2_ude verified .*usbip2_filter service is missing') {
            throw 'Expected a verified UDE with a missing filter.'
        }
        $sameVersion = Get-UsbipUninstallEntry $version
        if (Remove-MismatchedUsbipPackage $sameVersion $version $version) {
            throw 'An unchanged healthy version should not be replaced.'
        }
        $removed = Remove-MismatchedUsbipPackage $sameVersion $version $version -ForceUnsafeReplacement
        if (-not $removed -or -not $script:RebootRecommended -or -not $script:UsbipReplacementPhaseOne) {
            throw 'A missing filter must go through the normal restart boundary.'
        }
        $state = Get-Content -Raw -LiteralPath $script:UsbipReplacementStatePath | ConvertFrom-Json
        if ($state.RemovedVersion -ne '0.9.8.1' -or $state.RequiredVersion -ne '0.9.8.1') {
            throw 'Missing filter repair did not persist the correct replacement versions.'
        }
        Remove-Item -LiteralPath $script:UsbipReplacementStatePath
        Write-Output 'USB/IP same-version repair passed identity and missing filter checks.'
    }
    $script:UsbipReplacementPhaseOne = $false
    $script:RebootRecommended = $false
    $script:UsbipRuntimeReady = $true

    $entry = [pscustomobject]@{
        DisplayVersion = "0.9.7.7"
        QuietUninstallString = '"' + $uninstaller + '"'
        UninstallString = $null
    }
    $removed = Remove-MismatchedUsbipPackage $entry `
        ([Version]"0.9.7.7") ([Version]"0.9.8.1")
    if (-not $removed -or -not $script:UsbipReplacementPhaseOne -or
            -not $script:RebootRecommended -or
            $script:UsbipRuntimeReady) {
        throw "0.9.7.7 phase-one replacement contract did not converge."
    }

    $state = Get-Content -LiteralPath $script:UsbipReplacementStatePath `
        -Raw | ConvertFrom-Json
    if ($state.BootSessionId -ne "boot-a" -or
            $state.RemovedVersion -ne "0.9.7.7" -or
            $state.RequiredVersion -ne "0.9.8.1") {
        throw "USB-IP replacement marker did not preserve exact versions."
    }
    if (-not $state.UninstallLogPath.StartsWith($script:InstallerLogRoot) -or
            -not $script:CapturedUninstallArguments.Contains(
                '/LOG="' + $state.UninstallLogPath + '"') -or
            -not $script:CapturedUninstallArguments.Contains('/NORESTART')) {
        throw "USB-IP uninstall diagnostics must survive reboot with a quoted log path."
    }
    $firstUninstallLogPath = $state.UninstallLogPath

    $sameBootRejected = $false
    try {
        Resolve-UsbipReplacementBoundary
    }
    catch {
        $sameBootRejected = $_.Exception.Message -match
            "Restart Windows before"
    }
    if (-not $sameBootRejected -or
            -not $script:RebootBoundaryPending -or
            -not (Test-Path -LiteralPath $script:UsbipReplacementStatePath)) {
        throw "USB-IP replacement crossed its same-boot safety boundary."
    }

    $script:CurrentTestBoot = "boot-b"
    $script:RebootBoundaryPending = $false
    Resolve-UsbipReplacementBoundary
    if ($script:PostRebootChecks -ne 1 -or
            (Test-Path -LiteralPath $script:UsbipReplacementStatePath)) {
        throw "USB-IP replacement did not validate and clear after reboot."
    }

    Suspend-StartupTasksUntilInfrastructureReady `
        (Join-Path $testRoot "viiper.exe") `
        (Join-Path $testRoot "DS4Windows.exe")
    if ($script:FakeStartupTasks.RunVIIPER -or
            $script:FakeStartupTasks.RunDS4Windows) {
        throw "Startup tasks could race phase-two USB-IP setup after reboot."
    }

    $script:FakeStartupTasks.RunVIIPER = $true
    $script:FakeStartupTasks.RunDS4Windows = $true
    Set-InfrastructureStartupFailClosed `
        (Join-Path $testRoot "viiper.exe") `
        (Join-Path $testRoot "DS4Windows.exe")
    if ($script:FakeStartupTasks.RunVIIPER -or
            $script:FakeStartupTasks.RunDS4Windows) {
        throw "Failed setup could leave an owned startup task enabled."
    }

    $backendText = Get-Content -LiteralPath $backendPath -Raw
    if ([regex]::Matches($backendText,
            'Suspend-StartupTasksForSetup').Count -lt 3) {
        throw "Both reboot-pending branches must suspend startup tasks."
    }

    # A failed uninstaller must never leave a marker that authorizes phase two.
    $script:CurrentTestBoot = "boot-c"
    $script:FakeUninstallExitCode = 5
    $script:UsbipReplacementPhaseOne = $false
    $failedUninstallRejected = $false
    try {
        [void](Remove-MismatchedUsbipPackage $entry `
            ([Version]"0.9.7.7") ([Version]"0.9.8.1"))
    }
    catch {
        $failedUninstallRejected = $_.Exception.Message -match "exit code 5"
    }
    if (-not $failedUninstallRejected -or
            (Test-Path -LiteralPath $script:UsbipReplacementStatePath)) {
        throw "A failed USB-IP uninstall could authorize a later phase."
    }
    if ($script:CapturedUninstallArguments.Contains($firstUninstallLogPath)) {
        throw "A later uninstall must not overwrite the earlier diagnostic log."
    }

    Write-Host "USB-IP 0.9.7.7 -> reboot -> 0.9.8.1 state simulation passed."
}
finally {
    Remove-Item -LiteralPath $testRoot -Recurse -Force `
        -ErrorAction SilentlyContinue
}

# Exercise the real post-reboot inspection with fully mocked Windows/native
# queries. Do not dot-source the installer or mutate drivers on the test host.
& {
    Invoke-Expression (Get-BackendFunctionDefinition 'Test-UsbipDeviceIsPresent')
    Invoke-Expression (Get-BackendFunctionDefinition 'Assert-UsbipPostRebootState')
    $script:PnPUtilPath = 'Invoke-TestDriverStoreQuery'
    $script:TestDeviceRecords = @()
    $script:TestDriverRecords = @()
    $script:TestDriverStoreOutput = 'No third-party driver packages.'
    $script:TestDriverStoreExitCode = 0
    $script:TestQueryFailure = $false
    $script:TestDriverStoreCalls = 0
    $script:TestPostRebootMessages = [Collections.Generic.List[string]]::new()

    function Get-CimInstance {
        param([string]$ClassName, [string]$ErrorAction)
        if ($script:TestQueryFailure) { throw 'Mock WMI query failed' }
        switch ($ClassName) {
            'Win32_PnPEntity' { return $script:TestDeviceRecords }
            'Win32_SystemDriver' { return $script:TestDriverRecords }
            default { throw "Unexpected live query: $ClassName" }
        }
    }
    function Write-SetupLog {
        param([string]$message, $color)
        $script:TestPostRebootMessages.Add($message)
    }
    function Invoke-TestDriverStoreQuery {
        param([string]$operation)
        if ($operation -ne '/enum-drivers') { throw 'Unexpected native mutation' }
        $script:TestDriverStoreCalls++
        $script:LASTEXITCODE = $script:TestDriverStoreExitCode
        return $script:TestDriverStoreOutput
    }

    $cases = @(
        @{ Name='No remaining device'; Device=$null; Allowed=$true },
        @{ Name='Explicitly non-present record'; Device=@{Present=$false;ConfigManagerErrorCode=0};Allowed=$true },
        @{ Name='Phantom with unknown Present'; Device=@{ConfigManagerErrorCode=45};Allowed=$true },
        @{ Name='Phantom with null Present'; Device=@{Present=$null;ConfigManagerErrorCode=45};Allowed=$true },
        @{ Name='Present overrides contradictory phantom code'; Device=@{Present=$true;ConfigManagerErrorCode=45};Allowed=$false },
        @{ Name='Unknown presence fails closed'; Device=@{ConfigManagerErrorCode=0};Allowed=$false },
        @{ Name='Null presence fails closed'; Device=@{Present=$null;ConfigManagerErrorCode=0};Allowed=$false },
        @{ Name='Disabled is still present'; Device=@{Present=$true;ConfigManagerErrorCode=22};Allowed=$false },
        @{ Name='Driverless is still present'; Device=@{Present=$true;ConfigManagerErrorCode=28};Allowed=$false },
        @{ Name='Phantom cannot bypass running UDE'; Device=@{Present=$false;ConfigManagerErrorCode=45};Driver='usbip2_ude';Allowed=$false },
        @{ Name='Phantom cannot bypass running filter'; Device=@{Present=$false;ConfigManagerErrorCode=45};Driver='usbip2_filter';Allowed=$false },
        @{ Name='Phantom cannot bypass retained UDE package'; Device=@{Present=$false;ConfigManagerErrorCode=45};Package='usbip2_ude.inf';Allowed=$false },
        @{ Name='Phantom cannot bypass retained filter package'; Device=@{Present=$false;ConfigManagerErrorCode=45};Package='usbip2_filter.inf';Allowed=$false },
        @{ Name='DriverStore query failure fails closed'; Device=$null;NativeExit=1;Allowed=$false },
        @{ Name='WMI failure fails closed'; Device=$null;QueryFailure=$true;Allowed=$false }
    )
    foreach ($case in $cases) {
        $script:TestDeviceRecords = @()
        if ($null -ne $case.Device) {
            $record = @{Service='usbip2_ude';PNPDeviceID='ROOT\USBIP_WIN2\0000';Status='Mock'}
            foreach ($key in $case.Device.Keys) { $record[$key] = $case.Device[$key] }
            $script:TestDeviceRecords = @([pscustomobject]$record)
        }
        $script:TestDriverRecords = @()
        if ($case.ContainsKey('Driver')) {
            $script:TestDriverRecords = @([pscustomobject]@{Name=$case.Driver;State='Running'})
        }
        $script:TestDriverStoreOutput = if ($case.ContainsKey('Package')) { $case.Package } else { 'No packages.' }
        $script:TestDriverStoreExitCode = if ($case.ContainsKey('NativeExit')) { $case.NativeExit } else { 0 }
        $script:TestQueryFailure = $case.ContainsKey('QueryFailure')
        $script:TestDriverStoreCalls = 0
        $script:TestPostRebootMessages.Clear()
        $allowed = $true
        try { Assert-UsbipPostRebootState } catch { $allowed = $false }
        if ($allowed -ne $case.Allowed) { throw "Post-reboot policy failed: $($case.Name)" }
        if ($allowed -and $script:TestDriverStoreCalls -ne 1) {
            throw "DriverStore inspection was skipped: $($case.Name)"
        }
        if ($null -ne $case.Device -and
            -not ($script:TestPostRebootMessages -match 'PNPDeviceID=ROOT')) {
            throw "Missing device diagnostics: $($case.Name)"
        }
    }
    # Mock the boundary file too: exercise the real resolver without writing
    # or deleting installer state on the host.
    $script:UsbipReplacementStatePath = 'MockBoundary:\usbip-replacement.json'
    $script:TestBoundaryExists = $true
    function Test-Path {
        param([string]$LiteralPath)
        if ($LiteralPath -ne $script:UsbipReplacementStatePath) {
            throw 'Unexpected filesystem query'
        }
        return $script:TestBoundaryExists
    }
    function Get-Content {
        param([string]$LiteralPath, [switch]$Raw)
        if ($LiteralPath -ne $script:UsbipReplacementStatePath) {
            throw 'Unexpected state read'
        }
        return '{"BootSessionId":"boot-a"}'
    }
    function Remove-Item {
        param([string]$LiteralPath, [switch]$Force)
        if ($LiteralPath -ne $script:UsbipReplacementStatePath -or -not $Force) {
            throw 'Unexpected state removal'
        }
        $script:TestBoundaryExists = $false
    }
    function Get-WindowsBootSessionId { return 'boot-b' }
    $script:TestQueryFailure = $false
    $script:TestDriverStoreExitCode = 0
    $script:TestDriverStoreOutput = 'No packages.'
    $script:TestDriverRecords = @()
    $script:TestDeviceRecords = @([pscustomobject]@{
        Service='usbip2_ude';PNPDeviceID='ROOT\USBIP_WIN2\0000';Present=$true;ConfigManagerErrorCode=0;Status='Mock'
    })
    $rejected = $false
    try { Resolve-UsbipReplacementBoundary } catch { $rejected = $true }
    if (-not $rejected -or -not $script:TestBoundaryExists) {
        throw 'An unsafe inspection must retain its reboot boundary.'
    }
    $script:TestDeviceRecords[0].Present = $false
    $script:TestDeviceRecords[0].ConfigManagerErrorCode = 45
    Resolve-UsbipReplacementBoundary
    if ($script:TestBoundaryExists) {
        throw 'A fully verified inspection must clear its boundary.'
    }
    Write-Host "USB-IP post-reboot inspection passed $($cases.Count) presence, driver and DriverStore cases plus boundary retention/recovery."
}

& {
    Invoke-Expression (Get-BackendFunctionDefinition "Invoke-UsbipComponentAction")
    Invoke-Expression (Get-BackendFunctionDefinition "Install-VerifiedUsbipComponent")
    $script:RequiredUsbipVersion = [Version]"0.9.8.1"
    $script:CanonicalUsbipPath = "MockUsbip:\usbip.exe"
    $script:UsbipReplacementStatePath = "MockUsbip:\boundary.json"
    $script:BundledUsbipInstallerPath = "MockUsbip:\setup.exe"
    $script:UsbipInstallerSha256 = "mock-digest"
    $script:InstallDir = "MockUsbip:\viiper"
    $script:InfrastructureRegistryPath = "MockUsbip:\registry"
    $script:ComponentState = ""
    $script:ComponentBoot = "boot-a"
    $script:ComponentInstalled = $true
    $script:ComponentReady = $true
    $script:ComponentImports = @()
    $script:ComponentPostRebootSafe = $true
    $script:ComponentInstalls = 0
    $script:ComponentUninstalls = 0
    $script:ComponentInstallerExit = 0
    $script:ComponentDriverCount = 0
    $script:ComponentCitrix = $null
    $script:ComponentRepairMarkers = [pscustomobject]@{
        CitrixUsbMonitorRepairBoot = $null
        PortableUsbipInstallBoot = $null
    }

    function Get-UsbipComponentState { $script:ComponentState }
    function Set-UsbipComponentState([string]$state) { $script:ComponentState = $state }
    function Get-WindowsBootSessionId { $script:ComponentBoot }
    function Get-CitrixUsbMonitorState { $script:ComponentCitrix }
    function Get-ItemProperty([string]$LiteralPath) {
        if ($LiteralPath -ne $script:InfrastructureRegistryPath) { throw "Unexpected registry read" }
        $script:ComponentRepairMarkers
    }
    function Set-PortableDriverRepairBoot([string]$name, [string]$boot) {
        $script:ComponentRepairMarkers.$name = $boot
    }
    function Get-UsbipDriverIntegrity { [pscustomobject]@{ InstalledServiceCount = $script:ComponentDriverCount } }
    function Get-UsbipUninstallRecords { @() }
    function Get-UsbipInstalledVersion { $script:RequiredUsbipVersion }
    function Test-PinnedUsbipComponent { $script:ComponentReady }
    function Get-UsbipUninstallEntry { "mock-uninstall" }
    function Assert-SafeManagedDirectory([string]$path) { $path }
    function New-Item { }
    function Protect-ElevatedTaskTargetDirectory { }
    function Get-UsbipImportedPortBlocks { $script:ComponentImports }
    function Test-Path([string]$LiteralPath) {
        if ($LiteralPath -eq $script:CanonicalUsbipPath) { return $script:ComponentInstalled }
        if ($LiteralPath -eq $script:UsbipReplacementStatePath) { return $false }
        throw "Unexpected path: $LiteralPath"
    }
    function Remove-MismatchedUsbipPackage($entry, $installed, $required, [switch]$IntentionalRemoval) {
        if (-not $IntentionalRemoval -or $entry -ne "mock-uninstall") { throw "Wrong uninstaller invocation" }
        $script:ComponentUninstalls++
        $script:ComponentState = "Removing:" + $script:ComponentBoot
        $script:ComponentInstalled = $script:ComponentReady = $false
        return $true
    }
    function Assert-UsbipPostRebootState {
        if (-not $script:ComponentPostRebootSafe) { throw "Old USB/IP package remains" }
    }
    function Assert-FileSha256([string]$path, [string]$digest) {
        if ($path -ne $script:BundledUsbipInstallerPath -or $digest -ne $script:UsbipInstallerSha256) {
            throw "Wrong restore package"
        }
    }
    function Start-Process($FilePath, $ArgumentList, [switch]$PassThru, [switch]$Wait, $WindowStyle) {
        if ($FilePath -ne $script:BundledUsbipInstallerPath -or -not $Wait) { throw "Unexpected process" }
        $script:ComponentInstalls++
        $script:ComponentInstalled = $true
        $script:ComponentReady = $script:ComponentInstallerExit -eq 0
        [pscustomobject]@{ ExitCode = $script:ComponentInstallerExit }
    }

    $script:ComponentImports = @("foreign import")
    $blocked = $false
    try { Invoke-UsbipComponentAction Remove } catch { $blocked = $true }
    if (-not $blocked -or $script:ComponentState -or $script:ComponentUninstalls) {
        throw "An active USB/IP import must block all removal mutations."
    }
    $script:ComponentImports = @()
    if ((Invoke-UsbipComponentAction Remove) -ne 3010 -or $script:ComponentState -ne "Removing:boot-a") {
        throw "Removal did not record the boot boundary."
    }
    if ((Invoke-UsbipComponentAction Verify) -ne 3010) { throw "Same-boot removal verification was allowed." }
    if ((Invoke-UsbipComponentAction Restore) -ne 3010 -or $script:ComponentInstalls) {
        throw "Restore crossed the pending removal boundary."
    }
    $script:ComponentBoot = "boot-b"
    $script:ComponentPostRebootSafe = $false
    $blocked = $false
    try { Invoke-UsbipComponentAction Verify } catch { $blocked = $true }
    if (-not $blocked -or $script:ComponentState -ne "Removing:boot-a") {
        throw "An incomplete removal was marked verified."
    }
    $script:ComponentPostRebootSafe = $true
    if ((Invoke-UsbipComponentAction Verify) -ne 0 -or $script:ComponentState -ne "Removed") {
        throw "Verified removal did not retain the intentional pause."
    }
    $script:ComponentInstallerExit = 3010
    if ((Invoke-UsbipComponentAction Restore) -ne 3010 -or $script:ComponentState -ne "Restoring:boot-b") {
        throw "Restore did not retain the restart requirement."
    }
    $script:ComponentBoot = "boot-c"
    $script:ComponentReady = $true
    if ((Invoke-UsbipComponentAction Restore) -ne 0 -or $script:ComponentState -or
            $script:ComponentInstalls -ne 1 -or $script:ComponentUninstalls -ne 1) {
        throw "A verified restore should clear the pause without running the installer twice."
    }
    Write-Host "USB-IP component management passed active-import, reboot, removal verification and restoration checks."

    $script:ComponentInstalled = $script:ComponentReady = $false
    $script:ComponentCitrix = [pscustomobject]@{ State = "Stopped"; Start = 4 }
    $script:ComponentRepairMarkers.CitrixUsbMonitorRepairBoot = $script:ComponentBoot
    if ((Invoke-UsbipComponentAction InstallPortableUsbip) -ne 3010 -or $script:ComponentInstalls -ne 1) {
        throw "Portable USB/IP setup crossed the Citrix repair boot boundary."
    }

    $script:ComponentBoot = "boot-d"
    $script:ComponentCitrix.State = "Running"
    $blocked = $false
    try { Invoke-UsbipComponentAction InstallPortableUsbip } catch { $blocked = $_.Exception.Message -like "*Citrix*" }
    if (-not $blocked -or $script:ComponentInstalls -ne 1) {
        throw "Portable USB/IP setup proceeded while the Citrix service was still loaded."
    }

    $script:ComponentCitrix.State = "Stopped"
    $script:ComponentDriverCount = 1
    $blocked = $false
    try { Invoke-UsbipComponentAction InstallPortableUsbip } catch { $blocked = $_.Exception.Message -like "*existing USB/IP*" }
    if (-not $blocked -or $script:ComponentInstalls -ne 1) {
        throw "Portable USB/IP setup overlaid a residual driver."
    }

    $script:ComponentDriverCount = 0
    if ((Invoke-UsbipComponentAction InstallPortableUsbip) -ne 3010 -or $script:ComponentInstalls -ne 2 -or
            $script:ComponentRepairMarkers.PortableUsbipInstallBoot -ne "boot-d") {
        throw "Portable USB/IP installation did not preserve its own restart requirement."
    }
    $script:ComponentReady = $true
    if ((Invoke-UsbipComponentAction InstallPortableUsbip) -ne 3010) {
        throw "Portable USB/IP setup reported success before the restart requested by the installer."
    }
    $script:ComponentBoot = "boot-e"
    if ((Invoke-UsbipComponentAction InstallPortableUsbip) -ne 0 -or $script:ComponentInstalls -ne 2) {
        throw "Portable USB/IP setup should accept the verified driver after the restart."
    }
    Write-Host "Portable USB/IP repair passed both restart boundaries, the active Citrix guard, and residual driver refusal."
}
