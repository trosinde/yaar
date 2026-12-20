#Requires -Version 7.0
<#
.SYNOPSIS
  Checks what a release carries before it is published (OpenSpec change finish-yaar-deliverables, design D3).
.DESCRIPTION
  1. Names: every file in -Folder starts with yaar-, Yaar- or YaarManager-, or is one of the names Velopack or the
     checksums fix (RELEASES, releases.win.json, assets.win.json, SHA256SUMS.txt). A list of allowed names also finds
     a wrong name nobody thought of.
  2. Signer: every .exe in -Folder (the setup) and every file of -Binaries (YaarManager.exe, yaar.exe, Yaar.*.dll) is
     signed with the certificate -Certificate (build/signing/Yaar.cer). The signer is compared by thumbprint, not the
     status: a self-signed certificate is not trusted on the runner, so the status is never "Valid". The signature is
     read from the file itself, the same on Windows, Linux and macOS.
  With -Unsigned (pre-release without the signing secret) only the names are checked, and the script says so.
  The former name is not searched inside the files (design D4): the programs and the manual contain it on purpose.
  Exit codes: 0 everything matches, 1 a file has another name, another signer or none.
.EXAMPLE
  pwsh ./build/Test-ReleaseFiles.ps1 -Folder artifacts/release -Binaries artifacts/publish/yaar.exe, artifacts/package/YaarManager.exe -Certificate build/signing/Yaar.cer
.EXAMPLE
  pwsh ./build/Test-ReleaseFiles.ps1 -Folder artifacts/release -Unsigned
#>
[CmdletBinding()]
param(
    # The release folder: every file in it is published.
    [Parameter(Mandatory)] [string] $Folder,

    # Signed files that are not in the folder themselves (they are inside the setup and the zip).
    [string[]] $Binaries = @(),

    # The public part of the signing certificate.
    [string] $Certificate = (Join-Path $PSScriptRoot 'signing/Yaar.cer'),

    # Pre-release without the signing secret: check the names only.
    [switch] $Unsigned
)

$ErrorActionPreference = 'Stop'

$AllowedPrefix = '^(yaar-|Yaar-|YaarManager-)'
$AllowedNames = 'RELEASES', 'releases.win.json', 'assets.win.json', 'SHA256SUMS.txt'

# The thumbprint of the first signer of a Windows file (Authenticode), or $null when the file has no signature.
function Get-SignerThumbprint([string] $Path) {
    $bytes = [IO.File]::ReadAllBytes($Path)
    if ($bytes.Length -lt 64 -or $bytes[0] -ne 0x4D -or $bytes[1] -ne 0x5A) { throw "$Path is not a Windows program or library." }
    $pe = [BitConverter]::ToInt32($bytes, 0x3C)
    if ($pe -le 0 -or $pe + 24 -gt $bytes.Length -or [BitConverter]::ToUInt32($bytes, $pe) -ne 0x00004550) { throw "$Path has no PE header." }
    $optional = $pe + 24
    $magic = [BitConverter]::ToUInt16($bytes, $optional)
    $directories = switch ($magic) { 0x10B { $optional + 96 } 0x20B { $optional + 112 } default { throw "$Path has an unknown PE format." } }
    # Data directory 4: the certificate table; its address is a file offset.
    $offset = [BitConverter]::ToInt32($bytes, $directories + 4 * 8)
    $size = [BitConverter]::ToInt32($bytes, $directories + 4 * 8 + 4)
    if ($offset -le 0 -or $size -le 8 -or $offset + $size -gt $bytes.Length) { return $null }
    # WIN_CERTIFICATE: length (4), revision (2), type (2, 2 = PKCS#7), then the signature.
    $length = [BitConverter]::ToInt32($bytes, $offset)
    if ([BitConverter]::ToUInt16($bytes, $offset + 6) -ne 2 -or $length -le 8 -or $length -gt $size) { return $null }
    $cms = [Security.Cryptography.Pkcs.SignedCms]::new()
    $cms.Decode([byte[]]$bytes[($offset + 8)..($offset + $length - 1)])
    $signer = $cms.SignerInfos[0].Certificate
    if (-not $signer) { return $null }
    return $signer.Thumbprint
}

if (-not (Test-Path $Folder -PathType Container)) { throw "Release folder not found: $Folder" }
$problems = [Collections.Generic.List[string]]::new()

$files = @(Get-ChildItem $Folder -File | Sort-Object Name)
foreach ($file in $files) {
    if ($file.Name -cnotmatch $AllowedPrefix -and $file.Name -cnotin $AllowedNames) {
        $problems.Add("Name: $($file.Name) does not start with yaar-, Yaar- or YaarManager-.")
    }
}
Write-Host "Names: $($files.Count) files checked."

if ($Unsigned) {
    Write-Warning 'No signing certificate: the release is unsigned, only the names are checked.'
} else {
    if (-not (Test-Path $Certificate)) { throw "Certificate not found: $Certificate" }
    $expected = [Security.Cryptography.X509Certificates.X509Certificate2]::new((Resolve-Path $Certificate).Path)
    $signed = @($files | Where-Object Extension -eq '.exe' | ForEach-Object FullName) + @($Binaries)
    if ($signed.Count -eq 0) { $problems.Add('Signer: no signed file given.') }
    foreach ($path in $signed) {
        if (-not (Test-Path $path -PathType Leaf)) { $problems.Add("Signer: $path is missing."); continue }
        $name = Split-Path $path -Leaf
        $actual = Get-SignerThumbprint $path
        if (-not $actual) {
            $problems.Add("Signer: $name is not signed; expected $($expected.Subject) $($expected.Thumbprint).")
        } elseif ($actual -ne $expected.Thumbprint) {
            $problems.Add("Signer: $name is signed by $actual, expected $($expected.Subject) $($expected.Thumbprint) ($Certificate).")
        }
    }
    Write-Host "Signer: $($signed.Count) files checked against $($expected.Subject) $($expected.Thumbprint)."
}

if ($problems.Count -gt 0) {
    $problems | ForEach-Object { Write-Host "::error::$_" }
    Write-Error "The release carries $($problems.Count) wrong file(s); nothing is published." -ErrorAction Continue
    exit 1
}
Write-Host 'Release files: OK.'
exit 0
