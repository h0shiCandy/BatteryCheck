#requires -Version 7.0
[CmdletBinding()]
param(
    [Parameter(Mandatory)][string]$Msi,
    [Parameter(Mandatory)][string]$Payload
)

# Inspect the built MSI without installing anything. Ignore the machine's
# installed product state and never run the install or removal sequences.
$ErrorActionPreference = 'Stop'
$Msi = (Resolve-Path -LiteralPath $Msi).Path
$Payload = (Resolve-Path -LiteralPath $Payload).Path
$installer = New-Object -ComObject WindowsInstaller.Installer
$db = $installer.OpenDatabase($Msi, 0)

function Read-InstallerRows([string]$Query) {
    $view = $db.OpenView($Query)
    [void]$view.Execute()
    try { while ($row = $view.Fetch()) { ,$row } }
    finally { [void]$view.Close() }
}

foreach ($name in 'Banner','Dialog') {
    $row = Read-InstallerRows "SELECT Data FROM Binary WHERE Name='WixUI_Bmp_$name'"
    $stream = $row.ReadStream(1, $row.DataSize(1), 1)
    $bytes = [Text.Encoding]::Latin1.GetBytes($stream)
    $source = Join-Path $PSScriptRoot "Branding$name.bmp"
    if ([Convert]::ToHexString([Security.Cryptography.SHA256]::HashData($bytes)) -ne (Get-FileHash -LiteralPath $source).Hash) {
        throw "Wrong branding bitmap: $name."
    }
}

$actual = @(Read-InstallerRows 'SELECT FileName, FileSize FROM File' | ForEach-Object {
    $_.StringData(1).Split('|')[-1] + [char]9 + $_.IntegerData(2)
})
$expected = @(Get-ChildItem -LiteralPath $Payload -File -Recurse -Force | ForEach-Object {
    $_.Name + [char]9 + $_.Length
})
if (Compare-Object $expected $actual -CaseSensitive) { throw 'The MSI file table differs from the published files.' }
$version = (Read-InstallerRows "SELECT Value FROM Property WHERE Property='ProductVersion'").StringData(1)
$appVersion = [Reflection.AssemblyName]::GetAssemblyName((Join-Path $Payload 'BatteryCheck.dll')).Version.ToString(3)
if ($version -cne $appVersion) { throw "MSI $version and application $appVersion differ." }
Write-Host "Version $version, both bitmaps and $($expected.Count) published files passed."

