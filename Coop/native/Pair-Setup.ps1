#requires -Version 5.1
[CmdletBinding(DefaultParameterSetName = 'Fingerprint')]
param(
    [Parameter(Mandatory, ParameterSetName = 'Fingerprint')][string]$Save,
    [Parameter(Mandatory, ParameterSetName = 'Fingerprint')][string]$FingerprintPath,
    [Parameter(Mandatory, ParameterSetName = 'Bind')][string]$HostFingerprint,
    [Parameter(Mandatory, ParameterSetName = 'Bind')][string]$GuestFingerprint,
    [Parameter(Mandatory, ParameterSetName = 'Bind')][string]$Destination,
    [Parameter(ParameterSetName = 'Bind')][string]$TcpHostIPv4
)

$ErrorActionPreference = 'Stop'
function Write-NewLines([string]$Path, [string[]]$Lines) {
    $fullPath = $ExecutionContext.SessionState.Path.GetUnresolvedProviderPathFromPSPath($Path)
    $file = [IO.File]::Open($fullPath, [IO.FileMode]::CreateNew, [IO.FileAccess]::Write)
    try {
        $writer = New-Object IO.StreamWriter($file, [Text.Encoding]::ASCII)
        try { foreach ($line in $Lines) { $writer.WriteLine($line) } }
        finally { $writer.Dispose() }
    } finally { $file.Dispose() }
}

if ($PSCmdlet.ParameterSetName -eq 'Fingerprint') {
    $file = (Resolve-Path -LiteralPath $Save).Path
    $reader = New-Object IO.BinaryReader([IO.File]::OpenRead($file))
    try {
        $build = $reader.ReadUInt32()
        $length = $reader.ReadInt32()
        $version = $reader.ReadUInt32()
        if ($build -ne 766861 -or $version -ne 1 -or $length -le 0 -or $length -gt 1048576) {
            throw 'Select a Spaced Out save made by game build 766861.'
        }
        [void]$reader.ReadInt32()
        $info = [Text.Encoding]::UTF8.GetString($reader.ReadBytes($length)) | ConvertFrom-Json
        $colony = [guid]$info.colonyGuid
        if ($info.dlcIds -notcontains 'EXPANSION1_ID' -or $colony -eq [guid]::Empty) {
            throw 'The save lacks a Spaced Out colony identifier.'
        }
        $algorithm = [Security.Cryptography.SHA256]::Create()
        try {
            $reader.BaseStream.Position = 0
            $hash = [BitConverter]::ToString($algorithm.ComputeHash($reader.BaseStream)).Replace('-', '')
        } finally { $algorithm.Dispose() }
    } finally { $reader.Dispose() }
    Write-NewLines $FingerprintPath @("ONI-766861", [string]$colony, $hash)
    Write-Host "Save fingerprint written to $FingerprintPath. The fingerprint contains no save data."
    return
}

function Read-Fingerprint([string]$Path) {
    $lines = @(Get-Content -LiteralPath $Path)
    $colony = [guid]::Empty
    if ($lines.Count -ne 3 -or $lines[0] -cne 'ONI-766861' -or
        ![guid]::TryParse($lines[1], [ref]$colony) -or $colony -eq [guid]::Empty -or $lines[2] -notmatch '^[0-9A-F]{64}$') {
        throw "Invalid save fingerprint: $Path"
    }
    return @{ Colony = $colony; Hash = $lines[2] }
}

$hostInfo = Read-Fingerprint $HostFingerprint
$guestInfo = Read-Fingerprint $GuestFingerprint
if ($hostInfo.Colony -eq $guestInfo.Colony) { throw 'The two saves must be from distinct colonies.' }
if (Test-Path -LiteralPath $Destination) { throw 'Choose a new destination for the paired settings.' }
$session = [guid]::NewGuid()
if ($TcpHostIPv4) {
    $tcp = [Net.IPAddress]::None
    if (![Net.IPAddress]::TryParse($TcpHostIPv4, [ref]$tcp) -or $tcp.AddressFamily -ne [Net.Sockets.AddressFamily]::InterNetwork) {
        throw 'Enter the host IPv4 address on your private network.'
    }
    $ip = $tcp.GetAddressBytes()
    if (!($ip[0] -eq 127 -or $ip[0] -eq 10 -or ($ip[0] -eq 192 -and $ip[1] -eq 168) -or
        ($ip[0] -eq 172 -and $ip[1] -ge 16 -and $ip[1] -le 31) -or
        ($ip[0] -eq 100 -and $ip[1] -ge 64 -and $ip[1] -le 127))) {
        throw 'Use a private LAN or private VPN IPv4 address.'
    }
    $secretBytes = New-Object byte[] 32
    $rng = [Security.Cryptography.RandomNumberGenerator]::Create()
    try { $rng.GetBytes($secretBytes) }
    finally { $rng.Dispose() }
    $secret = [Convert]::ToBase64String($secretBytes)
    $TcpHostIPv4 = $tcp.ToString()
}
foreach ($role in 'host','guest') {
    $local = if ($role -eq 'host') { $hostInfo } else { $guestInfo }
    $remote = if ($role -eq 'host') { $guestInfo } else { $hostInfo }
    $folder = Join-Path $Destination $role
    [void][IO.Directory]::CreateDirectory($ExecutionContext.SessionState.Path.GetUnresolvedProviderPathFromPSPath($folder))
    Write-NewLines (Join-Path $folder 'native-pair.txt') @($role, [string]$session, [string]$local.Colony, [string]$remote.Colony, $local.Hash)
    if ($TcpHostIPv4) { Write-NewLines (Join-Path $folder 'native-room.txt') @($role, $TcpHostIPv4, $secret) }
}
Write-Host "Paired settings written to $Destination. Each player copies the files from their role folder into GalaxyNativePreview."
