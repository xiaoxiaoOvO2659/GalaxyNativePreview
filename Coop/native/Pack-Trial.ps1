#requires -Version 7.4
param()
$ErrorActionPreference='Stop'
$root=(Resolve-Path "$PSScriptRoot/../..").Path
$version='0.3.137'
$stage="$root/build/trial-$version-"+[guid]::NewGuid().ToString('N')
[void][IO.Directory]::CreateDirectory($stage)
Copy-Item -LiteralPath "$root/P0/scripts/Environment.ps1" -Destination "$stage/Environment.ps1"
foreach($file in 'Install.cmd','Install.ps1'){
    Copy-Item -LiteralPath "$PSScriptRoot/$file" -Destination $stage
}
$mod="$root/build/native-coop/GalaxyNativePreview"
if(!(Select-String -SimpleMatch $version -Path "$mod/mod_info.yaml")){throw 'Build the new DLL first'}
$dir="$stage/GalaxyNativePreview"
[void][IO.Directory]::CreateDirectory($dir)
foreach($file in 'GalaxyNativePreview.dll','mod_info.yaml','mod.yaml'){Copy-Item -LiteralPath "$mod/$file" $dir}
foreach($file in 'TRIAL.md','DISCONNECT.md','Check.cmd','PAIR.md','Migrate-Four.ps1','Migrate-Four.cmd'){Copy-Item -LiteralPath "$PSScriptRoot/$file" $stage}
Copy-Item -LiteralPath "$PSScriptRoot/TRIAL.md" -Destination "$stage/README.md"
$checks=foreach($file in 'GalaxyNativePreview/GalaxyNativePreview.dll','GalaxyNativePreview/mod_info.yaml','GalaxyNativePreview/mod.yaml','Environment.ps1'){
    (Get-FileHash "$stage/$file").Hash+' '+$file
}
$checks|Set-Content "$stage/SHA256.txt" -Encoding ascii
$zip="$root/dist/GalaxyTogether-$version.zip"
Compress-Archive -Path "$stage/*" -DestinationPath $zip -Force
Get-Item $zip|Select-Object FullName,Length