# Details must be driven by Windows Installer events while ExecuteAction is running.
if (Read-InstallerRows "SELECT Control FROM Control WHERE Dialog_='SetupOptionsDlg' AND Type='ScrollableText'") {
    throw 'Found a static file list on the shortcut page.'
}
$progress = Read-InstallerRows "SELECT Attributes FROM Dialog WHERE Dialog='BatteryProgressDlg'"
$show = Read-InstallerRows "SELECT Sequence, Condition FROM InstallUISequence WHERE Action='BatteryProgressDlg'"
$execute = Read-InstallerRows "SELECT Sequence FROM InstallUISequence WHERE Action='ExecuteAction'"
$stock = Read-InstallerRows "SELECT Condition FROM InstallUISequence WHERE Action='ProgressDlg'"
if (($progress.IntegerData(1) -band 2) -or $show.StringData(2) -or
    $show.IntegerData(1) -ne ($execute.IntegerData(1) - 1) -or $stock.StringData(1) -ne '0') {
    throw 'Expected one modeless progress dialog immediately before ExecuteAction.'
}
$events = @{ ActionText='ActionText'; ProgressBar='SetProgress' }
foreach ($id in $events.Keys) {
    $binding = Read-InstallerRows "SELECT Event, Attribute FROM EventMapping WHERE Dialog_='BatteryProgressDlg' AND Control_='$id'"
    $attribute = if ($id -eq 'ProgressBar') { 'Progress' } else { 'Text' }
    if ($binding.StringData(1) -ne $events[$id] -or $binding.StringData(2) -ne $attribute) { throw "Missing progress binding for $id." }
}
$history = Read-InstallerRows "SELECT Attributes FROM Control WHERE Dialog_='BatteryProgressDlg' AND Control='History' AND Type='ScrollableText'"
$embedded = Read-InstallerRows "SELECT Attributes, MessageFilter, Data FROM MsiEmbeddedUI WHERE MsiEmbeddedUI='ProgressLog'"
if (!$history -or ($history.IntegerData(1) -band 1) -or !$embedded -or
    $embedded.IntegerData(1) -ne 1 -or $embedded.IntegerData(2) -ne 0x300 -or !$embedded.DataSize(3)) {
    throw 'Expected a collapsed history box and an embedded handler for ActionStart and ActionData.'
}
$module = Join-Path (Split-Path -Parent $Payload) 'ProgressLog.dll'
$binary = [Text.Encoding]::Latin1.GetBytes($embedded.ReadStream(3, $embedded.DataSize(3), 1))
if ([Convert]::ToHexString([Security.Cryptography.SHA256]::HashData($binary)) -ne (Get-FileHash -LiteralPath $module).Hash) {
    throw 'The history handler differs from the DLL produced by this build.'
}
foreach ($action in 'Show','Hide') {
    $rule = Read-InstallerRows "SELECT Condition FROM ControlCondition WHERE Dialog_='BatteryProgressDlg' AND Control_='History' AND Action='$action'"
    $expectedCondition = if ($action -eq 'Show') { 'ShowDetails' } else { 'NOT ShowDetails' }
    if ($rule.StringData(1) -cne $expectedCondition) { throw "Invalid history condition for $action." }
}
foreach ($id in 'Expand','Collapse') {
    $toggle = Read-InstallerRows "SELECT Argument FROM ControlEvent WHERE Dialog_='BatteryProgressDlg' AND Control_='$id' AND Event='[ShowDetails]'"
    $argument = if ($id -eq 'Expand') { '1' } else { '{}' }
    if ($toggle.StringData(1) -ne $argument) { throw "Invalid details button $id." }
}
Write-Host 'Live MSI progress, embedded history handler and details buttons passed.'

# The installer must launch its own installed EXE from the successful Finish
# button, never from an execution sequence, a failure dialog or a quiet install.
$restart = Read-InstallerRows "SELECT Type, Source FROM CustomAction WHERE Action='RestartAfterUpgrade'"
$exe = Read-InstallerRows "SELECT FileName FROM File WHERE File='BatteryCheckExe'"
$triggers = @(Read-InstallerRows "SELECT Dialog_, Control_, Ordering, Condition FROM ControlEvent WHERE Event='DoAction' AND Argument='RestartAfterUpgrade'")
$finish = Read-InstallerRows "SELECT Ordering FROM ControlEvent WHERE Dialog_='ExitDialog' AND Control_='Finish' AND Event='EndDialog'"
$success = Read-InstallerRows "SELECT Sequence FROM InstallUISequence WHERE Action='ExitDialog'"
# MSI type 18 uses a File-table reference. 0xC0 runs it asynchronously without waiting.
if ($restart.IntegerData(1) -ne (18 -bor 0xC0) -or $restart.StringData(2) -cne 'BatteryCheckExe' -or
    $exe.StringData(1).Split('|')[-1] -cne 'BatteryCheck.exe' -or $success.IntegerData(1) -ne -1 -or
    $triggers.Count -ne 1 -or $triggers[0].StringData(1) -cne 'ExitDialog' -or
    $triggers[0].StringData(2) -cne 'Finish' -or $triggers[0].IntegerData(3) -ge $finish.IntegerData(1)) {
    throw 'Unexpected post-upgrade restart action or Finish button order.'
}
foreach ($table in 'InstallUISequence','InstallExecuteSequence') {
    if (Read-InstallerRows "SELECT Action FROM $table WHERE Action='RestartAfterUpgrade'") {
        throw "The app must not be launched directly by $table."
    }
}
$session = $installer.OpenPackage($Msi, 1)
try {
    $condition = $triggers[0].StringData(4)
    foreach ($case in @(
        @{ Name='new';     Upgrade='';    Installed='';  Remove='';    Expected=0 }
        @{ Name='upgrade'; Upgrade='old'; Installed='';  Remove='';    Expected=1 }
        @{ Name='repair';  Upgrade='old'; Installed='1'; Remove='';    Expected=0 }
        @{ Name='remove';  Upgrade='old'; Installed='';  Remove='ALL'; Expected=0 }
    )) {
        $session.Property('WIX_UPGRADE_DETECTED') = $case.Upgrade
        $session.Property('Installed') = $case.Installed
        $session.Property('REMOVE') = $case.Remove
        if ($session.EvaluateCondition($condition) -ne $case.Expected) {
            throw "Unexpected restart decision for $($case.Name)."
        }
    }
}
finally { [void][Runtime.InteropServices.Marshal]::FinalReleaseComObject($session) }
Write-Host 'Upgrade-only, non-blocking restart on successful Finish passed.'

