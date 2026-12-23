#requires -Version 5.1
param([Parameter(Mandatory=$true)][string]$Managed,[Parameter(Mandatory=$true)][string]$OutputDirectory,
    [string]$SdkDirectory,[string]$Cache=(Join-Path $env:LOCALAPPDATA 'GalaxyTogether\MapBuild'))
$ErrorActionPreference='Stop'
$ProgressPreference='SilentlyContinue'
[Net.ServicePointManager]::SecurityProtocol=[Net.SecurityProtocolType]::Tls12
Add-Type -AssemblyName System.IO.Compression.FileSystem
function Receive-MapFile([string]$Uri,[string]$Path,[string]$Hash,[string]$Algorithm='SHA256'){
    if((Test-Path -LiteralPath $Path) -and (Get-FileHash -LiteralPath $Path -Algorithm $Algorithm).Hash -eq $Hash){return}
    [void][IO.Directory]::CreateDirectory((Split-Path $Path))
    for($n=1;$n -le 3;$n++){
        try{
            Invoke-WebRequest -UseBasicParsing -Uri $Uri -OutFile $Path -TimeoutSec 600
            if((Get-FileHash -LiteralPath $Path -Algorithm $Algorithm).Hash -ne $Hash){throw "File checksum mismatch $Uri"}
            return
        }catch{if($n -eq 3){throw};Start-Sleep -Seconds $n}
    }
}
[void][IO.Directory]::CreateDirectory($Cache)
if(!$SdkDirectory){
    $SdkDirectory=Join-Path $Cache 'sdk-10.0.405'
    if(!(Test-Path "$SdkDirectory/ready.txt")){
        Write-Host 'Preparing private Microsoft .NET SDK 10.0.405 (Windows x64)...'
        $archive=Join-Path $Cache 'sdk-10.0.405.zip'
        Receive-MapFile 'https://builds.dotnet.microsoft.com/dotnet/Sdk/10.0.405/dotnet-sdk-10.0.405-win-x64.zip' $archive '0f6f74b00a3a610520f722ae54ef00fdd5039df797eae23f42ed705a0d7d156759ca4aedbf888f5039d60d75e9a547e330e03e3f73a567a06c519fb09237c282' SHA512
        $tempSdk=Join-Path $Cache ('sdk-'+[guid]::NewGuid().ToString('N'))
        [IO.Compression.ZipFile]::ExtractToDirectory($archive,$tempSdk)
        if(!(Test-Path "$tempSdk/dotnet.exe")){throw 'Invalid .NET SDK'}
        Set-Content -LiteralPath "$tempSdk/ready.txt" -Value '10.0.405'
        Rename-Item -LiteralPath $tempSdk -NewName 'sdk-10.0.405'
    }
}
$env:DOTNET_ROOT=(Resolve-Path -LiteralPath $SdkDirectory).Path
$env:PATH="$env:DOTNET_ROOT;$env:PATH"
$env:DOTNET_CLI_HOME="$Cache/cli"
$env:NUGET_PACKAGES="$Cache/packages"
$env:DOTNET_ROLL_FORWARD='Major'
$env:DOTNET_CLI_TELEMETRY_OPTOUT='1'
$env:DOTNET_GENERATE_ASPNET_CERTIFICATE='false'
$env:DOTNET_NOLOGO='1'
$src=Join-Path $OutputDirectory 'src'
[IO.Compression.ZipFile]::ExtractToDirectory("$PSScriptRoot/MapSource.zip",$src)
$assets="$src/ClusterTraitGenerationManager/ModAssets"
$origin='https://raw.githubusercontent.com/Sgt-Imalas/Sgt_Imalas-Oni-Mods/c6dbedb69e11b8055f52820ddc1f652a58322ea1/ClusterTraitGenerationManager/ModAssets'
Write-Host 'Verifying and fetching CGM assets from the author...'
foreach($line in Get-Content -LiteralPath "$PSScriptRoot/MapAssets.txt"){
    if($line -notmatch '^([0-9a-f]{64}) ((?:assets|translations)/[a-z0-9_./-]+)$' -or $line.Contains('..')){throw 'Bad CGM asset index'}
    $name=$Matches[2];$digest=$Matches[1]
    $cached="$Cache/assets/$digest"
    Receive-MapFile "$origin/$name" $cached $digest
    [void][IO.Directory]::CreateDirectory((Split-Path "$assets/$name"))
    Copy-Item -LiteralPath $cached -Destination "$assets/$name"
}
Push-Location $src
try{
    $dotnet="$env:DOTNET_ROOT/dotnet.exe"
    & $dotnet tool restore --add-source 'https://api.nuget.org/v3/index.json'
    if($LASTEXITCODE){throw 'CGM tool restore failed'}
    & $dotnet build ClusterTraitGenerationManager/ClusterMapGenerationManager.csproj -c Release "-p:SolutionDir=$src/" "-p:GameLibsFolder=$Managed" "-p:ModFolder=$OutputDirectory" '-p:RefasmerInstalled=0' '-p:ModName=CGM Multi Start (local)' '-p:UseSharedCompilation=false' '-v:q'
    if($LASTEXITCODE){throw 'CGM build failed'}
    Copy-Item -LiteralPath "$src/LICENSE","$src/License_PLib.txt" -Destination "$OutputDirectory/ClusterTraitGenerationManager_dev"
}finally{Pop-Location}
