$ErrorActionPreference = 'Stop'
$project = Split-Path $PSScriptRoot -Parent
function Find-OniInstallation {
    $roots = @($env:OGT_STEAM, (Get-ItemPropertyValue HKCU:\Software\Valve\Steam SteamPath -ErrorAction SilentlyContinue),
        (Get-ItemPropertyValue HKLM:\SOFTWARE\WOW6432Node\Valve\Steam InstallPath -ErrorAction SilentlyContinue),
        "${env:ProgramFiles(x86)}\Steam")
    foreach ($root in ($roots | Where-Object { $_ } | Select-Object -Unique)) {
        $vdf = Join-Path $root 'steamapps\libraryfolders.vdf'
        $libs = @($root)
        if (Test-Path -LiteralPath $vdf) {
            foreach ($line in Get-Content -LiteralPath $vdf) {
                if ($line -match '^\s*"path"\s+"([^"]+)"') { $libs += $Matches[1].Replace('\\','\') }
            }
        }
        foreach ($lib in $libs) {
            $manifest = Join-Path $lib 'steamapps\appmanifest_457140.acf'
            # Steam replaces its manifest on game exit. Tolerate that short rename window.
            $acf = $null
            for ($attempt = 0; $attempt -lt 5; $attempt++) {
                $acf = Get-Content -LiteralPath $manifest -Raw -ErrorAction SilentlyContinue
                if ($acf) { break }
                Start-Sleep -Milliseconds 150
            }
            if (!$acf) { continue }
            if ($acf -notmatch '"installdir"\s+"([^"]+)"') { continue }
            $dir = Join-Path $lib "steamapps\common\$($Matches[1])"
            if (Test-Path -LiteralPath "$dir\OxygenNotIncluded.exe") {
                $build = [regex]::Match($acf,'"buildid"\s+"(\d+)"').Groups[1].Value
                Write-Host "Steam $root | ONI $dir | Steam build $build"
                return (Get-Item -LiteralPath $dir).FullName
            }
        }
    }
    throw 'Missing ONI Steam installation (457140)'
}
$game = Find-OniInstallation
$managed = "$game\OxygenNotIncluded_Data\Managed"
$original = Join-Path ([Environment]::GetFolderPath('MyDocuments')) 'Klei\OxygenNotIncluded'
$hashes = @{
    'Managed\Unity.TextMeshPro.dll'='83BF295F33AF61A526D6163D2389159A212B11F34691C9FEBA77A5EE80F68CE0'
    'Managed\com.rlabrecque.steamworks.net.dll'='61F5B297B89ADE4DBA686DBFA286B107A5207501E183D166F065DC555B48E458'
    'Managed\Assembly-CSharp.dll'='CBA727D58FBF6DEB267BAE45FA79F00F1138C24B594902308DA1EE90794EF9E5'
    'Managed\Assembly-CSharp-firstpass.dll'='1D90137AFE1B61BA2C195FF53B0FB622AD6DBBF5615D24BCC775A3D2A7772154'
    'Managed\0Harmony.dll'='AD0A2443339FA924C356D67068252DB802123CEA6AD1CB301B9D40E07ED6F823'
    'Managed\Newtonsoft.Json.dll'='66241F25BF10F1E1C1A676677F2BCC05677D14B9F90805015B3734C5B85F1EB6'
    'Plugins\x86_64\SimDLL.dll'='5F616AB852055FAABD1F3DE99E4ADB9368049170872247EB62FAD5E27D646B9D'
}
function Assert-OniBuild {
    foreach ($f in $hashes.Keys) {
        if ((Get-FileHash -LiteralPath "$game\OxygenNotIncluded_Data\$f").Hash -ne $hashes[$f]) {
            throw "Unsupported binary $f. Repeat P0 API inspection."
        }
    }
    if (!(Test-Path "$game\OxygenNotIncluded_Data\StreamingAssets\expansion1_bundle")) { throw 'Expansion1 missing' }
}
function Get-OniTool($folder,$name,$id,$version,$sha) {
    $archive = "$folder\$name.zip"
    if (!(Test-Path -LiteralPath $archive)) {
        Invoke-WebRequest "https://api.nuget.org/v3-flatcontainer/$id/$version/$id.$version.nupkg" -OutFile $archive
    }
    if ((Get-FileHash -LiteralPath $archive).Hash -ne $sha) { throw "Package mismatch $id" }
    Expand-Archive -LiteralPath $archive -DestinationPath "$folder\$name" -Force
}
