param(
    [Parameter(Mandatory)][string]$Tag,
    [Parameter(Mandatory)][string]$OutputDirectory
)
$ErrorActionPreference = 'Stop'
if ($Tag -cnotmatch '\Av(0|[1-9][0-9]{0,4})\.(0|[1-9][0-9]{0,4})\.(0|[1-9][0-9]{0,4})\z') {
    throw 'Expected a stable version tag such as v1.1.0.'
}
$version = $Tag.Substring(1)
foreach ($number in $version.Split('.')) {
    if ([int]$number -gt 65534) { throw 'Version components cannot exceed 65534.' }
}
$root = Split-Path -Parent $PSScriptRoot
$out = $ExecutionContext.SessionState.Path.GetUnresolvedProviderPathFromPSPath($OutputDirectory)
if (Test-Path -LiteralPath $out) { throw 'Specify a new output directory.' }

& (Join-Path $root 'build.ps1') -Version $version -Test
if ($LASTEXITCODE) { throw 'Build or test run failed.' }
$binary = Get-Item -LiteralPath (Join-Path $root 'Daymark.exe')
if ($binary.VersionInfo.ProductVersion -cne $version -or $binary.VersionInfo.FileVersion -cne "$version.0") {
    throw 'Windows executable version does not match release tag.'
}

$null = New-Item -ItemType Directory -Path $out
$exe = Join-Path $out 'Daymark.exe'
$zip = Join-Path $out "Daymark-$Tag-Windows.zip"
Copy-Item -LiteralPath $binary.FullName -Destination $exe
$license = Join-Path $root 'LICENSE'
$readme = Join-Path $out 'README.txt'
$utf8 = [Text.UTF8Encoding]::new($false)
$template = [IO.File]::ReadAllText((Join-Path $PSScriptRoot 'README.txt'))
[IO.File]::WriteAllText($readme, $template.Replace('{tag}', $Tag), [Text.UTF8Encoding]::new($true))
Compress-Archive -LiteralPath $exe,$license,$readme -DestinationPath $zip -CompressionLevel Optimal

$hashes = foreach ($path in $exe,$zip) {
    $hash = (Get-FileHash -LiteralPath $path -Algorithm SHA256).Hash.ToLowerInvariant()
    "$hash  $([IO.Path]::GetFileName($path))"
}
[IO.File]::WriteAllLines((Join-Path $out 'SHA256SUMS.txt'), [string[]]$hashes, $utf8)
$repository = if ($env:GITHUB_REPOSITORY) { $env:GITHUB_REPOSITORY } else { 'jiangfengw/Daymark' }
$template = [IO.File]::ReadAllText((Join-Path $PSScriptRoot 'NOTES.md'))
$notes = $template.Replace('{tag}', $Tag).Replace('{repo}', $repository)
[IO.File]::WriteAllText((Join-Path $out 'NOTES.md'), $notes, $utf8)
Write-Host "Packaged Daymark $Tag in $out"
