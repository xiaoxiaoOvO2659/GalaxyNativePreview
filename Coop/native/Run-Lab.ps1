#requires -Version 7.2
param([Parameter(Mandatory)][string]$Lab, [switch]$Resume, [switch]$VerifyWork, [switch]$GuestWithoutMapMod)

$nativeSource = $PSScriptRoot
. "$nativeSource/../../P0/scripts/Lab.ps1"
$Lab = (Resolve-Path -LiteralPath $Lab).Path
Assert-Lab $Lab
Assert-OniBuild
if (Get-Process OxygenNotIncluded -ErrorAction SilentlyContinue) { throw 'ONI is already running' }
if (!(Get-Process steam -ErrorAction SilentlyContinue)) { throw 'Steam must be running' }

$fixture = "$Lab/CGMCrew/OxygenNotIncluded/save_files/Shack/Shack.sav"
$candidate = [IO.Path]::GetFullPath("$nativeSource/../../build/native-coop/GalaxyNativePreview")
$mapMod = [IO.Path]::GetFullPath("$nativeSource/../../build/CGM-local-mod/ClusterTraitGenerationManager_dev")
$candidateHash = (Get-FileHash -LiteralPath "$candidate/GalaxyNativePreview.dll").Hash
$fixtureHash = (Get-FileHash -LiteralPath $fixture).Hash
$suite = Join-Path (Split-Path $candidate -Parent) 'GalaxyWorkLab'
if ($VerifyWork) {
    [void][IO.Directory]::CreateDirectory($suite)
    $compiler = "$env:WINDIR/Microsoft.NET/Framework64/v4.0.30319/csc.exe"
    $refs = 'mscorlib','System','System.Core','netstandard','UnityEngine','UnityEngine.CoreModule','UnityEngine.UI','Assembly-CSharp',
        'Assembly-CSharp-firstpass','0Harmony' | ForEach-Object { "/reference:$managed/$_.dll" }
    $harness = (Resolve-Path -LiteralPath "$nativeSource/../tests/WorkLab.cs").Path
    & $compiler /noconfig /nostdlib /nologo /target:library /warnaserror+ "/out:$suite/GalaxyWorkLab.dll" @refs $harness
    if ($LASTEXITCODE) { throw 'Work lab compile failed' }
    "title: Galaxy Work Lab`nstaticID: GalaxyTogether.WorkLab" | Set-Content -LiteralPath "$suite/mod.yaml" -Encoding utf8
    "supportedContent: EXPANSION1_ID`nminimumSupportedBuild: 766861`nAPIVersion: 2`nversion: '1'" |
        Set-Content -LiteralPath "$suite/mod_info.yaml" -Encoding utf8
}

