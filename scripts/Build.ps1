param(
    [Parameter(Mandatory)][string]$LocalExileRoot,
    [string]$ClientSdkPath
)

# Builds the release zip as LocalExile-Mods' build-release.ps1 does: custombalance-<version>.zip holds exactly what goes
# into Mods/Binaries/custombalance/ (the root files, the Server/ scripts, the client assembly and client-assets/).
$ErrorActionPreference = 'Stop'
$repository = Split-Path -Parent $PSScriptRoot
$id = 'custombalance'
$source = Join-Path $repository "mods/$id"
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
$settings = Get-Content -LiteralPath (Join-Path $source 'settings.json') -Raw | ConvertFrom-Json
# Every category is a switch with a README section; a few settings tune one category (shown only while it is on).
$switches = @($settings.settings.PSObject.Properties | Where-Object { $_.Value.type -eq 'bool' })
$tuning = @($settings.settings.PSObject.Properties | Where-Object { $_.Value.type -ne 'bool' })
if ($switches.Count -eq 0 -or @($tuning | Where-Object { -not $_.Value.when }).Count -ne 0) {
    throw 'Expected boolean configuration categories, and a "when" switch on every other setting.'
}
$readme = Get-Content -LiteralPath (Join-Path $source 'README.md') -Raw
foreach ($switch in $switches) {
    if ($readme -notmatch ('(?m)^## ' + [regex]::Escape($switch.Value.label) + '\r?$')) {
        throw "mods/$id/README.md is missing a section for $($switch.Value.label)."
    }
}

$dist = Join-Path $repository 'dist'
$stage = Join-Path $dist ('stage-' + [guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Force $stage | Out-Null

dotnet build (Join-Path $PSScriptRoot 'Server.Check.csproj') -c Release --no-incremental "-p:LocalExileRoot=$LocalExileRoot"
if ($LASTEXITCODE -ne 0) { throw 'Server API check failed.' }

$clientBuild = Join-Path $dist ('client-' + [guid]::NewGuid().ToString('N'))
dotnet build (Join-Path $source 'Client/CustomBalance.Client.csproj') -c Release "-p:ClientSdkDll=$ClientSdkPath" "-p:ModClientOutput=$clientBuild/"
if ($LASTEXITCODE -ne 0) { throw 'Client build failed.' }

Get-ChildItem -LiteralPath $source -Force | Where-Object { $_.Name -notin 'README.md', 'bin', 'obj', 'Client', 'Server', 'tests' } |
    Copy-Item -Destination $stage -Recurse
foreach ($script in Get-ChildItem -LiteralPath (Join-Path $source 'Server') -File -Filter '*.cs') {
    if (Test-Path -LiteralPath (Join-Path $stage $script.Name)) { throw "mods/$id has $($script.Name) in both its root and Server/." }
    Copy-Item -LiteralPath $script.FullName -Destination $stage
}
Copy-Item -LiteralPath (Join-Path $clientBuild $manifest.nativeClient.assembly) -Destination $stage

$archive = Join-Path $dist "$id-$($manifest.version).zip"
Compress-Archive -Path (Join-Path $stage '*') -DestinationPath $archive -Force
Remove-Item -LiteralPath $stage, $clientBuild -Recurse -Force
$hash = (Get-FileHash -LiteralPath $archive -Algorithm SHA256).Hash.ToLowerInvariant()
"$hash  $(Split-Path -Leaf $archive)" | Set-Content -LiteralPath "$archive.sha256" -Encoding ascii
Write-Output $archive
