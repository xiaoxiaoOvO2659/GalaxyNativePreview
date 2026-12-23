#requires -Version 7.2
param([Parameter(Mandatory)][string]$Lab)

$nativeSource = $PSScriptRoot
. "$nativeSource/../../P0/scripts/Lab.ps1"
$Lab = (Resolve-Path -LiteralPath $Lab).Path
Assert-Lab $Lab
Assert-OniBuild
if (Get-Process OxygenNotIncluded -ErrorAction SilentlyContinue) { throw 'ONI is already running' }
if (!(Get-Process steam -ErrorAction SilentlyContinue)) { throw 'Steam must be running' }

$runtime = "$Lab/runtime"
$profile = "$Lab/SteamPreview/OxygenNotIncluded"
$candidate = [IO.Path]::GetFullPath("$nativeSource/../../build/native-coop/GalaxyNativePreview")
$modFolder = "$profile/mods/Local/GalaxyNativePreview"
$log = "$Lab/SteamPreview-$(Get-Date -Format 'yyyyMMdd-HHmmss').log"
$binary = 'GalaxyNativePreview.dll'

Invoke-ProtectedLab {
    if (!(Test-Path -LiteralPath $modFolder)) {
        [void][IO.Directory]::CreateDirectory((Split-Path -Parent $modFolder))
        Copy-Item -LiteralPath $candidate -Destination $modFolder -Recurse
        '{"version":1,"mods":[{"label":{"distribution_platform":0,"id":"GalaxyNativePreview","title":"Galaxy Together Native Preview","version":2144063073},"status":1,"enabled":false,"enabledForDlc":["EXPANSION1_ID"],"staticID":"GalaxyTogether.NativePreview"}],"mod_load_in_progress":false}' |
            Set-Content -LiteralPath "$profile/mods/mods.json" -Encoding utf8
        @'
strings:
  SavesDefaultToCloud: Disabled
ints:
  DisableDataCollection: 1
floats: {}
'@ | Set-Content -LiteralPath "$profile/kplayerprefs.yaml" -Encoding utf8
    }
    if ((Get-FileHash -LiteralPath "$candidate/$binary").Hash -cne (Get-FileHash -LiteralPath "$modFolder/$binary").Hash) {
        Copy-Item -LiteralPath "$candidate/$binary","$candidate/mod_info.yaml" -Destination $modFolder -Force
    }
    Set-LabRoot $Lab 'SteamPreview'
    '457140' | Set-Content -LiteralPath "$runtime/steam_appid.txt" -Encoding ascii
    $arguments = @('-logFile', ('"' + $log + '"'), '-screen-fullscreen', '0', '-screen-width', '1280', '-screen-height', '800')
    $process = Start-Process -FilePath "$runtime/OxygenNotIncluded.exe" -WorkingDirectory $runtime -ArgumentList $arguments -PassThru
    Write-Host "Steam preview PID $($process.Id) | $log"
    $process.WaitForExit()
    Write-Host "Steam preview exit code $($process.ExitCode)"
}
