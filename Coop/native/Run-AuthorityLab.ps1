#requires -Version 7.2
param(
    [Parameter(Mandatory)][string]$Lab,
    [string[]]$IndependentFixtures,
    [switch]$PairWork,
    [switch]$PairTile,
    [string]$ReplicaSource
)

$ErrorActionPreference = 'Stop'
. "$PSScriptRoot/../../P0/scripts/Lab.ps1"
$Lab = (Resolve-Path -LiteralPath $Lab).Path
Assert-Lab $Lab
Assert-OniBuild
if (Get-Process OxygenNotIncluded -ErrorAction SilentlyContinue) { throw 'ONI is already running' }
if (!(Get-Process steam -ErrorAction SilentlyContinue)) { throw 'Steam must be running' }
if (!(Test-Path -LiteralPath "$Lab/runtime-native-guest/OxygenNotIncluded.exe")) { throw 'The existing paired lab runtime is required' }

$independent = $IndependentFixtures.Count -gt 0
$paired = $PairWork -or $PairTile
$replicas = ![string]::IsNullOrWhiteSpace($ReplicaSource)
if ($independent -and $IndependentFixtures.Count -ne 2) { throw 'Provide two independent test saves' }
if ($paired -and !$independent) { throw 'The paired work test requires two independent saves' }
if ($PairWork -and $PairTile) { throw 'Select only one paired test' }
if ($replicas -and (!$independent -or $paired)) { throw 'The replica test requires two independent saves' }
if ($independent) {
    $colonyIds = foreach ($path in $IndependentFixtures) {
        $resolved = (Resolve-Path -LiteralPath $path).Path
        if (![IO.Path]::GetFullPath($resolved).StartsWith("$Lab\", [StringComparison]::OrdinalIgnoreCase)) {
            throw 'Use independent fixture copies already inside the lab'
        }
        $reader = [IO.BinaryReader]::new([IO.File]::OpenRead($resolved))
        try {
            $build = $reader.ReadUInt32()
            $length = $reader.ReadInt32()
            if ($build -ne 766861 -or $reader.ReadUInt32() -ne 1 -or $length -le 0 -or $length -gt 1048576) {
                throw 'Unsupported fixture save header'
            }
            [void]$reader.ReadInt32()
            $gameInfo = [Text.Encoding]::UTF8.GetString($reader.ReadBytes($length)) | ConvertFrom-Json
            if ($gameInfo.dlcIds -notcontains 'EXPANSION1_ID') { throw 'Require Spaced Out fixtures' }
            [guid]$gameInfo.colonyGuid
        } finally { $reader.Dispose() }
    }
    if ([guid]::Empty -in $colonyIds -or $colonyIds[0] -eq $colonyIds[1]) { throw 'Require two distinct lab colonies' }
}
$mode = if ($replicas) { 'replicas' } elseif ($PairTile) { 'paired-tile' } elseif ($PairWork) { 'paired-work' } elseif ($independent) { 'independent' } else { 'paired-save' }
$run = "$Lab/authority-$mode-$(Get-Date -Format 'yyyyMMdd-HHmmss-fff')"
[void][IO.Directory]::CreateDirectory($run)
$compiler = "$env:WINDIR/Microsoft.NET/Framework64/v4.0.30319/csc.exe"
$refs = 'mscorlib','System','System.Core','netstandard','UnityEngine','UnityEngine.CoreModule','UnityEngine.UI','Assembly-CSharp',
    'Assembly-CSharp-firstpass','0Harmony' | ForEach-Object { "/reference:$managed/$_.dll" }
if ($paired) {
    $candidate = [IO.Path]::GetFullPath("$PSScriptRoot/../../build/native-coop/GalaxyNativePreview")
    if (!(Test-Path -LiteralPath "$candidate/GalaxyNativePreview.dll")) { throw 'Build the native Mod before the test' }
    $sources = @((Resolve-Path -LiteralPath "$PSScriptRoot/../tests/WorkLab.cs").Path)
    $harness = 'GalaxyWorkLab'
} else {
    $sources = (Resolve-Path -LiteralPath "$PSScriptRoot/../tests/AuthorityLab.cs","$PSScriptRoot/Session.cs",
        "$PSScriptRoot/WorldProtocol.cs","$PSScriptRoot/PlanetView.cs","$PSScriptRoot/../src/Wire.cs").Path
    $harness = 'GalaxyAuthorityLab'
}
if ($replicas) {
    $fork = (Resolve-Path -LiteralPath $ReplicaSource).Path
    $worldSource = Join-Path $fork 'src/MultiplayerMod/Multiplayer/World'
    $sources += (Resolve-Path -LiteralPath "$PSScriptRoot/../tests/PlanetReplicaLab.cs",
        "$worldSource/Correction/ExcavationJournal.cs","$worldSource/Replicas/PlanetAuthority.cs",
        "$worldSource/Replicas/PlanetSnapshot.cs","$worldSource/Replicas/PlanetReplicaStore.cs",
        "$worldSource/Replicas/PlanetTerrain.cs","$worldSource/Replicas/PlanetGridCapture.cs").Path
    $sdkRoot = (Resolve-Path -LiteralPath "$PSScriptRoot/../../build/cgm-tools/dotnet").Path
    $sdk = Get-ChildItem -LiteralPath "$sdkRoot/sdk" -Directory | Sort-Object { [version]$_.Name } | Select-Object -Last 1
    $env:DOTNET_CLI_TELEMETRY_OPTOUT = '1'
    $env:DOTNET_GENERATE_ASPNET_CERTIFICATE = 'false'
    & "$sdkRoot/dotnet.exe" "$($sdk.FullName)/Roslyn/bincore/csc.dll" /noconfig /nostdlib /nologo /target:library /warnaserror+ /define:PLANET_REPLICAS /langversion:12 /nullable:annotations "/out:$run/$harness.dll" @refs @sources
} else {
    & $compiler /noconfig /nostdlib /nologo /target:library /warnaserror+ "/out:$run/$harness.dll" @refs @sources
}
if ($LASTEXITCODE) { throw 'Authority harness compilation failed' }

$fixture = "$Lab/CGMCrew/OxygenNotIncluded/save_files/Shack/Shack.sav"
$profiles = if ($replicas) { 'ReplicaA','ReplicaB' } elseif ($paired) { 'PairA','PairB' } elseif ($independent) { 'VirtualA','VirtualB' } else { 'AuthorityA','AuthorityB' }
$mapMod = [IO.Path]::GetFullPath("$PSScriptRoot/../../build/CGM-local-mod/ClusterTraitGenerationManager_dev")
$session = [guid]::NewGuid()
$secret = [Convert]::ToBase64String([Security.Cryptography.RandomNumberGenerator]::GetBytes(32))
$inputs = [Collections.Generic.List[hashtable]]::new()
$processes = [Collections.Generic.List[Diagnostics.Process]]::new()

function Invoke-WorkProbe([string]$Root, [string]$Order, [string]$Expected, [int]$Timeout = 15) {
    $end = [DateTime]::UtcNow.AddSeconds($Timeout)
    $answer = ''
    do {
        $id = [guid]::NewGuid().ToString('N')
        $stage = "$Root/worklab-$id.stage"
        Set-Content -LiteralPath $stage -Value "$id $Order" -Encoding ascii
        for ($attempt = 0; ; $attempt++) {
            try {
                [IO.File]::Move($stage, "$Root/worklab.in", $true)
                break
            } catch {
                if ($attempt -ge 14) { throw }
                Start-Sleep -Milliseconds 25
            }
        }
        $responseDeadline = [DateTime]::UtcNow.AddSeconds(2)
        do {
            if (Test-Path -LiteralPath "$Root/worklab.out") {
                $line = Get-Content -LiteralPath "$Root/worklab.out" -Raw -ErrorAction SilentlyContinue
                if ($line -like "$id *") {
                    $answer = $line.Substring($id.Length + 1)
                    if ($answer.StartsWith('ERROR ')) { throw "$Order -> $answer" }
                    if ($answer -match $Expected) { return $answer }
                    break
                }
            }
            Start-Sleep -Milliseconds 100
        } while ([DateTime]::UtcNow -lt $responseDeadline)
    } while ([DateTime]::UtcNow -lt $end)
    throw "Timed out waiting for $Order from $Root ($answer)"
}

Invoke-ProtectedLab {
    try {
        for ($i = 0; $i -lt $profiles.Count; $i++) {
            $slot = $profiles[$i]
            $profile = "$Lab/$slot/OxygenNotIncluded"
            $runtime = if ($i -eq 0) { "$Lab/runtime" } else { "$Lab/runtime-native-guest" }
            $thisFixture = if ($independent) { (Resolve-Path -LiteralPath $IndependentFixtures[$i]).Path } else { $fixture }
            $save = "$profile/save_files/AuthorityLab/input.sav"
            $mod = "$profile/mods/Local/$harness"
            [void][IO.Directory]::CreateDirectory((Split-Path -Parent $save))
            [void][IO.Directory]::CreateDirectory($mod)
            Copy-Item -LiteralPath $thisFixture -Destination $save -Force
            $inputs.Add(@{ Path = $save; Hash = (Get-FileHash -LiteralPath $thisFixture).Hash })
            Copy-Item -LiteralPath "$run/$harness.dll" -Destination $mod -Force
            "title: $harness`nstaticID: GalaxyTogether.$harness" | Set-Content -LiteralPath "$mod/mod.yaml"
            "supportedContent: EXPANSION1_ID`nminimumSupportedBuild: 766861`nAPIVersion: 2`nversion: '1'" |
                Set-Content -LiteralPath "$mod/mod_info.yaml"
            $modConfig = @(
                @{ label = @{ distribution_platform = 0; id = $harness; title = $harness; version = 1 }
                    status = 1; enabled = $false; enabledForDlc = @('EXPANSION1_ID'); staticID = "GalaxyTogether.$harness" }
            )
            if ($paired) {
                $nativeMod = "$profile/mods/Local/GalaxyNativePreview"
                [void][IO.Directory]::CreateDirectory($nativeMod)
                foreach ($leaf in 'GalaxyNativePreview.dll','mod.yaml','mod_info.yaml') {
                    Copy-Item -LiteralPath "$candidate/$leaf" -Destination $nativeMod -Force
                }
                $role = if ($i -eq 0) { 'host' } else { 'guest' }
                $role,'127.0.0.1',$secret | Set-Content -LiteralPath "$nativeMod/native-room.txt" -Encoding ascii
                $role,$session,$colonyIds[$i],$colonyIds[1-$i],$inputs[$i].Hash |
                    Set-Content -LiteralPath "$nativeMod/native-pair.txt" -Encoding ascii
                $modConfig += @{ label = @{ distribution_platform = 0; id = 'GalaxyNativePreview'; title = 'Galaxy Together Native Preview'; version = 1 }
                    status = 1; enabled = $false; enabledForDlc = @('EXPANSION1_ID'); staticID = 'GalaxyTogether.NativePreview' }
            }
            if (!$independent) {
                $cgm = "$profile/mods/Local/CGM-MultiStart"
                if (!(Test-Path -LiteralPath $cgm)) { Copy-Item -LiteralPath $mapMod -Destination $cgm -Recurse }
                $modConfig += @{ label = @{ distribution_platform = 0; id = 'CGM-MultiStart'; title = 'CGM Multi Start (local)'; version = -900168851 }
                    status = 1; enabled = $false; enabledForDlc = @('EXPANSION1_ID'); staticID = 'ClusterTraitGenerationManager' }
            }
            @{ version = 1; mods = $modConfig; mod_load_in_progress = $false } | ConvertTo-Json -Depth 8 |
                Set-Content -LiteralPath "$profile/mods/mods.json"
            foreach ($name in 'authority.ready','authority.go','authority.result','authority.result.tmp','authority.release','worklab.in','worklab.out') {
                if (Test-Path -LiteralPath "$profile/$name") { Remove-Item -LiteralPath "$profile/$name" }
            }
            $logical = if ($i -eq 0) { 0 } else { 9 }
            $native = if ($independent) { 0 } else { $logical }
            $native,$logical,$mode,$session,$secret | Set-Content -LiteralPath "$profile/authority.lab" -Encoding ascii
            @"
strings:
  AutoResumeSaveFile: '$($save.Replace("'","''"))'
  SavesDefaultToCloud: Disabled
ints:
  DisableDataCollection: 1
floats: {}
"@ | Set-Content -LiteralPath "$profile/kplayerprefs.yaml"
            Set-LabRoot $Lab $slot
            '457140' | Set-Content -LiteralPath "$runtime/steam_appid.txt" -Encoding ascii
            $log = "$run/$slot.log"
            $arguments = @('-logFile', ('"' + $log + '"'), '-screen-fullscreen', '0', '-screen-width', '1280', '-screen-height', '800')
            $process = Start-Process -FilePath "$runtime/OxygenNotIncluded.exe" -WorkingDirectory $runtime -ArgumentList $arguments -PassThru
            $processes.Add($process)
            Write-Host "$slot PID $($process.Id) | $log"
        }
        if ($paired) {
            $a = "$Lab/PairA/OxygenNotIncluded"
            $b = "$Lab/PairB/OxygenNotIncluded"
            $steps = [Collections.Generic.List[string]]::new()
            $steps.Add("A " + (Invoke-WorkProbe $a 'pair-open 0' '^opened$' 90))
            $steps.Add("B " + (Invoke-WorkProbe $b 'pair-open 0' '^opened$' 90))
            $steps.Add("A " + (Invoke-WorkProbe $a 'pair-select 0' '^native row selected camera=0$' 35))
            $steps.Add("B " + (Invoke-WorkProbe $b 'pair-step 0' '^running$'))
            if ($PairTile) {
                $coords = Invoke-WorkProbe $b 'pair-tile-scout 0' '^\d+ \d+$'
                $steps.Add("B target $coords")
                $steps.Add("B " + (Invoke-WorkProbe $b 'pair-tile-supply 0' '^supplied'))
                $steps.Add("A materials " + (Invoke-WorkProbe $a 'pair-materials 0' '(?=.*\bSandStone\b)(?=.*\bSedimentaryRock\b)' 30))
                $steps.Add("B " + (Invoke-WorkProbe $b 'pause 0' '^paused$'))
                $steps.Add("A " + (Invoke-WorkProbe $a 'pause 0' '^paused$'))
                $before = Invoke-WorkProbe $a "inspect 0 $coords Tile" 'camera=0'
                $steps.Add("A local before $before")
                $steps.Add("A build " + (Invoke-WorkProbe $a "pair-tile 0 $coords Build SedimentaryRock" '^queued$'))
                $steps.Add("B " + (Invoke-WorkProbe $b "inspect 0 $coords Tile" '^Planned P9 SedimentaryRock'))
                $steps.Add("A " + (Invoke-WorkProbe $a 'pair-receipt 0' '^Owner accepted tile placement '))
                $steps.Add("A " + (Invoke-WorkProbe $a "pair-tile-state 0 $coords" '^view=5$'))
                $steps.Add("A cancel blueprint " + (Invoke-WorkProbe $a "pair-tile 0 $coords Cancel" '^queued$'))
                $steps.Add("A " + (Invoke-WorkProbe $a 'pair-receipt 0' '^Owner accepted blueprint cancellation '))
                $steps.Add("B " + (Invoke-WorkProbe $b "inspect 0 $coords Tile" '^Absent .*solid=False'))
                $steps.Add("A " + (Invoke-WorkProbe $a "pair-tile-state 0 $coords" '^view=1$'))
                $steps.Add("A rebuild " + (Invoke-WorkProbe $a "pair-tile 0 $coords Build SedimentaryRock" '^queued$'))
                $steps.Add("B " + (Invoke-WorkProbe $b "inspect 0 $coords Tile" '^Planned P9 SedimentaryRock'))
                $steps.Add("B " + (Invoke-WorkProbe $b 'pair-step 0' '^running$'))
                $steps.Add("B " + (Invoke-WorkProbe $b "inspect 0 $coords Tile" '^Built .*SedimentaryRock solid=True' 65))
                $steps.Add("A " + (Invoke-WorkProbe $a "pair-tile-state 0 $coords" '^view=6$'))
                $steps.Add("A " + (Invoke-WorkProbe $a 'pair-feedback 0' '^Tile built '))
                $steps.Add("B " + (Invoke-WorkProbe $b 'pause 0' '^paused$'))
                $steps.Add("A mark demolition " + (Invoke-WorkProbe $a "pair-tile 0 $coords Deconstruct" '^queued$'))
                $steps.Add("B " + (Invoke-WorkProbe $b "inspect 0 $coords Tile" '^Deconstruct P9 SedimentaryRock solid=True'))
                $steps.Add("A " + (Invoke-WorkProbe $a "pair-tile-state 0 $coords" '^view=7$'))
                $steps.Add("A cancel demolition " + (Invoke-WorkProbe $a "pair-tile 0 $coords Cancel" '^queued$'))
                $steps.Add("A " + (Invoke-WorkProbe $a 'pair-receipt 0' '^Owner accepted demolition cancellation '))
                $steps.Add("B " + (Invoke-WorkProbe $b "inspect 0 $coords Tile" '^Built .*SedimentaryRock solid=True'))
                $steps.Add("A " + (Invoke-WorkProbe $a "pair-tile-state 0 $coords" '^view=6$'))
                $steps.Add("A remark demolition " + (Invoke-WorkProbe $a "pair-tile 0 $coords Deconstruct" '^queued$'))
                $steps.Add("B " + (Invoke-WorkProbe $b "inspect 0 $coords Tile" '^Deconstruct P9 SedimentaryRock solid=True'))
                $steps.Add("B " + (Invoke-WorkProbe $b 'pair-step 0' '^running$'))
                $steps.Add("B " + (Invoke-WorkProbe $b "inspect 0 $coords Tile" '^Absent .*solid=False' 65))
                $steps.Add("A " + (Invoke-WorkProbe $a "pair-tile-state 0 $coords" '^view=1$'))
                $steps.Add("A " + (Invoke-WorkProbe $a 'pair-feedback 0' '^Tile absent '))
                $after = Invoke-WorkProbe $a "inspect 0 $coords Tile" 'camera=0'
                $steps.Add("A local after $after")
                if ($before -cne $after) { throw 'Sender changed its own physical cell' }
                $steps | Tee-Object -FilePath "$run/paired-tile.txt" | Write-Host
                return
            }
            $coords = Invoke-WorkProbe $b 'pair-scout 0' '^\d+ \d+$'
            $steps.Add("B target $coords")
            $steps.Add("B " + (Invoke-WorkProbe $b 'pause 0' '^paused$'))
            $steps.Add("A " + (Invoke-WorkProbe $a 'pause 0' '^paused$'))
            $before = Invoke-WorkProbe $a "inspect 0 $coords Dig" 'camera=0'
            $steps.Add("A local before $before")
            $steps.Add("A " + (Invoke-WorkProbe $a "pair-order 0 $coords" '^queued$'))
            $steps.Add("B " + (Invoke-WorkProbe $b "inspect 0 $coords Dig" '^Planned P9 ' 20))
            $steps.Add("A " + (Invoke-WorkProbe $a 'pair-feedback 0' '^(Owner accepted dig|Dig order marked) at W9 ' 10))
            $steps.Add("B " + (Invoke-WorkProbe $b 'pair-step 0' '^running$'))
            $steps.Add("B " + (Invoke-WorkProbe $b "inspect 0 $coords Dig" '^Absent .*solid=False' 65))
            $steps.Add("A " + (Invoke-WorkProbe $a 'pair-feedback 0' '^Terrain changed at W9 ' 20))
            $after = Invoke-WorkProbe $a "inspect 0 $coords Dig" 'camera=0'
            $steps.Add("A local after $after")
            if ($before -cne $after) { throw 'Sender changed its own physical cell' }
            $steps | Tee-Object -FilePath "$run/paired-work.txt" | Write-Host
            return
        }
        $deadline = [DateTime]::UtcNow.AddSeconds(150)
        $started = $false
        do {
            $roots = @($profiles | ForEach-Object { "$Lab/$_/OxygenNotIncluded" })
            if (!$started -and @($roots | Where-Object { Test-Path -LiteralPath "$_/authority.ready" }).Count -eq 2) {
                Write-Host 'Both game processes reached the starting barrier'
                foreach ($profile in $roots) { New-Item -ItemType File -Path "$profile/authority.go" | Out-Null }
                $started = $true
            }
            if (@($roots | Where-Object { Test-Path -LiteralPath "$_/authority.result" }).Count -eq 2) { break }
            if (@($processes | Where-Object { $_.HasExited }).Count -gt 0 -and !$started) { throw 'Authority client exited before the starting barrier' }
            Start-Sleep -Milliseconds 300
        } while ([DateTime]::UtcNow -lt $deadline)
        $isolated = $true
        for ($i = 0; $i -lt $profiles.Count; $i++) {
            $report = "$($roots[$i])/authority.result"
            if (!(Test-Path -LiteralPath $report)) { throw "Missing $($profiles[$i]) report in $run" }
            Copy-Item -LiteralPath $report -Destination "$run/$($profiles[$i]).txt"
            Get-Content -LiteralPath $report | ForEach-Object { Write-Host "$($profiles[$i]) $_" }
            if (Select-String -LiteralPath $report -Pattern '^ERROR ') { throw 'Authority harness failed; see report' }
            $isolated = $isolated -and (Select-String -LiteralPath $report -Pattern '^ownedAdvanced=True nonOwnedAdvanced=False$')
        }
        if (!$isolated) { throw "The samples do not demonstrate single-asteroid simulation: $run" }
        Write-Host 'Both owned asteroids advanced with zero measured changes in non-owned asteroids'
    } finally {
        if ($independent -and !$paired) {
            foreach ($slot in $profiles) {
                $profile = "$Lab/$slot/OxygenNotIncluded"
                if (Test-Path -LiteralPath $profile) { New-Item -ItemType File -Path "$profile/authority.release" -Force | Out-Null }
            }
        }
        foreach ($process in $processes) {
            if (!$process.WaitForExit(6000)) {
                [void]$process.CloseMainWindow()
                if (!$process.WaitForExit(4000)) { Stop-Process -Id $process.Id -Force }
            }
            $process.WaitForExit()
            Write-Host "PID $($process.Id) exit code $($process.ExitCode)"
        }
        foreach ($inputSave in $inputs) {
            if ((Get-FileHash -LiteralPath $inputSave.Path).Hash -ne $inputSave.Hash) { throw 'Test input altered' }
        }
    }
}
