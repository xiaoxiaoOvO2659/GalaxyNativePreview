#requires -Version 5.1
param([Parameter(Mandatory)][string]$Source,[string]$DocumentsDirectory=[Environment]::GetFolderPath('MyDocuments'))
$ErrorActionPreference='Stop'
$doc=(Resolve-Path -LiteralPath $DocumentsDirectory).Path
if($doc -eq [Environment]::GetFolderPath('MyDocuments') -and (Get-Process OxygenNotIncluded -ErrorAction SilentlyContinue)){throw 'Close ONI first.'}
$root=Join-Path $doc 'Klei/OxygenNotIncluded'
$four=Join-Path $root 'GalaxyFreight/Four'
$inputItem=Get-Item -LiteralPath $Source
$import=$inputItem.PSIsContainer
if($import){
    $folder=$inputItem.FullName
    $file=Join-Path $folder 'seat.sav'
}else{
    $file=$inputItem.FullName
    $folder=$four
}
function Read-FourSeal([string]$path){
    $rows=[IO.File]::ReadAllLines($path)
    if($rows.Count -lt 3 -or $rows.Count -gt 5 -or ($rows.Count -ge 4 -and $rows[3] -notmatch '^[0-9a-f]{32}$') -or ($rows.Count -eq 5 -and $rows[4] -notmatch '^[0-9a-f]{32}$') -or $rows[1] -notmatch '^[0-9A-F]{64}$' -or $rows[2] -notmatch '^[^\\/:\r\n]+\.sav$'){throw 'Invalid save seal.'}
    $rows
}
$record=Read-FourSeal "$file.ok"
$keys=$record[0].Split('|')
if($keys.Count -lt 4 -or $keys.Count -gt [byte]::MaxValue){throw 'Invalid seat vector.'}
$seat=-1
foreach($i in 0..($keys.Count-1)){
    if($keys[$i] -match '^[0-9a-f]{32}$'){
        if($seat -ge 0){throw 'Multiple seat identifiers.'}
        $seat=$i
    }elseif($keys[$i] -ne '' -and $keys[$i] -notmatch '^[0-9A-F]{64}$'){throw 'Invalid trade record.'}
}
if($seat -lt 0){throw 'Missing room ID.'}
$room=[Guid]::ParseExact($keys[$seat],'N')
$bytes=$room.ToByteArray()
$bytes[0]=$bytes[0] -bxor ((17+$seat) -band 255)
$local=[Guid]::new($bytes).ToString('N')
$guard=Join-Path $four "Groups/$local/current"
if(Test-Path -LiteralPath $guard){
    $current=[IO.File]::ReadAllLines($guard)
    $epoch=if($record.Count -ge 4){$record[3]}else{[guid]::Empty.ToString('N')}
    $branch=if($record.Count -eq 5){$record[4]}else{[guid]::Empty.ToString('N')}
    if($import -or $current.Count -ne 3 -or $current[0] -ne 'A' -or $current[1] -ne $branch -or $current[2] -ne $epoch){throw 'Pending recovery or different active branch.'}
}
$hash=(Get-FileHash -LiteralPath $file).Hash
if($hash -ne $record[1] -or (Get-Item -LiteralPath $file).Length -lt 1024){throw 'Save damaged. Select another verified copy.'}
$ids=@{}
foreach($i in 0..($keys.Count-1)){
    if($i -eq $seat){continue}
    $name="$local-$i.head"
    $head=Join-Path $folder $name
    if($import -and (Test-Path -LiteralPath (Join-Path $four $name))){throw 'Local trade history already exists. Refusing to replace it.'}
    if(!$keys[$i]){
        if(Test-Path -LiteralPath $head){throw 'Stale save. Use the latest matching safe copy.'}
        continue
    }
    $rows=[IO.File]::ReadAllLines($head)
    if($rows.Count -ne 4 -or $rows[0] -ne $keys[$i]){throw 'The save does not match the trade records.'}
    $ids[$name]=[Guid]::ParseExact($rows[2],'D').ToString()
}
# Export only sealed local histories. Do not include network credentials or unrelated seats.
$copies=@{}
function Add-HistoryFile([string]$path,[string]$entry){
    $item=Get-Item -LiteralPath $path
    if($item.PSIsContainer -or ($item.Attributes -band [IO.FileAttributes]::ReparsePoint)){throw 'Invalid history file.'}
    $copies.Add($entry,$item.FullName)
}
function Get-RowDigest($lines){
    $sha=[Security.Cryptography.SHA256]::Create()
    try{[BitConverter]::ToString($sha.ComputeHash([Text.Encoding]::UTF8.GetBytes(($lines -join "`n")))).Replace('-','')}finally{$sha.Dispose()}
}
foreach($section in 'Groups','History'){
    $sourceDir=if($import){Join-Path $folder $section}else{Join-Path $four "$section/$local"}
    if($import -and (Test-Path -LiteralPath "$four/$section/$local")){throw 'This seat already exists. Use an unused profile.'}
    if(!(Test-Path -LiteralPath $sourceDir)){continue}
    if((Get-Item -LiteralPath $sourceDir).Attributes -band [IO.FileAttributes]::ReparsePoint){throw 'Invalid history folder.'}
    if($section -eq 'Groups' -and (Test-Path -LiteralPath "$sourceDir/current")){
        $g=[IO.File]::ReadAllLines("$sourceDir/current")
        if($record.Count -ne 5 -or $g.Count -ne 3 -or $g[0] -ne 'A' -or $g[1] -ne $record[4] -or $g[2] -ne $record[3]){throw 'Unfinished recovery or wrong generation.'}
        Add-HistoryFile "$sourceDir/current" 'Groups/current'
    }
    foreach($item in Get-ChildItem -LiteralPath $sourceDir -File -Filter '*.sav.ok'){
        $stem=$item.Name.Substring(0,$item.Name.Length-7)
        $f=Join-Path $sourceDir "$stem.sav"
        try{
            $meta=[IO.File]::ReadAllLines($item.FullName)
            $d=(Get-FileHash -LiteralPath $f).Hash
            if($section -eq 'Groups'){
                if($stem -notmatch '^[0-9a-f]{32}$' -or $meta.Count -ne 10 -or !$meta[0].StartsWith($room.ToString('N')+'|') -or $meta[1] -ne $local -or !$meta[2].StartsWith($stem) -or $meta[3] -ne $d -or $meta[9] -ne (Get-RowDigest $meta[0..8])){throw 'Invalid group history.'}
            }else{
                if($stem -notmatch '^\d{8}-\d{9}-[0-9a-f]{8}$' -or $meta.Count -lt 3 -or $meta[0].Split('|')[$seat] -ne $room.ToString('N') -or $meta[1] -ne $d){throw 'Invalid local history.'}
                if(Test-Path -LiteralPath "$f.point"){
                    $q=[IO.File]::ReadAllLines("$f.point")
                    if($q.Count -ne 13 -or $q[0] -ne 'GT37' -or $q[1] -ne $local -or $q[5] -ne $meta[0] -or $q[6] -ne $d -or $q[9] -ne '-1' -or $q[12] -ne (Get-RowDigest $q[0..11])){throw 'Invalid recovery point.'}
                }
                if(Test-Path -LiteralPath "$f.match"){
                    $m=[IO.File]::ReadAllLines("$f.match")
                    if($m.Count -ne 12 -or $m[3] -ne $d -or $m[1] -ne $local -or $m[11] -ne (Get-RowDigest $m[0..10])){throw 'Invalid pairing summary.'}
                    Add-HistoryFile "$f.match" "$section/$stem.sav.match"
                }
            }
        }catch{
            if($import){throw}
            Write-Warning "Skipping damaged history $stem"
            continue
        }
        if($section -eq 'History' -and (Test-Path -LiteralPath "$f.point")){Add-HistoryFile "$f.point" "$section/$stem.sav.point"}
        if($section -eq 'History' -and $meta[2] -ceq "$stem.sav" -and (Test-Path -LiteralPath "$sourceDir/$stem.png")){
            Add-HistoryFile "$sourceDir/$stem.png" "$section/$stem.png"
        }
        Add-HistoryFile $f "$section/$stem.sav"
        Add-HistoryFile "$f.ok" "$section/$stem.sav.ok"
    }
}
$index=@("GT36 $local $hash")
foreach($entry in ($copies.Keys | Sort-Object)){
    $index+="$entry "+(Get-FileHash -LiteralPath $copies[$entry]).Hash
}
$index+=Get-RowDigest $index
if($import){
    if(Test-Path -LiteralPath "$folder/history.txt"){
        if(([IO.File]::ReadAllLines("$folder/history.txt") -join '|') -cne ($index -join '|')){throw 'Incomplete history package.'}
    }elseif($copies.Count -or (Test-Path -LiteralPath "$folder/Groups") -or (Test-Path -LiteralPath "$folder/History")){throw 'Missing history index.'}
}
$label='Galaxy4-'+$room.ToString('N').Substring(0,12)+'-P'+($seat+1)
$nameOnly=[DateTime]::Now.ToString('yyyyMMdd-HHmmssfff')+'-'+[Guid]::NewGuid().ToString('N').Substring(0,8)
if(!$import){
    $dest=Join-Path $root "GalaxyTransfers/$label-$nameOnly"
    $save=Join-Path $dest 'seat.sav'
    $journals=$dest
}else{
    $dest=Join-Path $root "save_files/$label"
    if((Test-Path -LiteralPath $dest) -or (Test-Path -LiteralPath (Join-Path $four "History/$local"))){throw 'This seat already exists. Import on an unused profile.'}
    $save=Join-Path $dest "$label.sav"
    $journals=$four
}
[void][IO.Directory]::CreateDirectory($dest)
[void][IO.Directory]::CreateDirectory($journals)
[IO.File]::Copy($file,$save,$false)
if((Get-FileHash -LiteralPath $save).Hash -ne $hash){throw 'Copy verification failed.'}
[IO.File]::WriteAllLines("$save.ok",[string[]]$record)
foreach($name in $ids.Keys){
    $i=[int]$name.Substring(33,1)
    $where=if($import){$save}else{'seat.sav'}
    $tmp=Join-Path $dest "$nameOnly-$i.tmp"
    [IO.File]::WriteAllLines($tmp,[string[]]@($keys[$i],$where,$ids[$name],$hash))
    [IO.File]::Move($tmp,(Join-Path $journals $name))
}
if($import){
    $history=Join-Path $four "History/$local"
    [void][IO.Directory]::CreateDirectory($history)
    [IO.File]::Copy($save,(Join-Path $history "$nameOnly.sav"),$false)
    [IO.File]::Copy("$save.ok",(Join-Path $history "$nameOnly.sav.ok"),$false)
}
foreach($entry in $copies.Keys){
    $parts=$entry.Split('/')
    $target=if($import){Join-Path $four "$($parts[0])/$local/$($parts[1])"}else{Join-Path $dest $entry}
    [void][IO.Directory]::CreateDirectory((Split-Path $target))
    [IO.File]::Copy($copies[$entry],$target,$false)
    if((Get-FileHash -LiteralPath $target).Hash -ne (Get-FileHash -LiteralPath $copies[$entry]).Hash){throw 'History verification failed.'}
}
if(!$import){[IO.File]::WriteAllLines("$dest/history.txt",[string[]]$index)}
Write-Output $dest
