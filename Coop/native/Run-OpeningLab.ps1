#requires -Version 7.2
param([Parameter(Mandatory)][string]$Lab, [string]$TransplantSeed, [string]$SplitRun, [switch]$NoRemoteCrew, [switch]$ExcludeRemoteRegion, [switch]$QuietLab, [switch]$FreightLab, [switch]$NaturalLab, [switch]$CrewLab, [switch]$FleetLab, [switch]$HostFleetLab, [switch]$DockLab, [switch]$DockResumeLab, [switch]$SubscriptionLab, [switch]$CrowdedLoad,[switch]$LoadLab, [ValidateRange(1,8)][int]$LoadRows=8, [string]$SoakResume, [switch]$SoakLab, [switch]$GuardLab, [switch]$AuditLab, [switch]$BoardingLab, [switch]$BoardResumeLab, [switch]$CabinLab, [switch]$SurvivalLab, [switch]$RocketLab, [switch]$MultiLab, [switch]$HostTearLab, [switch]$TearLab, [ValidateSet('rocket','cargo','lostack','verify')][string]$FaultPhase, [string]$FaultRun, [string]$DuplexSeed, [ValidateSet('race','duplex')][string]$ConcurrentLab, [ValidateSet('geo','minnow')][string]$StoryLab, [ValidateSet('destroy','land','home','primary','extra')][string]$ImpactorLab, [ValidateSet('control','panel','split','refs','special','escape','packed','rescue','vault','rollback','move','cold','bionic','bail','biopod','cargo','return-cut','return-resume','orbit-cut','orbit-resume','orbit-check','vessel-resume','authority-check','authority','outpost','ground','vessel','chat','movies','cinema','unload','quay','haul','kiln','kiln-check','workshop','owners','parity','mixed','redeploy','stranded','boundary','tanks','devices','cargo-flight','cargo-cut','cargo-resume','cargo-check','cargo-open','boundary-check','vessel-resume','authority-check','unload','kiln-check','workshop-check','ship-check')][string]$TrialLab, [string]$TrialSeed, [switch]$CampaignLab, [switch]$EventRaceLab, [switch]$LateCallback, [string]$EventSeed, [switch]$StormClockLab, [switch]$MeteorDefenseLab, [switch]$MeteorRecoveryLab, [switch]$MeteorLab, [switch]$ArtifactLab, [switch]$MiningFlowLab, [switch]$MiningLab, [switch]$ChartLab, [switch]$ResearchLab, [switch]$RadioLab, [string]$RadioSeed, [switch]$TransitLab, [switch]$ShipmentLab, [switch]$LocalTransitLab, [switch]$RecoveryLab, [string]$ColdRun,[ValidateSet('base','partial','water')][string]$CommonDlc,[ValidateSet('steam','tcp','rejoin')][string]$RoomCycles)

