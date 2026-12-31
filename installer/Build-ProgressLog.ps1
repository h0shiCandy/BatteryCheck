#requires -Version 7.0
[CmdletBinding()]
param([Parameter(Mandatory)][string]$OutputDirectory)

$ErrorActionPreference = 'Stop'
$vswhere = Join-Path ([Environment]::GetFolderPath('ProgramFilesX86')) 'Microsoft Visual Studio\Installer\vswhere.exe'
$installation = & $vswhere -latest -products '*' -requires Microsoft.VisualStudio.Component.VC.Tools.x86.x64 -property installationPath
if (!$installation) { throw 'Install the Visual Studio C++ x64 build tools and a Windows SDK.' }

# Import the MSVC environment for this build only. Link the static runtime so the
# installer can show progress before any runtime has been installed.
$devCmd = Join-Path $installation 'Common7\Tools\VsDevCmd.bat'
$environment = & $env:ComSpec /d /c ('call "{0}" -no_logo -arch=x64 -host_arch=x64 >nul && set' -f $devCmd)
if ($LASTEXITCODE) { throw 'Cannot initialize the Visual C++ x64 build tools.' }
$previous = @{}
Push-Location -LiteralPath $OutputDirectory
try {
    foreach ($entry in $environment) {
        $name, $value = $entry -split '=', 2
        if ($name -in 'Path','Include','Lib','LibPath') {
            $previous[$name] = [Environment]::GetEnvironmentVariable($name)
            [Environment]::SetEnvironmentVariable($name, $value)
        }
    }
    & cl.exe /nologo /LD /MT /O2 /W4 /WX /utf-8 /guard:cf /DUNICODE /D_UNICODE (Join-Path $PSScriptRoot 'ProgressLog.cpp') user32.lib msi.lib /link /OUT:ProgressLog.dll /guard:cf
    if ($LASTEXITCODE) { throw 'ProgressLog.dll compilation failed.' }
}
finally {
    foreach ($name in $previous.Keys) { [Environment]::SetEnvironmentVariable($name, $previous[$name]) }
    Pop-Location
}
