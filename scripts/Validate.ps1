<#
.SYNOPSIS
  Checks every mod under mods/ against the LocalExile-Mods rules and keeps mods.json in step with them.
.DESCRIPTION
  The checks follow LocalExile-Mods' AGENTS.md ("A mod") and its index validator, so a mod folder that passes here can be
  proposed there unchanged. Without -Write, mods.json must already match what this script would write.
  -Write regenerates mods.json, the index Waypoint reads to browse this repository.
  Runs on Windows PowerShell 5.1 and PowerShell 7.
#>
param([switch]$Write)

$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$problems = New-Object System.Collections.Generic.List[string]
$forbiddenExtensions = @('.dll', '.pdb', '.exe', '.zip', '.nupkg', '.so', '.dylib', '.msi', '.bat', '.cmd', '.ps1', '.sh', '.py')

function Field($manifest, [string]$name) {
    $property = $manifest.PSObject.Properties | Where-Object { $_.Name -ieq $name } | Select-Object -First 1
    if ($property) { return $property.Value }
    return $null
}

function Quote([string]$text) {
    return '"' + ($text -replace '\\', '\\' -replace '"', '\"') + '"'
}

function IsBuildOutput([string]$relativePath) {
    foreach ($part in ($relativePath -split '[/\\]')) { if ($part -cin 'bin', 'obj') { return $true } }
    return $false
}