Invoke-ProtectedLab {
    if (!$Resume) {
        $key = [Convert]::ToBase64String([Security.Cryptography.RandomNumberGenerator]::GetBytes(32))
        foreach ($slot in 'LiveHost','LiveGuest') {
            if (Test-Path -LiteralPath "$Lab/$slot") { throw "Test profile already exists: $slot" }
        }
        if (!(Test-Path -LiteralPath "$Lab/runtime-native-guest")) {
            Copy-Item -LiteralPath "$Lab/runtime" -Destination "$Lab/runtime-native-guest" -Recurse
        }
    }

    $processes = @()
    try {
        foreach ($slot in 'LiveHost','LiveGuest') {
            $guest = $slot -eq 'LiveGuest'
            $runtime = if ($guest) { "$Lab/runtime-native-guest" } else { "$Lab/runtime" }
            $profile = "$Lab/$slot/OxygenNotIncluded"
            $inputSave = "$profile/save_files/GalaxyTest/GalaxyTest.sav"
            $mod = "$profile/mods/Local/GalaxyNativePreview"
            if (!$Resume) {
                [void][IO.Directory]::CreateDirectory((Split-Path -Parent $mod))
                Copy-Item -LiteralPath $candidate -Destination $mod -Recurse
                Copy-Item -LiteralPath $mapMod -Destination "$profile/mods/Local/CGM-MultiStart" -Recurse
                if (!$guest) {
                    [void][IO.Directory]::CreateDirectory((Split-Path -Parent $inputSave))
                    Copy-Item -LiteralPath $fixture -Destination $inputSave
                }
                $role = if ($guest) { 'guest' } else { 'host' }
                $role,'127.0.0.1',$key | Set-Content -LiteralPath "$mod/native-room.txt" -Encoding ascii
                '{"version":1,"mods":[{"label":{"distribution_platform":0,"id":"GalaxyNativePreview","title":"Galaxy Together Native Preview","version":2144063073},"status":1,"enabled":false,"enabledForDlc":["EXPANSION1_ID"],"staticID":"GalaxyTogether.NativePreview"},{"label":{"distribution_platform":0,"id":"CGM-MultiStart","title":"CGM Multi Start (local)","version":-900168851},"status":1,"enabled":false,"enabledForDlc":["EXPANSION1_ID"],"staticID":"ClusterTraitGenerationManager"}],"mod_load_in_progress":false}' |
                    Set-Content -LiteralPath "$profile/mods/mods.json" -Encoding utf8
            }
            if ((Get-FileHash -LiteralPath "$mod/GalaxyNativePreview.dll").Hash -cne $candidateHash) {
                Copy-Item -LiteralPath "$candidate/GalaxyNativePreview.dll","$candidate/mod_info.yaml" -Destination $mod -Force
            }
            if ($VerifyWork -or $GuestWithoutMapMod) {
                $modConfigPath = "$profile/mods/mods.json"
                $modConfig = Get-Content -LiteralPath $modConfigPath -Raw | ConvertFrom-Json
                if ($guest -and $GuestWithoutMapMod) {
                    $map = $modConfig.mods | Where-Object {$_.label.id -eq 'CGM-MultiStart'}
                    $map.enabledForDlc = @()
                }
                if ($VerifyWork) {
                    $labMod = "$profile/mods/Local/GalaxyWorkLab"
                    [void][IO.Directory]::CreateDirectory($labMod)
                    Get-ChildItem -LiteralPath $suite -File | Copy-Item -Destination $labMod -Force
                    if (!($modConfig.mods | Where-Object {$_.label.id -eq 'GalaxyWorkLab'})) {
                        $modConfig.mods += [pscustomobject]@{
                            label = @{distribution_platform=0;id='GalaxyWorkLab';title='Galaxy Work Lab';version=1}
                            status=1;enabled=$false;enabledForDlc=@('EXPANSION1_ID');staticID='GalaxyTogether.WorkLab'
                        }
                    }
                    foreach ($entry in ($modConfig.mods | Where-Object {$_.label.id -in 'GalaxyNativePreview','GalaxyWorkLab'})) {
                        $entry.enabledForDlc = @('EXPANSION1_ID')
                        $entry.status = 1
                    }
                    foreach ($signal in 'worklab.connect','worklab.in','worklab.out') {
                        $path = Join-Path $profile $signal
                        if (Test-Path -LiteralPath $path) { Remove-Item -LiteralPath $path }
                    }
                }
                $modConfig | ConvertTo-Json -Depth 8 | Set-Content -LiteralPath $modConfigPath -Encoding utf8
            }
            if (!$guest -and (Get-FileHash -LiteralPath $inputSave).Hash -cne $fixtureHash) { throw 'Host fixture differs' }
            if ($guest -and (Test-Path -LiteralPath $inputSave)) { throw 'Guest has a prepositioned save' }
            $resumeSetting = if ($guest) { '' } else { "  AutoResumeSaveFile: '$($inputSave.Replace("'","''"))'" }
            @"
strings:
$resumeSetting
  SavesDefaultToCloud: Disabled
ints:
  DisableDataCollection: 1
floats: {}
"@ | Set-Content -LiteralPath "$profile/kplayerprefs.yaml" -Encoding utf8
            Set-LabRoot $Lab $slot
            '457140' | Set-Content -LiteralPath "$runtime/steam_appid.txt" -Encoding ascii

            $log = "$Lab/$slot-$(Get-Date -Format 'yyyyMMdd-HHmmss').log"
            $arguments = @('-logFile', ('"' + $log + '"'), '-screen-fullscreen', '0', '-screen-width', '1280', '-screen-height', '800')
            $process = Start-Process -FilePath "$runtime/OxygenNotIncluded.exe" -WorkingDirectory $runtime -ArgumentList $arguments -PassThru
            $processes += $process
            Write-Host "$slot PID $($process.Id) | $log"
        }
        foreach ($process in $processes) {
            $process.WaitForExit()
            Write-Host "PID $($process.Id) exit code $($process.ExitCode)"
        }
    } finally {
        foreach ($slot in 'LiveHost','LiveGuest') {
            $inputSave = "$Lab/$slot/OxygenNotIncluded/save_files/GalaxyTest/GalaxyTest.sav"
            if ((Test-Path -LiteralPath $inputSave) -and (Get-FileHash -LiteralPath $inputSave).Hash -cne $fixtureHash) {
                throw "The paired test input changed: $slot"
            }
        }
    }
}
