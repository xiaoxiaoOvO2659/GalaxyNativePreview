#requires -Version 7.2
param([Parameter(Mandatory)][string]$Lab, [Parameter(Mandatory)][string]$ReplicaSource)

$ErrorActionPreference = 'Stop'
. "$PSScriptRoot/../../P0/scripts/Lab.ps1"
$Lab = (Resolve-Path -LiteralPath $Lab).Path
Assert-Lab $Lab
Assert-OniBuild
if (Get-Process OxygenNotIncluded -ErrorAction SilentlyContinue) { throw 'ONI is already running' }
if (!(Get-Process steam -ErrorAction SilentlyContinue)) { throw 'Steam must be running' }

$fork = (Resolve-Path -LiteralPath $ReplicaSource).Path
$source = Join-Path $fork 'src/MultiplayerMod'
$world = "$source/Multiplayer/World"
$fixture = (Resolve-Path -LiteralPath "$Lab/CGMCrew/OxygenNotIncluded/save_files/Shack/Shack.sav").Path
$fixtureHash = (Get-FileHash -LiteralPath $fixture).Hash
$runtime = "$Lab/runtime"
$run = "$Lab/planet-save-merge-$(Get-Date -Format 'yyyyMMdd-HHmmss-fff')"
[void][IO.Directory]::CreateDirectory($run)
$session = [guid]::NewGuid()
$expires = [DateTime]::UtcNow.AddMinutes(10).Ticks
$cgm = [IO.Path]::GetFullPath("$PSScriptRoot/../../build/CGM-local-mod/ClusterTraitGenerationManager_dev")
$reader = [IO.BinaryReader]::new([IO.File]::OpenRead($fixture))
try {
    $build = $reader.ReadUInt32()
    $length = $reader.ReadInt32()
    if ($build -ne 766861 -or $reader.ReadUInt32() -ne 1 -or $length -le 0 -or $length -gt 1048576) {
        throw 'Unsupported fixture save header'
    }
    [void]$reader.ReadInt32()
    $info = [Text.Encoding]::UTF8.GetString($reader.ReadBytes($length)) | ConvertFrom-Json
    if ($info.dlcIds -notcontains 'EXPANSION1_ID') { throw 'The fixture must be Spaced Out' }
    $colony = [guid]$info.colonyGuid
} finally { $reader.Dispose() }

$sdkRoot = (Resolve-Path -LiteralPath "$PSScriptRoot/../../build/cgm-tools/dotnet").Path
$sdk = Get-ChildItem -LiteralPath "$sdkRoot/sdk" -Directory | Sort-Object { [version]$_.Name } | Select-Object -Last 1
$env:DOTNET_CLI_TELEMETRY_OPTOUT = '1'
$env:DOTNET_GENERATE_ASPNET_CERTIFICATE = 'false'
$refs = 'mscorlib','System','System.Core','netstandard','UnityEngine','UnityEngine.CoreModule',
    'Assembly-CSharp','Assembly-CSharp-firstpass','0Harmony' | ForEach-Object { "/reference:$managed/$_.dll" }
$sources = (Resolve-Path -LiteralPath "$PSScriptRoot/../tests/PlanetSaveMergeLab.cs",
    "$world/Correction/ExcavationJournal.cs","$world/Replicas/PlanetAuthority.cs","$world/Replicas/PlanetSnapshot.cs",
    "$world/Replicas/PlanetReplicaStore.cs","$world/Replicas/PlanetTerrain.cs","$world/Replicas/PlanetGridCapture.cs",
    "$world/Replicas/PlanetTerrainMerge.cs").Path
& "$sdkRoot/dotnet.exe" "$($sdk.FullName)/Roslyn/bincore/csc.dll" /noconfig /nostdlib /nologo /target:library /warnaserror+ /langversion:12 /nullable:annotations "/out:$run/GalaxyPlanetSaveLab.dll" @refs @sources
if ($LASTEXITCODE) { throw 'Planet save test compilation failed' }