foreach ($dir in 'INSTALLFOLDER','ProgramMenuFolder') {
    $entry = Read-InstallerRows "SELECT Target, Arguments FROM Shortcut WHERE Directory_='$dir' AND Arguments='/x [ProductCode]'"
    if (!$entry -or $entry.StringData(1) -ne '[System64Folder]msiexec.exe') { throw "Missing uninstall shortcut in $dir." }
}

# Only test MSI property assignment (type 51), its real conditions, and costing.
$defaults = Read-InstallerRows 'SELECT Action, Condition FROM InstallExecuteSequence ORDER BY Sequence'
$assignments = Read-InstallerRows 'SELECT Action, Type FROM CustomAction' |
    Where-Object { $_.IntegerData(2) -in 51,307 } | ForEach-Object { $_.StringData(1) }
function Test-SetupChoices([string]$Previous, [bool]$Menu, [bool]$Desktop, [string]$Run, [bool]$Owned) {
    $session = $installer.OpenPackage($Msi, 1)
    try {
        $folder = 'C:\Battery Check Test\'
        if ($Previous) {
            $session.Property('PREVIOUSFOLDER') = $folder
            $session.Property('PREVIOUSSHORTCUTS') = $Previous
        }
        if ($Run) { $session.Property('STARTUPCOMMAND') = $Run }
        foreach ($row in $defaults) {
            $action = $row.StringData(1)
            if ($action -in $assignments -and $session.EvaluateCondition($row.StringData(2)) -eq 1) {
                if ($session.DoAction($action) -ne 1) { throw "Cannot calculate $action." }
            }
        }
        foreach ($action in 'CostInitialize','FileCost','CostFinalize') {
            if ($session.DoAction($action) -ne 1) { throw "$action failed." }
        }
        if (($Previous -and $session.Property('INSTALLFOLDER') -ne $folder) -or
            $session.ComponentRequestState('InstallRegistration') -ne 3 -or
            ($session.ComponentRequestState('MenuShortcut') -eq 3) -ne $Menu -or
            ($session.ComponentRequestState('DesktopShortcut') -eq 3) -ne $Desktop -or
            ($session.Property('RegistrationKey') -eq 'Microsoft\Windows\CurrentVersion\Run') -ne $Owned) {
            throw "Unexpected setup choices for '$Previous' and '$Run'."
        }
    }
    finally { [void][Runtime.InteropServices.Marshal]::FinalReleaseComObject($session) }
}
Test-SetupChoices '' $true $false '' $false
Test-SetupChoices 'menu=1 desktop=1' $true $true '"C:\Battery Check Test\BatteryCheck.exe"' $true
Test-SetupChoices 'menu=1 desktop=' $true $false '"C:\Battery Check Test\BatteryCheck.exe" --other' $false
Test-SetupChoices 'menu= desktop=1' $false $true '"D:\BatteryCheck.exe"' $false
Test-SetupChoices 'menu= desktop=' $false $false '"C:\BATTERY CHECK TEST\BatteryCheck.exe"' $true
Write-Host 'Uninstaller, shortcut defaults, all four saved choices, custom path and startup ownership passed.'