$entries = @()
foreach ($folder in @(Get-ChildItem -LiteralPath (Join-Path $root 'mods') -Directory | Sort-Object Name)) {
    $id = $folder.Name
    $where = "mods/$id"
    if ($id -cnotmatch '^[a-z0-9][a-z0-9_.-]{0,127}$') { $problems.Add("${where}: the folder name is the mod's id, in lower case"); continue }
    $manifestPath = Join-Path $folder.FullName 'mod.json'
    if (-not (Test-Path -LiteralPath $manifestPath)) { $problems.Add("${where}: mod.json is missing"); continue }
    if (-not (Test-Path -LiteralPath (Join-Path $folder.FullName 'README.md'))) { $problems.Add("${where}: README.md is missing") }
    $manifest = Get-Content -LiteralPath $manifestPath -Raw -Encoding UTF8 | ConvertFrom-Json

    if ([string](Field $manifest 'id') -cne $id) { $problems.Add("${where}/mod.json: id is not the folder's name") }
    $version = [string](Field $manifest 'version')
    if ($version -notmatch '^\d+\.\d+\.\d+$') { $problems.Add("${where}/mod.json: version is not <major>.<minor>.<patch>") }
    $author = ([string](Field $manifest 'author')).Trim()
    if (-not $author) { $problems.Add("${where}/mod.json: author is missing") }
    elseif ($author -imatch '^(Claude|ChatGPT|GPT-?\d|Gemini|Copilot|OpenAI|Anthropic|LocalExile)$') {
        $problems.Add("${where}/mod.json: author must be the human author's name, not '$author'")
    }
    $description = ([string](Field $manifest 'description')).Trim()
    if (-not $description) { $problems.Add("${where}/mod.json: description is missing") }
    $clients = @(Field $manifest 'compatibleClientVersions' | Where-Object { $_ } | ForEach-Object { [string]$_ })
    if (-not $clients.Count) { $problems.Add("${where}/mod.json: compatibleClientVersions names no LocalExile version") }
    foreach ($client in $clients) {
        if ($client -notmatch '^\d+\.\d+\.\d+(-[0-9A-Za-z.-]+)?$') { $problems.Add("${where}/mod.json: '$client' is not a LocalExile version such as 0.9.1-beta") }
    }
    $leagues = Field $manifest 'leagues'
    if ($null -eq $leagues) { $leagues = 'all' }
    if ($leagues -isnot [string] -or $leagues -cnotin 'all', 'listed') { $problems.Add("${where}/mod.json: leagues is not ""all"" or ""listed"""); $leagues = 'all' }

    $files = @(Get-ChildItem -LiteralPath $folder.FullName -Recurse -File | Where-Object { -not (IsBuildOutput $_.FullName.Substring($folder.FullName.Length + 1)) })
    $bytes = [long]0
    foreach ($file in $files) { $bytes += $file.Length }
    if ($bytes -gt 50MB) { $problems.Add("${where}: $([Math]::Round($bytes / 1MB, 2)) MB, over the 50 MB limit") }
    $forbidden = @($files | Where-Object { $forbiddenExtensions -contains $_.Extension.ToLowerInvariant() })
    if ($forbidden.Count) { $problems.Add("${where}: binaries, scripts or Python files are not allowed in a mod folder ($($forbidden.Name -join ', '))") }

    $iconPath = Join-Path $folder.FullName 'icon.png'
    if (Test-Path -LiteralPath $iconPath) {
        $icon = [IO.File]::ReadAllBytes($iconPath)
        $isPng = $icon.Length -ge 24 -and $icon[0] -eq 0x89 -and $icon[1] -eq 0x50 -and $icon[2] -eq 0x4E -and $icon[3] -eq 0x47
        $width = if ($isPng) { ([int]$icon[16] -shl 24) -bor ([int]$icon[17] -shl 16) -bor ([int]$icon[18] -shl 8) -bor [int]$icon[19] } else { 0 }
        $height = if ($isPng) { ([int]$icon[20] -shl 24) -bor ([int]$icon[21] -shl 16) -bor ([int]$icon[22] -shl 8) -bor [int]$icon[23] } else { 0 }
        if (-not $isPng -or $icon.Length -gt 1MB -or $width -lt 1 -or $height -lt 1 -or $width -gt 1024 -or $height -gt 1024) {
            $problems.Add("${where}/icon.png: must be a PNG of at most 1 MB and 1024 pixels a side")
        }
    }

    $serverDir = Join-Path $folder.FullName 'Server'
    $clientDir = Join-Path $folder.FullName 'Client'
    $serverProjects = @(if (Test-Path -LiteralPath $serverDir) { Get-ChildItem -LiteralPath $serverDir -Filter '*.csproj' -File })
    $serverScripts = @(if (Test-Path -LiteralPath $serverDir) { Get-ChildItem -LiteralPath $serverDir -Filter '*.cs' -File })
    if (@(Get-ChildItem -LiteralPath $folder.FullName -Filter '*.csproj' -File).Count) { $problems.Add("${where}: the server project belongs in Server/") }
    if (-not ($serverProjects.Count + $serverScripts.Count)) { $problems.Add("${where}: server code must live in Server/ (Client/ for LECE code, the root for shared files)") }
    if ($serverProjects.Count -gt 1) { $problems.Add("${where}: more than one server project") }
    if ($serverProjects.Count -eq 1 -and $serverProjects[0].BaseName.ToLowerInvariant() -cne $id) { $problems.Add("${where}: the server project's name in lower case is not the id") }

    if (Test-Path -LiteralPath $clientDir) {
        $clientProjects = @(Get-ChildItem -LiteralPath $clientDir -Filter '*.csproj' -File)
        if ($clientProjects.Count -gt 1) { $problems.Add("${where}/Client: more than one client project") }
        if ($clientProjects.Count -eq 1 -and -not (Test-Path -LiteralPath (Join-Path $clientDir 'Directory.Build.props'))) {
            $problems.Add("${where}/Client: Directory.Build.props is required so the client project does not inherit server references")
        }
        foreach ($file in @(Get-ChildItem -LiteralPath $clientDir -Recurse -File -Include '*.cs', '*.csproj', '*.props' | Where-Object { -not (IsBuildOutput $_.FullName) })) {
            $content = Get-Content -LiteralPath $file.FullName -Raw -Encoding UTF8
            if ($content -match '(?i)[/\\]Server[/\\]') { $problems.Add("${where}/Client/$($file.Name): Client/ cannot reference Server/ (put shared files in the mod's root)") }
            if ($file.Extension -eq '.csproj' -and $content -match '(?i)(GameServer\.(Modding|Gateway|Core)|Modules[/\\]Core[/\\]Game)') {
                $problems.Add("${where}/Client/$($file.Name): the client project cannot reference LocalExile's server")
            }
        }
    }
    foreach ($file in @(if (Test-Path -LiteralPath $serverDir) { Get-ChildItem -LiteralPath $serverDir -Recurse -File -Include '*.cs', '*.csproj', '*.props' | Where-Object { -not (IsBuildOutput $_.FullName) } })) {
        $content = Get-Content -LiteralPath $file.FullName -Raw -Encoding UTF8
        if ($content -match '(?i)(\.\.[/\\]Client[/\\]|Include\s*=\s*"[^"]*Client[/\\])') { $problems.Add("${where}/Server/$($file.Name): Server/ cannot reference Client/") }
        if ($file.Extension -eq '.csproj' -and $content -match '(?i)LocalExile\.Client\.Sdk') { $problems.Add("${where}/Server/$($file.Name): the server project cannot reference LocalExile.Client.Sdk") }
    }

    $native = Field $manifest 'nativeClient'
    if ($native) {
        $payloadDir = [string](Field $native 'payloadDir')
        $patches = @(Field $native 'datPatches' | Where-Object { $_ })
        if ($patches.Count -and -not $payloadDir) { $problems.Add("${where}/mod.json: nativeClient brings client files: name their folder in payloadDir") }
        foreach ($patch in $patches) {
            if (-not (Test-Path -LiteralPath (Join-Path (Join-Path $folder.FullName $payloadDir) $patch))) { $problems.Add("${where}/mod.json: datPatches names $patch, which is not in $payloadDir/") }
        }
    }

    $depends = @(Field $manifest 'depends' | Where-Object { $_ } | ForEach-Object { [string]$_ })
    $kind = [string](Field $manifest 'kind')
    if (-not $kind) { $kind = 'feature' }
    $fields = [ordered]@{
        id                       = Quote $id
        name                     = Quote $(if (Field $manifest 'name') { [string](Field $manifest 'name') } else { $id })
        description              = Quote $description
        author                   = Quote $author
        version                  = Quote $version
        compatibleClientVersions = '[' + (($clients | ForEach-Object { Quote $_ }) -join ', ') + ']'
        kind                     = Quote $kind.ToLowerInvariant()
        type                     = Quote $(if ($serverProjects.Count) { 'project' } else { 'script' })
        path                     = Quote $where
        depends                  = '[' + (($depends | ForEach-Object { Quote $_ }) -join ', ') + ']'
        leagues                  = Quote $leagues
        settings                 = $(if (Test-Path -LiteralPath (Join-Path $folder.FullName 'settings.json')) { 'true' } else { 'false' })
    }
    $entries += '    { ' + (($fields.Keys | ForEach-Object { "$(Quote $_): $($fields[$_])" }) -join ', ') + ' }'
}

if ($problems.Count) {
    $problems | ForEach-Object { Write-Host "error: $_" }
    exit 1
}

$index = Join-Path $root 'mods.json'
$json = "{`n  `"version`": 1,`n  `"mods`": [`n" + ($entries -join ",`n") + "`n  ]`n}`n"
if ($Write) {
    [IO.File]::WriteAllText($index, $json, (New-Object Text.UTF8Encoding $false))
    Write-Host "wrote mods.json ($($entries.Count) mods)"
    exit 0
}
$current = if (Test-Path -LiteralPath $index) { [IO.File]::ReadAllText($index).Replace("`r`n", "`n") } else { '' }
if ($current -cne $json) {
    Write-Host 'error: mods.json is out of date; run ./scripts/Validate.ps1 -Write'
    exit 1
}
Write-Host "validated $($entries.Count) mods"
