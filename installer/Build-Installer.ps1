#requires -Version 7.0
[CmdletBinding()]
param(
    [ValidatePattern('^\d{1,3}\.\d{1,3}\.\d{1,5}$')]
    [string]$Version = '1.1.41',
    [ValidatePattern('^10\.0\.\d+$')]
    [string]$RuntimeVersion = '10.0.16'
)

$ErrorActionPreference = 'Stop'
if (-not $IsWindows) { throw 'Run on Windows x64 with the .NET 10 SDK.' }
$root = Split-Path -Parent $PSScriptRoot
$work = Join-Path $root ('obj\installer\' + [guid]::NewGuid().ToString('N'))
$payload = Join-Path $work 'app'
$manifest = Join-Path $work 'Payload.wxs'
$release = Join-Path $root 'dist'
$name = "BatteryCheck-$Version-win-x64.msi"
$packages = if ($env:NUGET_PACKAGES) { $env:NUGET_PACKAGES } else { Join-Path $HOME '.nuget\packages' }
$packages = [IO.Path]::GetFullPath($packages)

function Invoke-ReleaseDotnet {
    & dotnet @args
    if ($LASTEXITCODE -ne 0) { throw "dotnet $($args[0]) failed ($LASTEXITCODE)." }
}

# A per-user MSI needs HKCU key paths and removal entries for its directories.
# Use a stable ID for each relative directory even when the file set changes.
function Write-InstallDirectory([string]$Directory, [int]$Depth) {
    $relative = [IO.Path]::GetRelativePath($payload, $Directory)
    $hash = [Convert]::ToHexString([Security.Cryptography.SHA256]::HashData(
        [Text.Encoding]::UTF8.GetBytes("BatteryCheck/win-x64/" + $relative.ToLowerInvariant())))
    $id = 'D' + $hash.Substring(0,24)
    $guid = [guid]::ParseExact($hash.Substring(0,32), 'N')
    if ($Depth -gt 0) {
        $folderName = [Security.SecurityElement]::Escape([IO.Path]::GetFileName($Directory))
        $xml.Add("<Directory Id='$id' Name='$folderName'>")
    }
    $components.Add("<ComponentRef Id='Files_$id' />")
    $xml.Add("<Component Id='Files_$id' Guid='$guid'>")
    $xml.Add("<RegistryValue Root='HKCU' Key='Software\BatteryCheck\Components' Name='$id' Type='string' Value='[ProductVersion]' KeyPath='yes' />")
    $xml.Add("<RemoveFolder Id='Clean_$id' On='uninstall' />")
    foreach ($file in Get-ChildItem -LiteralPath $Directory -File -Force | Sort-Object Name) {
        $path = [Security.SecurityElement]::Escape([IO.Path]::GetRelativePath($payload, $file.FullName))
        if ($path -eq 'BatteryCheck.exe') {
            $xml.Add('<File Id="BatteryCheckExe" Source="$(var.Payload)\BatteryCheck.exe" />')
        }
        else {
            $xml.Add(('<File Source="$(var.Payload)\{0}" />' -f $path))
        }
    }
    $xml.Add('</Component>')
    foreach ($child in Get-ChildItem -LiteralPath $Directory -Directory | Sort-Object Name) {
        Write-InstallDirectory $child.FullName ($Depth + 1)
    }
    if ($Depth -gt 0) { $xml.Add('</Directory>') }
}

Push-Location $root
try {
    New-Item -ItemType Directory -Path $work,$release -Force | Out-Null
    & (Join-Path $PSScriptRoot 'Build-ProgressLog.ps1') -OutputDirectory $work
    $publishArgs = @('publish','BatteryCheck.Desktop/BatteryCheck.Desktop.csproj',
        '-c','Release','-r','win-x64','--self-contained','true','--artifacts-path',(Join-Path $work 'build'),
        '-o',$payload,"-p:Version=$Version","-p:BatteryCheckRuntimeVersion=$RuntimeVersion",
        '-p:DebugType=None','-p:DebugSymbols=false','-p:CopyOutputSymbolsToPublishDirectory=false',
        '-p:IncludeSourceRevisionInInformationalVersion=false','-p:UseSharedCompilation=false','-m:1')
    Invoke-ReleaseDotnet @publishArgs
    $frameworks = (Get-Content -Raw -LiteralPath (Join-Path $payload 'BatteryCheck.runtimeconfig.json') |
        ConvertFrom-Json).runtimeOptions.includedFrameworks
    foreach ($framework in 'Microsoft.NETCore.App','Microsoft.WindowsDesktop.App') {
        if (!($frameworks | Where-Object { $_.name -eq $framework -and $_.version -eq $RuntimeVersion })) {
            throw "Missing $framework $RuntimeVersion."
        }
    }
    $notices = Join-Path $payload 'Notices'
    New-Item -ItemType Directory -Path $notices | Out-Null
    $core = Join-Path $packages "microsoft.netcore.app.runtime.win-x64\$RuntimeVersion"
    $desktop = Join-Path $packages "microsoft.windowsdesktop.app.runtime.win-x64\$RuntimeVersion"
    Copy-Item -LiteralPath (Join-Path $core 'LICENSE.TXT') -Destination (Join-Path $notices 'NET-LICENSE.txt')
    Copy-Item -LiteralPath (Join-Path $core 'THIRD-PARTY-NOTICES.TXT') -Destination $notices
    Copy-Item -LiteralPath (Join-Path $desktop 'LICENSE') -Destination (Join-Path $notices 'Desktop-LICENSE.txt')

    $xml = [Collections.Generic.List[string]]::new()
    $components = [Collections.Generic.List[string]]::new()
    $xml.Add('<Wix xmlns="http://wixtoolset.org/schemas/v4/wxs"><Fragment><DirectoryRef Id="INSTALLFOLDER">')
    Write-InstallDirectory $payload 0
    $xml.Add('</DirectoryRef><ComponentGroup Id="PayloadFiles">')
    $xml.AddRange($components)
    $xml.Add('</ComponentGroup></Fragment></Wix>')
    [IO.File]::WriteAllLines($manifest, $xml)

    $buildArgs = @('build','installer/BatteryCheck.wixproj','-c','Release','-m:1',
        "-p:ReleaseVersion=$Version","-p:Payload=$payload","-p:PayloadManifest=$manifest",
        "-p:ProgressLog=$(Join-Path $work 'ProgressLog.dll')",
        "-p:IntermediateOutputPath=$(Join-Path $work 'wix-obj')/",
        "-p:OutputPath=$(Join-Path $work 'msi')")
    Invoke-ReleaseDotnet @buildArgs
    $msi = Join-Path $release $name
    Copy-Item -LiteralPath (Join-Path $work "msi\$name") -Destination $msi
    $digest = (Get-FileHash -LiteralPath $msi -Algorithm SHA256).Hash.ToLowerInvariant()
    Set-Content -LiteralPath "$msi.sha256" -Value "$digest  $name" -Encoding ascii
    Write-Host "Payload $payload"
    Write-Host "MSI $msi"
    Write-Host "SHA256 $digest"
}
finally { Pop-Location }