$ErrorActionPreference = 'Stop'
. "$PSScriptRoot/../../P0/scripts/Lab.ps1"
$Lab = (Resolve-Path -LiteralPath $Lab).Path
Assert-Lab $Lab
Assert-OniBuild
foreach($other in @(Get-Process OxygenNotIncluded -ErrorAction SilentlyContinue)){
    # Only allow an unrelated, independently rooted test runtime with a verifiable save path.
    if((!$CrowdedLoad -and !$CommonDlc -and $TrialLab -notin 'bionic','biopod','bail','cargo','return-cut','return-resume','orbit-cut','orbit-resume','orbit-check','vessel-resume','authority-check','authority','outpost','ground','vessel','chat','movies','cinema','unload','quay','haul','kiln','kiln-check','workshop','owners','parity','mixed','redeploy','stranded','boundary','tanks','devices','cargo-flight','cargo-cut','cargo-resume','cargo-check','cargo-open','boundary-check','workshop-check','ship-check') -or !$other.Path){throw 'ONI is already running'}
    $otherRoot=Split-Path (Split-Path $other.Path)
    if($otherRoot -eq $Lab -or (Split-Path $otherRoot -Leaf) -notmatch '^OGT-P0-[a-f0-9]{32}$'){throw 'ONI is already running'}
    Assert-LabLocation $otherRoot
    $line=(Get-CimInstance Win32_Process -Filter "ProcessId=$($other.Id)").CommandLine
    if($line -notmatch '-logFile\s+"([^"]+)"'){throw 'ONI is already running'}
    $log=[IO.Path]::GetFullPath($Matches[1])
    if(!$log.StartsWith("$otherRoot\",[StringComparison]::OrdinalIgnoreCase) -or
        !(Select-String -LiteralPath $log -SimpleMatch "Save path: $otherRoot\" -Quiet)){throw 'ONI is already running'}
}
if (!(Get-Process steam -ErrorAction SilentlyContinue)) { throw 'Steam must be running' }

$candidate = (Resolve-Path -LiteralPath "$PSScriptRoot/../../build/native-coop/GalaxyNativePreview").Path
if($CommonDlc -and $TrialLab -ne 'split'){throw 'DLC fixtures require a fresh split opening'}
if($env:GALAXY_PARTY_LAB -eq '1'){
    if($TrialLab -ne 'authority'){throw 'Four-seat fixture uses a paired input'}
    $candidate=(Resolve-Path "$PSScriptRoot/../../build/party-lab/GalaxyNativePreview").Path
}
$roles = @('host','guest')
if($env:GALAXY_DOOR_LAB){
    $doorMode=@{pair='authority';replay='authority-check';reload='authority-check'}
    if($env:GALAXY_DOOR_LAB -cnotin $doorMode.Keys -or $TrialLab -ne $doorMode[$env:GALAXY_DOOR_LAB]){throw 'Invalid door fixture mode'}
    if($env:GALAXY_DOOR_LAB -eq 'replay'){$roles=@('host')}
}
if($RoomCycles){
    if($TrialLab -ne 'split'){throw 'Use fresh split profiles for room testing'}
    if($RoomCycles -eq 'steam'){$roles=@('host')}
}
$test = 'OpeningLab'
if($TrialLab){
    if(($TrialLab -ne 'split' -and $TrialSeed -notmatch '^opening-\d{8}-\d{6}-\d{3}$') -or $FaultRun -or $SplitRun){throw 'Trial needs a separate paired campaign seed'}
}
if($CabinLab -or $SurvivalLab){$RocketLab=$true}
if($BoardResumeLab){$BoardingLab=$true}
if($CrowdedLoad){$LoadLab=$true;$LoadRows=8}
if($SubscriptionLab){$LoadLab=$true}
if($LoadLab -and !$SoakResume){throw 'LoadLab requires -SoakResume with a paired isolated autosave run.'}
if($SoakResume){
    if($SoakResume -notmatch '^opening-\d{8}-\d{6}-\d{3}$' -or $SplitRun -or $TransplantSeed -or $ColdRun){throw 'Expected an isolated soak run ID'}
    $SoakLab=$true
}
if($SoakLab -or $GuardLab -or $AuditLab -or $DockResumeLab -or $BoardingLab){$DockLab=$true}
if($HostFleetLab -or $DockLab){$FleetLab=$true}
if ($ColdRun) {
    if ($ColdRun -notmatch '^opening-\d{8}-\d{6}-\d{3}$' -or $SplitRun -or $TransplantSeed) { throw 'Expected a recovery run ID' }
    $RecoveryLab=$true
}
if ($CampaignLab -and ($EventRaceLab -or $LateCallback)) {throw 'Choose only one campaign or event test'}
if ($LateCallback -and !$EventRaceLab) {throw 'Late callback needs event test'}
if ($EventSeed -and !$EventRaceLab -and !$CampaignLab) {throw 'EventSeed requires -EventRaceLab or -CampaignLab'}
if ($ConcurrentLab -or $EventRaceLab -or $CampaignLab) {
    foreach ($slot in 'runtime','runtime-native-guest') {
        if (!(Test-Path -LiteralPath "$Lab/$slot/OxygenNotIncluded.exe" -PathType Leaf) -or
            !(Test-Path -LiteralPath "$Lab/$slot/OxygenNotIncluded_Data/Managed" -PathType Container)) {
            throw "Incomplete isolated ONI runtime at $Lab/$slot"
        }
    }
}
$prefix = 'opening-'
if ($ExcludeRemoteRegion -and !$NoRemoteCrew) { throw "Region test requires NoRemoteCrew" }
if ($NoRemoteCrew -and !$SplitRun) { throw 'NoRemoteCrew requires a split fixture' }
if ($SplitRun) {
    if ($TransplantSeed -or $SplitRun -notmatch '^opening-\d{8}-\d{6}-\d{3}$') { throw 'Expected an opening lab ID only' }
    $test = 'TransplantLab'
    $prefix = if ($ExcludeRemoteRegion) { "region-" } elseif ($NoRemoteCrew) { 'no-crew-' } else { 'split-graft-' }
    if($CommonDlc -and $TrialLab -ne 'split'){throw 'DLC fixtures require a fresh split opening'}
$roles = @('offline')
}
if ($TransplantSeed) {
    $seed = (Resolve-Path -LiteralPath $TransplantSeed).Path
    if (!$seed.StartsWith("$Lab\OpeningHost\OxygenNotIncluded\save_files\",[StringComparison]::OrdinalIgnoreCase) -or
        [IO.Path]::GetExtension($seed) -ne '.sav') { throw 'Expected isolated dual-world save' }
    $test = 'TransplantLab'
    $prefix = 'transplant-'
    if($CommonDlc -and $TrialLab -ne 'split'){throw 'DLC fixtures require a fresh split opening'}
$roles = @('offline')
}
$run = Join-Path $Lab ($prefix + (Get-Date -Format 'yyyyMMdd-HHmmss-fff'))
[void][IO.Directory]::CreateDirectory($run)
if($TrialLab){
    $FaultRun=Split-Path $run -Leaf
    foreach($role in $roles){
        if($TrialLab -eq 'split'){continue}
        if($env:GALAXY_SOLO_TEST -eq 'reload'){
            $slot="Opening$role"
            $origin="$Lab/$TrialSeed/$slot/OxygenNotIncluded"
            $journal="$run/$slot/OxygenNotIncluded/GalaxyFreight"
            [void][IO.Directory]::CreateDirectory($journal)
            $heads=@(Get-ChildItem "$origin/GalaxyFreight" -Filter '*.head')
            if($heads.Count -ne 1){throw 'Expected one solo branch'}
            $record=Get-Content -LiteralPath $heads[0].FullName
            if(![IO.Path]::GetFullPath($record[1]).StartsWith([IO.Path]::GetFullPath("$origin/save_files/"),[StringComparison]::OrdinalIgnoreCase)){throw 'Expected an isolated conversion'}
            $saved="$run/$slot/OxygenNotIncluded/save_files/converted"
            [void][IO.Directory]::CreateDirectory($saved)
            Copy-Item -LiteralPath $record[1] -Destination "$saved/confirmed.sav"
            $record[1]="$saved/confirmed.sav"
            Set-Content -LiteralPath "$journal/$($heads[0].Name)" -Value $record -Encoding utf8
            if($role -eq 'host'){Copy-Item -Path "$Lab/$TrialSeed/roster*" -Destination $run}
            continue
        }
        if($env:GALAXY_SOLO_TEST){
            if($role -eq 'host'){
                Copy-Item -LiteralPath "$Lab/OpeningHost/OxygenNotIncluded/save_files/Shack/Shack.sav" -Destination "$run/host.sav"
            }
            continue
        }
        $slot="Opening$role"
        $old="$Lab/$TrialSeed/$slot/OxygenNotIncluded"
        if($env:GALAXY_ORE_TEST -eq 'merge'){
            if($env:GALAXY_PICKUP_TEST -and $role -eq 'host'){Copy-Item -LiteralPath "$Lab/$TrialSeed/coords" -Destination "$run/coords"}
            $new="$run/$slot/OxygenNotIncluded/GalaxyFreight"
            [void][IO.Directory]::CreateDirectory($new)
            if($env:GALAXY_CLAIM_TEST -and (Test-Path "$old/GalaxyFreight/SafeHistory")){
                Copy-Item -LiteralPath "$old/GalaxyFreight/SafeHistory" -Destination $new -Recurse
            }
            foreach($head in Get-ChildItem "$old/GalaxyFreight" -Filter '*.head'){
                $data=Get-Content $head.FullName
                Copy-Item -LiteralPath $data[1] -Destination "$new/confirmed.sav"
                $data[1]="$new/confirmed.sav"
                Set-Content -LiteralPath "$new/$($head.Name)" -Value $data -Encoding utf8
            }
            Copy-Item -LiteralPath "$Lab/$TrialSeed/$role.txt.ore.sav" -Destination "$run/$role.sav"
            continue
        }
        if(($TrialLab -eq 'chat' -and $env:GALAXY_CHAT_SAFE -eq '1') -or $TrialLab -in 'return-resume','orbit-cut','orbit-resume','orbit-check','cargo-cut','cargo-resume','cargo-check','cargo-open','boundary-check','vessel-resume','authority-check','unload','kiln-check','workshop-check','ship-check'){
            $seedDir=Join-Path $Lab $TrialSeed
            $save="$seedDir/$role.sav"
            if($TrialLab -eq 'vessel-resume' -and $role -eq 'host'){
                $proof=Get-ChildItem "$old/GalaxyFreight" -Filter '*.head.owner'
                $new="$run/$slot/OxygenNotIncluded/GalaxyFreight"
                [void][IO.Directory]::CreateDirectory($new)
                Copy-Item -LiteralPath $proof.FullName -Destination $new
                $save=(Get-ChildItem $seedDir,"$old/GalaxyFreight/Safe" -Recurse -Filter 'Galaxy-BeforeOwner-*.sav' -ErrorAction SilentlyContinue |Where-Object {$_.DirectoryName -eq $seedDir -or $_.FullName.StartsWith("$old/GalaxyFreight/Safe".Replace('/','\'),[StringComparison]::OrdinalIgnoreCase)}|Sort-Object Name|Select-Object -First 1).FullName
            }
            if($TrialLab -eq 'return-resume' -and $role -eq 'guest'){$save="$seedDir/$role.txt.pad.sav"}
            if($TrialLab -in 'orbit-cut','orbit-check'){$save="$seedDir/$role.txt.landed.sav"}
            if($TrialLab -eq 'cargo-cut'){$save="$seedDir/$role.txt.air.sav"}
            if($TrialLab -in 'cargo-check','cargo-open','boundary-check'){$save="$seedDir/$role.txt.landed.sav"}
            $head=@(Get-ChildItem "$old/GalaxyFreight" -Filter '*.head' -ErrorAction SilentlyContinue)
            if($head.Count -gt 1){throw "Unexpected branch in cargo test"}
            if($head.Count -eq 1){
                $new="$run/$slot/OxygenNotIncluded/GalaxyFreight"
                [void][IO.Directory]::CreateDirectory($new)
                $data=Get-Content -LiteralPath $head[0].FullName
                if(!$data[1].StartsWith($seedDir,[StringComparison]::OrdinalIgnoreCase)){throw 'Test journal outside fixture'}
                Copy-Item -LiteralPath $data[1] -Destination "$new/confirmed.sav"
                if($TrialLab -in 'chat','vessel-resume','authority-check','unload','kiln-check','workshop-check','ship-check','cargo-resume','return-resume','orbit-resume'){$save=$data[1]}
                $data[1]="$new/confirmed.sav"
                Set-Content -LiteralPath "$new/$($head[0].Name)" -Value $data -Encoding utf8
            }
            if($env:GALAXY_DOOR_LAB -eq 'reload'){$save="$seedDir/$role.txt.doors.sav"}
            Copy-Item -LiteralPath $save -Destination "$run/$role.sav"
            if($role -eq 'host'){
                foreach($f in 'cargo-id','cargo-air','cargo-manifest','cargo-landed','before','settings','kiln','pilot','back-id','back-fuel','first-id','first-fuel','orbit-id','devices-before'){
                    if(Test-Path -LiteralPath "$seedDir/$f"){Copy-Item -LiteralPath "$seedDir/$f" -Destination "$run/$f"}
                }
            }
            continue
        }
        if($TrialLab -eq 'cold'){
            $new="$run/$slot/OxygenNotIncluded/GalaxyFreight"
            [void][IO.Directory]::CreateDirectory($new)
            $head=@(Get-ChildItem "$old/GalaxyFreight" -Filter '*.*.head'|Where-Object Name -Match '^[a-f0-9]{32}\.[a-f0-9]{32}\.head$')
            $working=@(Get-ChildItem "$old/save_files" -Recurse -Filter "Galaxy-*-$role-*.sav")
            if($head.Count -ne 1 -or $working.Count -ne 1){throw 'Expected one migrated save and its branch journal'}
            $data=Get-Content -LiteralPath $head[0].FullName
            Copy-Item -LiteralPath $data[1] -Destination "$new/confirmed.sav"
            $data[1]="$new/confirmed.sav"
            Set-Content -LiteralPath "$new/$($head[0].Name)" -Value $data -Encoding utf8
            Copy-Item -LiteralPath $working[0].FullName -Destination "$run/$role.sav"
            $head[0].Name.Split('.')[1] | Set-Content "$run/$role.txt.branch" -Encoding ascii
            continue
        }
        if($TrialLab -in 'rollback','move'){
            $folder=Get-Content -LiteralPath "$Lab/$TrialSeed/$role.txt.transfer" -TotalCount 1
            [void][IO.Directory]::CreateDirectory("$run/$role.txt.package")
            $record=Get-Content -LiteralPath "$folder/record.txt"
            $original=if($record.Count -eq 12){[IO.Path]::GetFileName($record[11])}else{'colony.sav'}
            if(!$original.EndsWith('.sav')){throw 'Expected a native save in the isolated package'}
            foreach($file in $original,'record.txt','ready.sha256'){
                Copy-Item -LiteralPath "$folder/$file" -Destination "$run/$role.txt.package/$file"
            }
            continue
        }
        if($TrialLab -in 'refs','special','escape','packed','rescue','bionic','bail','biopod','cargo','return-cut','vessel-resume','authority-check','authority','outpost','ground','vessel','chat','movies','cinema','unload','quay','haul','kiln','kiln-check','workshop','owners','parity','mixed','redeploy','stranded','boundary','tanks','devices','cargo-flight'){
            $save=(Get-ChildItem "$old/save_files" -Recurse -Filter "Galaxy-*-$role.sav"|Select-Object -First 1).FullName
        }elseif($TrialLab -eq 'control'){
            $save=if($role -eq 'guest'){"$Lab/fixture.sav"}else{
                (Get-ChildItem "$old/save_files" -Recurse -Filter 'Galaxy-*-Host.sav' | Select-Object -First 1).FullName
            }
        }else{
            $save="$Lab/$TrialSeed/$role.txt.win.sav"
            $new="$run/$slot/OxygenNotIncluded/GalaxyFreight"
            [void][IO.Directory]::CreateDirectory($new)
            $head=Get-ChildItem "$old/GalaxyFreight" -Filter '*.head'
            $data=Get-Content -LiteralPath $head.FullName
            Copy-Item -LiteralPath $data[1] -Destination "$new/confirmed.sav"
            $data[1]="$new/confirmed.sav"
            Set-Content -LiteralPath "$new/$($head.Name)" -Value $data -Encoding utf8
        }
        Copy-Item -LiteralPath $save -Destination "$run/$role.sav"
    }
}
if ($EventRaceLab -or $CampaignLab) {
    if ($FaultRun -or $FaultPhase -or $ConcurrentLab) {throw 'Use a separate event run'}
    $FaultRun=Split-Path $run -Leaf
    if ($LateCallback) {Set-Content -LiteralPath "$run/late-callback" -Value '1'}
    if ($EventSeed) {
        if ($EventSeed -notmatch '^opening-\d{8}-\d{6}-\d{3}$') {throw 'Invalid isolated event seed'}
        foreach ($role in $roles) {Copy-Item -LiteralPath "$Lab/$EventSeed/$role.txt.event.sav" -Destination "$run/$role.sav"}
    }
}
if ($DuplexSeed) {
    if ($ConcurrentLab -ne 'duplex' -or $DuplexSeed -notmatch '^opening-\d{8}-\d{6}-\d{3}$') {throw 'Invalid duplex fixture'}
    foreach ($role in $roles) {Copy-Item -LiteralPath "$Lab/$DuplexSeed/$role.txt.0.sav" -Destination "$run/$role.sav"}
    foreach ($name in 'pilotH','pilotG','outH','outG') {Copy-Item -LiteralPath "$Lab/$DuplexSeed/$name" -Destination $run}
}
if ($FaultPhase) {
    if ($ConcurrentLab -ne 'duplex' -or $ColdRun -or $RadioSeed -or $SoakResume) {throw 'Use -ConcurrentLab duplex with the crash test'}
    if ($FaultPhase -eq 'rocket') {
        if ($FaultRun -or !$DuplexSeed) {throw 'Start a new fault run with an airborne duplex seed'}
        $FaultRun=Split-Path $run -Leaf
    } elseif ($DuplexSeed -or $FaultRun -notmatch '^opening-\d{8}-\d{6}-\d{3}$') {throw 'Expected original fault run ID'}
    $faultRoot=Join-Path $Lab $FaultRun
    $prior=(@{cargo='rocket';lostack='cargo';verify='lostack'})[$FaultPhase]
    if ($prior) {
        if (!(Test-Path -LiteralPath "$faultRoot/$prior.completed")) {throw "Missing proof of $prior interruption"}
        foreach ($role in $roles) {
            $slot=if ($role -eq 'guest') {'OpeningGuest'}else{'OpeningHost'}
            $heads=@(Get-ChildItem -LiteralPath "$faultRoot/$slot/OxygenNotIncluded/GalaxyFreight" -Filter '*.head' -File)
            if ($heads.Count -ne 1) {throw "Unexpected journal count for $role"}
            $state=Get-Content -LiteralPath $heads[0].FullName
            $file=(Get-Item -LiteralPath $state[1]).FullName
            if ($state.Count -ne 3 -or [IO.Path]::GetFileName($file) -notmatch '^Galaxy-Freight-[a-f0-9-]+\.sav$' -or
                [IO.Path]::GetDirectoryName($file) -ne (Get-Content "$faultRoot/$prior.completed" -Raw).Trim()) {throw 'Unexpected recovery point'}
            Copy-Item -LiteralPath $file -Destination "$run/$role.sav"
            Write-Host "$role restarting from $file id=$($state[2])"
        }
        foreach ($name in 'pilotH','pilotG','outH','outG') {Copy-Item -LiteralPath "$faultRoot/$name" -Destination $run}
        if ($FaultPhase -ne 'cargo') {
            $cargoDir=(Get-Content "$faultRoot/cargo.completed" -Raw).Trim()
            foreach ($name in 'gunH','gunG') {Copy-Item -LiteralPath "$cargoDir/$name" -Destination $run}
        }
    }
    $FaultPhase | Set-Content -LiteralPath "$run/fault.phase" -Encoding ascii
} elseif ($FaultRun -and !$TrialLab -and !$EventRaceLab -and !$CampaignLab) {throw 'Missing phase for crash test'}
if ($RadioSeed) {
    if (!$RadioLab -or $RadioSeed -notmatch '^opening-\d{8}-\d{6}-\d{3}$' -or $ColdRun -or $SplitRun -or $TransplantSeed) {throw 'Invalid isolated radio fixture'}
    foreach ($role in $roles) {Copy-Item -LiteralPath "$Lab/$RadioSeed/$role.radio.sav" -Destination "$run/$role.sav"}
}
if ($ColdRun) {
    foreach ($file in 'pilot','pioneer','flight') {Copy-Item -LiteralPath "$Lab/$ColdRun/$file" -Destination $run}
    foreach ($role in $roles) {
        $entry=Select-String -LiteralPath "$Lab/$ColdRun/$role.txt" -Pattern '^Reload journal (Galaxy-Freight-[a-f0-9-]+\.sav)$' | Select-Object -Last 1
        if (!$entry) { throw 'Missing recovery checkpoint' }
        Copy-Item -LiteralPath "$Lab/$ColdRun/$($entry.Matches[0].Groups[1].Value)" -Destination "$run/$role.sav"
    }
}
$key = [Convert]::ToBase64String([Security.Cryptography.RandomNumberGenerator]::GetBytes(32))
$csc = "$env:WINDIR/Microsoft.NET/Framework64/v4.0.30319/csc.exe"
$refs = 'UnityEngine.VideoModule','FMODUnity','UnityEngine.ScreenCaptureModule','Unity.TextMeshPro','mscorlib','System','System.Core','netstandard','UnityEngine','UnityEngine.CoreModule','UnityEngine.IMGUIModule','UnityEngine.UIModule','UnityEngine.UI',
    'Assembly-CSharp','Assembly-CSharp-firstpass','0Harmony' | ForEach-Object { "/reference:$managed/$_.dll" }
$harness = (Resolve-Path -LiteralPath "$PSScriptRoot/../tests/$test.cs").Path
if($test -eq "OpeningLab"){$harness=@($harness,(Resolve-Path "$PSScriptRoot/../tests/FleetLab.cs").Path,(Resolve-Path "$PSScriptRoot/../tests/DockLab.cs").Path,(Resolve-Path "$PSScriptRoot/../tests/BoardingLab.cs").Path,(Resolve-Path "$PSScriptRoot/../tests/AuditLab.cs").Path,(Resolve-Path "$PSScriptRoot/../tests/SoakLab.cs").Path,(Resolve-Path "$PSScriptRoot/../tests/LoadLab.cs").Path,(Resolve-Path "$PSScriptRoot/../tests/NaturalLab.cs").Path,(Resolve-Path "$PSScriptRoot/../tests/CrewLab.cs").Path,(Resolve-Path "$PSScriptRoot/../tests/RocketLab.cs").Path,(Resolve-Path "$PSScriptRoot/../tests/MeteorLab.cs").Path,(Resolve-Path "$PSScriptRoot/../tests/FaultLab.cs").Path,(Resolve-Path "$PSScriptRoot/../tests/ConcurrentLab.cs").Path,(Resolve-Path "$PSScriptRoot/../tests/StoryLab.cs").Path,(Resolve-Path "$PSScriptRoot/../tests/ImpactorLab.cs").Path,(Resolve-Path "$PSScriptRoot/../tests/SpecialLab.cs").Path,(Resolve-Path "$PSScriptRoot/../tests/BionicLab.cs").Path,(Resolve-Path "$PSScriptRoot/../tests/CargoLab.cs").Path,(Resolve-Path "$PSScriptRoot/../tests/ParityLab.cs").Path,(Resolve-Path "$PSScriptRoot/../tests/HaulLab.cs").Path,(Resolve-Path "$PSScriptRoot/../tests/MovieLab.cs").Path,(Resolve-Path "$PSScriptRoot/../tests/ChatLab.cs").Path,(Resolve-Path "$PSScriptRoot/../tests/OwnerMoveLab.cs").Path,(Resolve-Path "$PSScriptRoot/../tests/SiteLab.cs").Path,(Resolve-Path "$PSScriptRoot/../tests/OperationsLab.cs").Path,(Resolve-Path "$PSScriptRoot/../tests/WorkshopLab.cs").Path,(Resolve-Path "$PSScriptRoot/../tests/ReturnLab.cs").Path,(Resolve-Path "$PSScriptRoot/../tests/CargoRecoveryLab.cs").Path,(Resolve-Path "$PSScriptRoot/../tests/TrialLab.cs").Path,(Resolve-Path "$PSScriptRoot/../tests/VaultLab.cs").Path,(Resolve-Path "$PSScriptRoot/../tests/CampaignLab.cs").Path,(Resolve-Path "$PSScriptRoot/../tests/EventRaceLab.cs").Path,(Resolve-Path "$PSScriptRoot/../tests/StormClockLab.cs").Path,(Resolve-Path "$PSScriptRoot/../tests/TearLab.cs").Path,(Resolve-Path "$PSScriptRoot/../tests/ArtifactLab.cs").Path,(Resolve-Path "$PSScriptRoot/../tests/MiningLab.cs").Path,(Resolve-Path "$PSScriptRoot/../tests/ChartLab.cs").Path,(Resolve-Path "$PSScriptRoot/../tests/ResearchLab.cs").Path,(Resolve-Path "$PSScriptRoot/../tests/RadioLab.cs").Path,(Resolve-Path "$PSScriptRoot/../tests/MultiLab.cs").Path,(Resolve-Path "$PSScriptRoot/../tests/RecoveryLab.cs").Path,(Resolve-Path "$PSScriptRoot/../tests/TransitLab.cs").Path)}
if($test -eq 'OpeningLab'){$harness+=(Resolve-Path "$PSScriptRoot/../tests/RoomLab.cs").Path}
if($test -eq 'OpeningLab'){$harness+=(Resolve-Path "$PSScriptRoot/../tests/DisplayLab.cs").Path}
if($env:GALAXY_ORE_TEST){
    if($TrialLab -ne 'refs' -or $env:GALAXY_ORE_TEST -notin 'depart','merge'){throw 'Invalid offline mining fixture'}
    $harness+=(Resolve-Path "$PSScriptRoot/../tests/OreLab.cs").Path
    $refs+='/define:ORE_LAB'
    if($env:GALAXY_CLAIM_TEST){
        $harness+=(Resolve-Path "$PSScriptRoot/../tests/ClaimLab.cs").Path,(Resolve-Path "$PSScriptRoot/../tests/MultiClaimLab.cs").Path
        $refs+='/define:CLAIM_LAB'
    }
    if($env:GALAXY_PICKUP_TEST){
        $harness+=(Resolve-Path "$PSScriptRoot/../tests/PickupLab.cs").Path
        $refs+='/define:PICKUP_LAB'
    }
}
if($env:GALAXY_SOLO_TEST){
    $harness+=(Resolve-Path "$PSScriptRoot/../tests/SoloLab.cs").Path
    $refs+='/define:SOLO_LAB'
}
if($env:GALAXY_PRINT_TEST){
    if($TrialLab -ne 'refs'){throw 'Print test needs a paired trial'}
    $harness+=(Resolve-Path "$PSScriptRoot/../tests/PrintLab.cs").Path
    $refs+='/define:PRINT_LAB'
}
if($env:GALAXY_TCP_UI -eq '1'){
    if($TrialLab -ne 'split'){throw 'TCP UI starts with two clean profiles'}
    $harness+=(Resolve-Path "$PSScriptRoot/../tests/TcpUiLab.cs").Path
    $refs+='/define:TCP_UI_LAB'
}
& $csc /noconfig /nostdlib /nologo /target:library /warnaserror+ "/out:$run/GalaxyOpeningLab.dll" @refs @harness
if ($LASTEXITCODE) { throw 'Opening test harness compilation failed' }

Invoke-ProtectedLab {
    $processes = @()
    try {
        foreach ($role in $roles) {
            $guest = $role -eq 'guest'
            $slot = if ($guest) { 'OpeningGuest' } else { 'OpeningHost' }
            $runtime = if ($guest) { "$Lab/runtime-native-guest" } else { "$Lab/runtime" }
            $profile = if ($FaultRun) {"$Lab/$FaultRun/$slot/OxygenNotIncluded"}else{"$Lab/$slot/OxygenNotIncluded"}
            $local = "$profile/mods/Local"
            [void][IO.Directory]::CreateDirectory("$local/GalaxyOpeningLab")
            [void][IO.Directory]::CreateDirectory("$local/GalaxyNativePreview")
            $testPair="$local/GalaxyNativePreview/native-pair.txt"
            if(Test-Path -LiteralPath $testPair){Move-Item -LiteralPath $testPair -Destination "$run/$role-previous-pair.txt"}
            Copy-Item -LiteralPath "$run/GalaxyOpeningLab.dll" -Destination "$local/GalaxyOpeningLab" -Force
            Copy-Item -LiteralPath "$candidate/GalaxyNativePreview.dll","$candidate/mod.yaml","$candidate/mod_info.yaml" -Destination "$local/GalaxyNativePreview" -Force
            if(Test-Path -LiteralPath "$local/GalaxyNativePreview/ClusterTraitGenerationManager.dll"){throw 'Use a clean lab profile'}
            if($env:GALAXY_TCP_UI -ne '1'){
                $role,'127.0.0.1',$key | Set-Content -LiteralPath "$local/GalaxyNativePreview/native-room.txt"
            }
            if ($SoakResume) {
                $report=Join-Path $Lab "$SoakResume/$role.txt"
                $entry=Select-String -LiteralPath $report -Pattern '^Autosave \d+ v=(\d+) bytes=(\d+) (Galaxy-[0-9a-f]{12}-(?:Host|Guest) Cycle [^\\/:]+\.sav)$' | Select-Object -Last 1
                if(!$entry){throw 'Missing autosave record'}
                $groups=$entry.Matches[0].Groups
                $name=$groups[3].Value
                $baseName=($name -split ' Cycle ')[0]
                $file=Get-Item -LiteralPath "$profile/save_files/$baseName/auto_save/$name"
                if($file.Length -ne [long]$groups[2].Value){throw 'Autosave size differs'}
                $file.FullName,$groups[1].Value | Set-Content -LiteralPath "$run/$role.resume" -Encoding UTF8
            }
            if ($TransplantSeed) {
                Copy-Item -LiteralPath $seed -Destination "$run/seed.sav"
            }
            if ($SplitRun) {
                if ($ExcludeRemoteRegion) { Set-Content -LiteralPath "$run/region.flag" -Value "W9" }
                if ($NoRemoteCrew) { Set-Content -LiteralPath "$run/no-crew.flag" -Value "W9" }
                Copy-Item -LiteralPath "$Lab/$SplitRun/host.sav" -Destination "$run/seed.sav"
                Copy-Item -LiteralPath "$Lab/$SplitRun/guest.sav" -Destination "$run/peer.sav"
            }
            $role,"$run/$role.txt",$(if($TrialLab -eq 'split'){'check-crew'}elseif($TrialLab){"trial-$TrialLab"}elseif($SubscriptionLab){"subscription-$LoadRows"}elseif($CrowdedLoad){"load-$LoadRows-crowd"}elseif($LoadLab){"load-$LoadRows"}elseif($SoakLab){"soak"}elseif($GuardLab){"guard"}elseif($AuditLab){"audit"}elseif($BoardResumeLab){"board-resume"}elseif($BoardingLab){"boarding"}elseif($DockResumeLab){"dock-resume"}elseif($DockLab){"dock"}elseif($HostFleetLab){"host-fleet"}elseif($FleetLab){"fleet"}elseif($HostTearLab){"host-tear"}elseif($TearLab){"tear"}elseif($ConcurrentLab){"concurrent-$ConcurrentLab"}elseif($StoryLab){"story-$StoryLab"}elseif($ImpactorLab){"impact-$ImpactorLab"}elseif($CampaignLab){"campaign"}elseif($EventRaceLab){"event-race"}elseif($StormClockLab){"storm-clock"}elseif($MeteorDefenseLab){"sky-defense"}elseif($MeteorRecoveryLab){"sky-recovery"}elseif($MeteorLab){"meteor"}elseif($ArtifactLab){"artifact"}elseif($MiningFlowLab){"mining-flow"}elseif($MiningLab){"mining"}elseif($ChartLab){"chart"}elseif($ResearchLab){"research"}elseif($RadioLab){"radio"}elseif($ColdRun){"cold"}elseif($RecoveryLab){"recovery"}elseif($LocalTransitLab){"local-transit"}elseif($TransitLab){"transit"}elseif($ShipmentLab){"shipment"}elseif($MultiLab){"multi"}elseif($CabinLab){"cabin"}elseif($SurvivalLab){"survival"}elseif($RocketLab){"rocket"}elseif($CrewLab){"crew"}elseif($NaturalLab){"natural"}elseif($FreightLab){"freight"}elseif($QuietLab){"quiet"}else{"scene"}) | Set-Content -LiteralPath "$profile/opening.lab"
            'title: Galaxy Opening Lab','staticID: GalaxyTogether.OpeningLab' | Set-Content -LiteralPath "$local/GalaxyOpeningLab/mod.yaml"
            'supportedContent: EXPANSION1_ID','minimumSupportedBuild: 766861','APIVersion: 2',"version: '1'" |
                Set-Content -LiteralPath "$local/GalaxyOpeningLab/mod_info.yaml"
            $entries = @(
                @{ label = @{ distribution_platform = 0; id = 'GalaxyNativePreview'; title = 'Galaxy Together'; version = 2144063073 }
                    status = 1; enabled = $false; enabledForDlc = @('EXPANSION1_ID'); staticID = 'GalaxyTogether.NativePreview' }
                @{ label = @{ distribution_platform = 0; id = 'GalaxyOpeningLab'; title = 'Galaxy Opening Lab'; version = 1 }
                    status = 1; enabled = $false; enabledForDlc = @('EXPANSION1_ID'); staticID = 'GalaxyTogether.OpeningLab' }
            )
            if($TrialLab -eq 'control' -and $guest){
                $entries=@($entries[-1])
            }
            @{ version = 1; mods = $entries; mod_load_in_progress = $false } | ConvertTo-Json -Depth 8 |
                Set-Content -LiteralPath "$profile/mods/mods.json"
            'strings:','  SavesDefaultToCloud: Disabled','ints:','  DisableDataCollection: 1','floats: {}' |
                Set-Content -LiteralPath "$profile/kplayerprefs.yaml"
            if($CommonDlc){
                $disabled=if($CommonDlc -eq 'base'){if($guest){2,3,5}else{4}}elseif($CommonDlc -eq 'water'){if($guest){4}else{3}}elseif($guest){2,5}
                $prefs=@('strings:','  SavesDefaultToCloud: Disabled','ints:','  DisableDataCollection: 1')
                foreach($i in $disabled){$prefs+="  DLC${i}_ID.ENABLED: 0"}
                ($prefs+'floats: {}')|Set-Content -LiteralPath "$profile/kplayerprefs.yaml"
                Add-Content -LiteralPath "$profile/opening.lab" -Value $CommonDlc
            }
            if($RoomCycles){Add-Content -LiteralPath "$profile/opening.lab" -Value "rooms-$RoomCycles"}
            Set-LabRoot $Lab $slot -FaultRun $FaultRun
            '457140' | Set-Content -LiteralPath "$runtime/steam_appid.txt" -Encoding ascii
            $arguments = @('-logFile', ('"' + "$run/$role.log" + '"'), '-screen-fullscreen', '0', '-screen-width', '1280', '-screen-height', '800')
            $process = Start-Process -FilePath "$runtime/OxygenNotIncluded.exe" -WorkingDirectory $runtime -ArgumentList $arguments -WindowStyle Hidden -PassThru
            $processes += $process
            Write-Host "$role PID $($process.Id) | $run/$role.log"
        }
        $lastSample=$null
        $deadline = [DateTime]::UtcNow.AddSeconds($(if($CrowdedLoad){550}elseif($LoadLab -or $TrialLab){300}elseif($SoakResume){210}elseif($SoakLab){1050}elseif($FleetLab -or $CabinLab -or $SurvivalLab -or $RecoveryLab -or $RadioLab -or $ResearchLab -or $ChartLab -or $MiningLab -or $MiningFlowLab -or $ArtifactLab -or $MeteorLab -or $MeteorRecoveryLab -or $MeteorDefenseLab -or $ConcurrentLab -or $StoryLab -or $ImpactorLab -or $EventRaceLab -or $CampaignLab -or $StormClockLab -or $TearLab -or $HostTearLab){420}elseif($NaturalLab -or $MultiLab -or $TransitLab -or $ShipmentLab -or $LocalTransitLab){330}else{190}))
        while ([DateTime]::UtcNow -lt $deadline -and ($processes | Where-Object { !$_.HasExited })) {
            if($env:GALAXY_ORE_TEST -eq 'depart' -and $processes[0].HasExited -and !(Test-Path "$run/host-exited")){
                if($processes[0].ExitCode -ne 0 -or !(Test-Path "$run/host.txt.ore.sav")){throw 'Host did not save before exiting'}
                Set-Content "$run/host-exited" 'ok'
            }
            if($SoakLab -and (!$lastSample -or ([DateTime]::UtcNow-$lastSample).TotalSeconds -ge 5)){
                $lastSample=[DateTime]::UtcNow
                foreach($p in $processes){
                    $p.Refresh()
                    if(!$p.HasExited){
                        "$($lastSample.ToString('o')),$($p.Id),$($p.WorkingSet64),$($p.PrivateMemorySize64),$($p.HandleCount),$($p.Threads.Count),$($p.TotalProcessorTime.Ticks)" | Add-Content -LiteralPath "$run/process.csv"
                    }
                }
            }
            if (Get-ChildItem -LiteralPath $run -Filter '*.txt' | Select-String -Pattern '^ERROR ') { break }
            if ($TrialLab -in 'cargo-cut','return-cut','orbit-cut' -and (Test-Path "$run/host.cut") -and (Test-Path "$run/guest.cut")) {
                if($processes.Count -ne 2 -or ($processes | Where-Object HasExited)){throw 'Cargo cut requires two live test clients'}
                foreach($role in $roles){
                    if((Get-Content "$run/$role.cut" -Raw) -ne (Get-Content "$run/cargo-id" -Raw)){throw "Wrong cargo cut $role"}
                }
                foreach($p in $processes){$p.Kill();if(!$p.WaitForExit(10000)){throw 'Cargo test client still active'}}
                Write-Host "Interrupted both clients before receipt at $run"
                return
            }
            if ($FaultPhase -and $FaultPhase -ne 'verify' -and (Test-Path "$run/host.cut") -and (Test-Path "$run/guest.cut")) {
                if ($processes.Count -ne 2 -or ($processes | Where-Object HasExited)) {throw 'Both clients must be held at the interruption point'}
                foreach ($process in $processes) {
                    $process.Kill()
                    if (!$process.WaitForExit(10000)) {throw 'Isolated client did not stop'}
                    Write-Host "Interrupted test PID $($process.Id) at $FaultPhase"
                }
                foreach ($role in $roles) {
                    if (!(Select-String -LiteralPath "$run/$role.txt" -Pattern "^Interrupt verified $FaultPhase ")) {throw "Invalid interruption $role"}
                    Get-Content "$run/$role.txt" -Tail 4 | Write-Host
                }
                $run | Set-Content -LiteralPath "$faultRoot/$FaultPhase.completed" -Encoding utf8
                return
            }
            if(($FleetLab -or $CabinLab) -and (Get-ChildItem -LiteralPath $run -Filter '*.log' | Select-String -SimpleMatch -Pattern '[Galaxy Transit] commit stopped','Paired asteroid contact expired')){throw "Cabin commit failed in $run"}
            Start-Sleep -Milliseconds 500
        }
        foreach ($role in $roles) {
            $report = "$run/$role.txt"
            if (!(Test-Path -LiteralPath $report)) { throw "$role produced no report in $run" }
            Get-Content -LiteralPath $report | Write-Host
            if ($RoomCycles) {
                $issues=Select-String -LiteralPath "$run/$role.log" -Pattern '\[ERROR\]|Exception:|GUI Error|\[EXCEPTION\]|Assertion failed|Error deserializing prefabs'
                if($issues){throw "Room test log contains errors in $run/$role.log, first hit at $($issues[0].LineNumber)"}
            }
            if ($test -eq 'TransplantLab') {
                $log = Get-Content -LiteralPath "$run/$role.log" -Raw
                if ($log -match '\[ERROR\]|Conflict!|Error deserializing prefabs') { throw "Game reported a serialization or runtime error in $run" }
                $loads = $log -split '\[Graft\] Load merged'
                if ($loads.Count -ne 2 -or $loads[1] -match 'Missing KPrefabID reference|NullReferenceException') {
                    throw "Merged load absent or has unresolved references in $run"
                }
            }
            if ($test -eq 'TransplantLab' -and !$NoRemoteCrew) {
                $python = 'C:/ProgramData/anaconda3/envs/mydl/python.exe'
                & $python -B "$PSScriptRoot/../tests/check_transplant.py" $run
                if ($LASTEXITCODE) { throw "Transplant group audit failed in $run" }
            }
            if (!(Select-String -LiteralPath $report -Pattern $(if($TrialLab){"^Trial verified "}elseif($LoadLab){"^Load verified "}elseif($SoakLab){"^Soak verified "}elseif($GuardLab){"^Guard verified "}elseif($AuditLab){"^Audit verified "}elseif($BoardingLab){"^Boarding verified "}elseif($DockLab){"^Dock verified "}elseif($FleetLab){"^Fleet verified "}elseif($TearLab -or $HostTearLab){"^Tear verified "}elseif($ConcurrentLab){"^Concurrent verified "}elseif($StoryLab){"^Story verified "}elseif($ImpactorLab){"^Impactor verified "}elseif($CampaignLab){"^Campaign verified "}elseif($EventRaceLab){"^Event race verified "}elseif($StormClockLab){"^Storm clock verified "}elseif($MeteorDefenseLab){"^Defense verified "}elseif($MeteorRecoveryLab){"^Sky recovery verified "}elseif($MeteorLab){"^Meteor verified "}elseif($ArtifactLab){"^Artifact verified "}elseif($MiningFlowLab){"^Continuous verified "}elseif($MiningLab){"^Mining verified "}elseif($ChartLab){"^Chart verified "}elseif($ResearchLab){"^Research verified "}elseif($RadioLab){"^Radio verified "}elseif($RecoveryLab){"^Recovery verified "}elseif($TransitLab -or $LocalTransitLab){"^Rocket verified "}elseif($ShipmentLab){"^Shipment verified "}elseif($MultiLab){"^Multi verified "}elseif($SurvivalLab){"^Survival verified "}elseif($RocketLab){"^Rocket verified "}elseif($CrewLab){"^Crew verified "}elseif($NaturalLab){"^Natural verified "}else{"^Reload verified "})) -or (Select-String -LiteralPath $report -Pattern '^ERROR ')) {
                throw "$role did not verify the new colony in $run"
            }
        }
        foreach ($process in $processes) {
            if (!$process.HasExited -and !$process.WaitForExit(10000)) { throw 'Finished client did not exit' }
            Write-Host "PID $($process.Id) exit $($process.ExitCode)"
            if ($process.ExitCode -ne 0 -and $TrialLab -in 'vessel-resume','authority-check','authority','outpost','ground','vessel','chat','movies','cinema','unload','quay','haul','kiln','kiln-check','workshop','workshop-check','owners') {
                Write-Warning "Gameplay assertions completed, but client $($process.Id) did not exit cleanly. Inspect $run and Windows Application events."
            }
        }
    } finally {
        foreach ($process in $processes) {
            if (!$process.HasExited -and (!$process.CloseMainWindow() -or !$process.WaitForExit(5000))) {
                Stop-Process -Id $process.Id -Force -ErrorAction SilentlyContinue
            }
        }
    }
}
