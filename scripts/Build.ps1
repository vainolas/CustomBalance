param(
    [Parameter(Mandatory)][string]$LocalExileRoot,
    [string]$ClientSdkPath
)

$ErrorActionPreference = 'Stop'
$repository = Split-Path -Parent $PSScriptRoot
$source = Join-Path $repository 'src/CustomBalance'
$LocalExileRoot = (Resolve-Path -LiteralPath $LocalExileRoot).Path
if (-not $ClientSdkPath) {
    $ClientSdkPath = Join-Path $LocalExileRoot 'Client/nativemods-host/LocalExile.Client.Sdk.dll'
}
$ClientSdkPath = (Resolve-Path -LiteralPath $ClientSdkPath).Path

$release = Get-Content -LiteralPath (Join-Path $LocalExileRoot 'release.json') -Raw | ConvertFrom-Json
if ($release.commit -ne '4069a1d2c9633117458759676ef5ed8f7b8a3d65') {
    throw 'Build against the supported LocalExile 0.9.1-beta release.'
}
$manifest = Get-Content -LiteralPath (Join-Path $source 'mod.json') -Raw | ConvertFrom-Json
$clientManifest = Get-Content -LiteralPath (Join-Path $source 'Client/mod.json') -Raw | ConvertFrom-Json
$settings = Get-Content -LiteralPath (Join-Path $source 'settings.json') -Raw | ConvertFrom-Json
$switches = @($settings.settings.PSObject.Properties)
if ($manifest.id -ne $clientManifest.id -or $manifest.version -ne $clientManifest.version -or $clientManifest.depends) {
    throw 'The server and client manifests must describe the same release with separate dependencies.'
}
if ($manifest.version -notmatch '^\d+\.\d+\.\d+(?:-[a-zA-Z0-9.-]+)?$' -or
    $switches.Count -eq 0 -or @($switches | Where-Object { $_.Value.type -ne 'bool' }).Count -ne 0) {
    throw 'Expected a semantic version and boolean configuration categories.'
}
$readme = Get-Content -LiteralPath (Join-Path $repository 'README.md') -Raw
foreach ($switch in $switches) {
    if ($readme -notmatch ('(?m)^## ' + [regex]::Escape($switch.Value.label) + '\r?$')) {
        throw "The README is missing a section for $($switch.Value.label)."
    }
}

$dist = Join-Path $repository 'dist'
$stage = Join-Path $dist ('stage-' + [guid]::NewGuid().ToString('N'))
$server = Join-Path $stage 'Mods/Binaries/CustomBalance'
$client = Join-Path $stage 'Client/Mods/CustomBalance'
New-Item -ItemType Directory -Force $server, $client | Out-Null

dotnet build (Join-Path $PSScriptRoot 'Server.Check.csproj') -c Release "-p:LocalExileRoot=$LocalExileRoot"
if ($LASTEXITCODE -ne 0) { throw 'Server API check failed.' }

$clientBuild = Join-Path $stage 'client-build'
dotnet build (Join-Path $source 'Client/CustomBalance.Client.csproj') -c Release "-p:ClientSdkPath=$ClientSdkPath" -o $clientBuild
if ($LASTEXITCODE -ne 0) { throw 'Client build failed.' }

Get-ChildItem -LiteralPath $source -File -Filter '*.cs' | Copy-Item -Destination $server
Copy-Item -LiteralPath (Join-Path $source 'mod.json'), (Join-Path $source 'settings.json'), (Join-Path $source 'ranked-affixes.json'), (Join-Path $repository 'README.md') -Destination $server
Copy-Item -LiteralPath (Join-Path $source 'Client/mod.json') -Destination $client
Copy-Item -LiteralPath (Join-Path $source 'Client/patches') -Destination $client -Recurse
foreach ($name in 'CustomBalance.Client.dll', 'CustomBalance.Client.deps.json') {
    Copy-Item -LiteralPath (Join-Path $clientBuild $name) -Destination $client
}
Copy-Item -LiteralPath (Join-Path $repository 'LICENSE') -Destination $stage

$archive = Join-Path $dist "CustomBalance-v$($manifest.version).zip"
Compress-Archive -LiteralPath (Join-Path $stage 'Mods'), (Join-Path $stage 'Client'), (Join-Path $stage 'LICENSE') -DestinationPath $archive -Force
$hash = (Get-FileHash -LiteralPath $archive -Algorithm SHA256).Hash.ToLowerInvariant()
"$hash  $(Split-Path -Leaf $archive)" | Set-Content -LiteralPath "$archive.sha256" -Encoding ascii
Write-Output $archive
