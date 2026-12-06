param([string]$Destination = (Join-Path $PSScriptRoot '../.sdk/dalamud-26-12-02-02'))
$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest
$Destination = [IO.Path]::GetFullPath($Destination)
$cache = Split-Path $Destination -Parent
New-Item -ItemType Directory -Force -Path $cache, $Destination | Out-Null

function Get-VerifiedFile([string]$Url, [string]$Path, [string]$Sha256) {
    if (!(Test-Path -LiteralPath $Path) -or (Get-FileHash -LiteralPath $Path -Algorithm SHA256).Hash -ne $Sha256) {
        Invoke-WebRequest -Uri $Url -OutFile $Path
    }
    if ((Get-FileHash -LiteralPath $Path -Algorithm SHA256).Hash -ne $Sha256) {
        throw "SHA256 mismatch: $Url"
    }
}

# Published upstream assets; hashes checked against GitHub release asset digests.
$archive = Join-Path $cache 'dalamud-26-12-02-02.7z'
Get-VerifiedFile 'https://github.com/Dalamud-DailyRoutines/Dalamud/releases/download/26-12-02-02/latest.7z' $archive '339f989b8a0de65da671761dc3a88b583012df47040fef76d22645591c520747'
$extractor = Join-Path $cache '7zr-26.05.exe'
Get-VerifiedFile 'https://github.com/ip7z/7zip/releases/download/26.05/7zr.exe' $extractor '9bf582b894dfa665f852d7e9112b02290a1c303c2d95a21fcdc41ffcb03143b7'
& $extractor x $archive "-o$Destination" -y -bso0
if ($LASTEXITCODE -ne 0) { throw 'Dalamud reference extraction failed.' }
if ((Get-FileHash -LiteralPath (Join-Path $Destination 'Dalamud.dll') -Algorithm SHA256).Hash -ne 'EDA68E3F5214409E5A1E69FF190DA3CA6D3929ECA10DD90B61846341E86AD751') {
    throw 'Unexpected Dalamud.dll after extraction.'
}
Write-Host "Dalamud API 15 references: $Destination"
