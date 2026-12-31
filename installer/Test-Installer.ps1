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

Add-Type -AssemblyName System.Windows.Forms
$text = [Windows.Forms.RichTextBox]::new()
try {
    $control = Read-InstallerRows "SELECT Text FROM Control WHERE Dialog_='SetupOptionsDlg' AND Control='Files'"
    $text.Rtf = $control.StringData(1)
    $actual = @($text.Lines | Where-Object Length -GT 0 | ForEach-Object { $_.Trim() })
}
finally { $text.Dispose() }
$expected = @(Get-ChildItem -LiteralPath $Payload -File -Recurse -Force | ForEach-Object {
    $_.Length.ToString('N0', [Globalization.CultureInfo]::InvariantCulture) + [char]9 + [IO.Path]::GetRelativePath($Payload, $_.FullName)
})
if ($expected.Count -ne @(Read-InstallerRows 'SELECT File FROM File').Count -or
    (Compare-Object $expected $actual -CaseSensitive)) { throw 'The file list differs from the published files.' }
Write-Host "Both bitmaps and $($expected.Count) displayed file paths and sizes passed."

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