Invoke-ProtectedLab {
    try {
        foreach ($phase in @(
            @{ Slot = 'PlanetSaveOwner'; Role = 'owner' },
            @{ Slot = 'PlanetSaveMerge'; Role = 'merge' },
            @{ Slot = 'PlanetSaveReplay'; Role = 'replay' }
        )) {
            $slot = $phase.Slot
            $role = $phase.Role
            $profile = "$Lab/$slot/OxygenNotIncluded"
            $mod = "$profile/mods/Local/GalaxyPlanetSaveLab"
            $sourceSave = if ($role -eq 'replay') { "$run/merged.sav" } else { $fixture }
            $inputSave = "$profile/save_files/PlanetSaveLab/input.sav"
            [void][IO.Directory]::CreateDirectory((Split-Path -Parent $inputSave))
            [void][IO.Directory]::CreateDirectory($mod)
            Copy-Item -LiteralPath $sourceSave -Destination $inputSave -Force
            $stagedHash = (Get-FileHash -LiteralPath $inputSave).Hash
            $fingerprint = [Convert]::ToBase64String([Convert]::FromHexString($stagedHash))
            if ($role -eq 'replay') {
                $previous = Get-Content -LiteralPath "$run/merge.txt" | Where-Object { $_ -match '^mergedSha256=' }
                if ($previous -cne "mergedSha256=$fingerprint") { throw 'The saved candidate changed before recovery' }
            }
            Copy-Item -LiteralPath "$run/GalaxyPlanetSaveLab.dll" -Destination $mod -Force
            if (!(Test-Path -LiteralPath "$profile/mods/Local/CGM-MultiStart")) {
                Copy-Item -LiteralPath $cgm -Destination "$profile/mods/Local/CGM-MultiStart" -Recurse
            }
            @('title: Galaxy Planet Save Lab','staticID: GalaxyTogether.PlanetSaveLab') | Set-Content -LiteralPath "$mod/mod.yaml"
            @('supportedContent: EXPANSION1_ID','minimumSupportedBuild: 766861','APIVersion: 2',"version: '1'") |
                Set-Content -LiteralPath "$mod/mod_info.yaml"
            $modConfig = @(
                @{ label = @{ distribution_platform = 0; id = 'GalaxyPlanetSaveLab'; title = 'Galaxy Planet Save Lab'; version = 1 }
                    status = 1; enabled = $false; enabledForDlc = @('EXPANSION1_ID'); staticID = 'GalaxyTogether.PlanetSaveLab' }
                @{ label = @{ distribution_platform = 0; id = 'CGM-MultiStart'; title = 'CGM Multi Start (local)'; version = -900168851 }
                    status = 1; enabled = $false; enabledForDlc = @('EXPANSION1_ID'); staticID = 'ClusterTraitGenerationManager' }
            )
            @{ version = 1; mods = $modConfig; mod_load_in_progress = $false } | ConvertTo-Json -Depth 8 |
                Set-Content -LiteralPath "$profile/mods/mods.json"
            $role,$run,$session,$colony,$expires,$fingerprint,$inputSave |
                Set-Content -LiteralPath "$profile/planet-save.lab" -Encoding utf8
            @"
strings:
  AutoResumeSaveFile: '$($inputSave.Replace("'","''"))'
  SavesDefaultToCloud: Disabled
ints:
  DisableDataCollection: 1
floats: {}
"@ | Set-Content -LiteralPath "$profile/kplayerprefs.yaml"
            Set-LabRoot $Lab $slot
            '457140' | Set-Content -LiteralPath "$runtime/steam_appid.txt" -Encoding ascii
            $log = "$run/$role.log"
            $arguments = @('-logFile', ('"' + $log + '"'), '-screen-fullscreen', '0', '-screen-width', '1280', '-screen-height', '800')
            $process = Start-Process -FilePath "$runtime/OxygenNotIncluded.exe" -WorkingDirectory $runtime -ArgumentList $arguments -PassThru
            Write-Host "$role PID $($process.Id) | $log"
            if (!$process.WaitForExit(100000)) {
                if (!$process.CloseMainWindow() -or !$process.WaitForExit(7000)) { Stop-Process -Id $process.Id -Force }
                throw "The $role phase timed out"
            }
            Write-Host "$role exit code $($process.ExitCode)"
            $report = "$run/$role.txt"
            if (!(Test-Path -LiteralPath $report)) { throw "Missing $role result in $run" }
            Get-Content -LiteralPath $report | Write-Host
            if (Select-String -LiteralPath $report -Pattern '^ERROR ') { throw "$role phase failed in $run" }
            if ((Get-FileHash -LiteralPath $inputSave).Hash -ne $stagedHash) { throw "$role opened archive was modified" }
        }
    } finally {
        if ((Get-FileHash -LiteralPath $fixture).Hash -ne $fixtureHash) { throw 'Source fixture changed' }
    }
}
