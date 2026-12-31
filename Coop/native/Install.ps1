#requires -Version 5.1
param([string]$DocumentsDirectory=[Environment]::GetFolderPath('MyDocuments'),[switch]$CheckOnly)
$ErrorActionPreference='Stop'
$modId='GalaxyNativePreview'
if(!(Test-Path -LiteralPath $DocumentsDirectory -PathType Container)){throw 'Windows Documents directory missing'}
$rootDir=Join-Path (Resolve-Path -LiteralPath $DocumentsDirectory).Path 'Klei/OxygenNotIncluded'
$mods=Join-Path $rootDir 'mods/Local'
$targetMod=Join-Path $mods $modId
function Test-GameClosed {
    if((Get-Process OxygenNotIncluded -ErrorAction SilentlyContinue) -and
       [IO.Path]::GetFullPath($DocumentsDirectory).TrimEnd('\','/') -eq [Environment]::GetFolderPath('MyDocuments').TrimEnd('\','/')){
        throw 'Close Oxygen Not Included and rerun Install.cmd.'
    }
}
function Read-TrialHash([string]$Path){return (Get-FileHash -LiteralPath $Path -Algorithm SHA256).Hash}
$manifest=Get-Content -LiteralPath "$PSScriptRoot/SHA256.txt"
if($manifest.Count -ne 4){throw 'Incomplete archive, extract the entire ZIP.'}
foreach($line in $manifest){
    if($line -notmatch '^([0-9a-f]{64}) ([A-Za-z0-9_./-]+)$' -or $line.Contains('..')){throw 'Corrupt package manifest'}
    $file=$Matches[2];$expected=$Matches[1]
    if((Read-TrialHash "$PSScriptRoot/$file") -ne $expected){throw "Package file mismatch $file"}
}
. "$PSScriptRoot/Environment.ps1"
if (!(Test-Path -LiteralPath "$game\OxygenNotIncluded_Data\StreamingAssets\expansion1_bundle")) { throw 'Expansion1 missing' }
foreach ($binary in $hashes.Keys) {
    $path=Join-Path "$game\OxygenNotIncluded_Data" $binary
    if (!(Test-Path -LiteralPath $path -PathType Leaf) -or (Read-TrialHash $path) -ne $hashes[$binary]) {
        Write-Warning "Game file differs from tested build 766861 ($binary). Check compatibility in Multiplayer before connecting."
    }
}
function Test-NativeInstall([string]$Folder){
    foreach($name in 'GalaxyNativePreview.dll','mod.yaml','mod_info.yaml'){
        if(!(Test-Path -LiteralPath "$Folder/$name" -PathType Leaf) -or
           (Read-TrialHash "$Folder/$name") -ne (Read-TrialHash "$PSScriptRoot/$modId/$name")){return $false}
    }
    return $true
}
function Assert-ModDirectory([string]$Folder,[string[]]$Allowed){
    if((Get-Item -LiteralPath $Folder -Force).Attributes -band [IO.FileAttributes]::ReparsePoint){throw "Linked folder preserved: $Folder"}
    foreach($entry in Get-ChildItem -LiteralPath $Folder -Force){
        if($entry.Attributes -band [IO.FileAttributes]::ReparsePoint){throw "Linked file or folder preserved: $entry"}
        if($entry.PSIsContainer){Assert-ModDirectory $entry.FullName @()}
        elseif($entry.Extension -eq '.dll' -and $entry.Name -notin $Allowed){throw "Unexpected DLL preserved: $entry"}
    }
}
$existing=Test-Path -LiteralPath $targetMod
if($existing){
    Assert-ModDirectory $targetMod @('GalaxyNativePreview.dll','ClusterTraitGenerationManager.dll')
    if(!(Test-Path -LiteralPath "$targetMod/mod.yaml") -or
       !(Select-String -LiteralPath "$targetMod/mod.yaml" -Pattern '^staticID:\s*"GalaxyTogether\.NativePreview"\s*$' -Quiet)){
        throw "Unrecognized mod in $targetMod. Preserved."
    }
}
$oldDll=Test-Path -LiteralPath "$targetMod/ClusterTraitGenerationManager.dll"
if(!$oldDll -and (Test-NativeInstall $targetMod)){
    Write-Host 'Galaxy Together 0.3.137 is ready. Enable Galaxy Together and the content mods needed for this save, then restart ONI.'
    return
}
if($CheckOnly){throw 'Installation incomplete. Run Install.cmd'}
Test-GameClosed
# Stage and verify outside Local, then rename only the verified mod on this volume.
$backupDir=Join-Path $rootDir ("GalaxyNativeBackups/"+(Get-Date -Format 'yyyyMMdd-HHmmss-fff'))
$stage=Join-Path $backupDir 'staging'
if(Test-Path -LiteralPath $backupDir){throw 'Backup already exists. Retry.'}
[void][IO.Directory]::CreateDirectory($stage)
[void][IO.Directory]::CreateDirectory($mods)
# Carry forward only runtime settings. Legacy CGM binaries, translations and
# resources stay together in the complete backup, outside of the loader.
foreach($setting in 'native-room.txt','native-pair.txt'){
    if(Test-Path -LiteralPath "$targetMod/$setting" -PathType Leaf){
        Copy-Item -LiteralPath "$targetMod/$setting" -Destination $stage
    }
}
foreach($name in 'GalaxyNativePreview.dll','mod.yaml','mod_info.yaml'){
    Copy-Item -LiteralPath "$PSScriptRoot/$modId/$name" -Destination $stage
}
Assert-ModDirectory $stage @('GalaxyNativePreview.dll')
if(!(Test-NativeInstall $stage)){throw 'Staged mod verification failed'}
Test-GameClosed
$archiveMod=Join-Path $backupDir $modId
$movedMod=$installed=$false
try{
    if($existing){[IO.Directory]::Move($targetMod,$archiveMod);$movedMod=$true}
    [IO.Directory]::Move($stage,$targetMod);$installed=$true
    if(!(Test-NativeInstall $targetMod)){throw 'Installed mod verification failed'}
}catch{
    if($installed){[IO.Directory]::Move($targetMod,$stage)}
    if($movedMod){[IO.Directory]::Move($archiveMod,$targetMod)}
    throw
}
if($existing){Write-Host "Backup: $backupDir"}
Write-Host "Verified Galaxy Together in $targetMod"
Write-Host 'Enable Galaxy Together and restart ONI. Do not enable duplicate multiplayer mods.'
