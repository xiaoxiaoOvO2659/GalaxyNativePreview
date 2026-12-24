# Reject new untranslated labels in the multiplayer panels at build time.
$catalog = Get-Content -LiteralPath "$PSScriptRoot/Locale.cs" -Raw
$missing = foreach ($file in 'ViewPanel','FourPanel','FourHistoryPanel','ChatPanel','ColonyPanel','PlayerNames','FourRoom','FourMap','StartMap','PrintCycle','SteamDiagnostics','Adaptive') {
    foreach ($line in [IO.File]::ReadLines("$PSScriptRoot/$file.cs")) {
        if ($line -notmatch '\b(Hit|Text|Caption|KeyButton|Band|Label|Button|T)\(') {continue}
        foreach ($match in [regex]::Matches($line,'"([^"\r\n]*[\u4e00-\u9fff][^"\r\n]*)"')) {
            $key = $match.Groups[1].Value.Trim()
            if (!$catalog.Contains('{"'+$key+'","')) {$key}
        }
    }
}
if ($missing) {throw ("Missing English UI text in Locale.cs: " + (($missing | Sort-Object -Unique) -join '|'))}