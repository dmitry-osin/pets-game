# Run from PowerShell 7. Use a distinct guest for each renderer.
param([Parameter(Mandatory)][string]$Release, [switch]$Compatibility)
$ErrorActionPreference = 'Stop'
if ($PSVersionTable.PSVersion.Major -lt 7) { throw 'Use PowerShell 7' }
$active = wsb.exe list --raw | ConvertFrom-Json
if ($LASTEXITCODE -or !$active -or $active.WindowsSandboxEnvironments.Count) { throw 'Expected an idle Sandbox host' }
$source = (Resolve-Path -LiteralPath $Release).Path
$files = Get-ChildItem -LiteralPath $source -Force -File -Recurse
if (!(Test-Path "$source\Pets.pck") -or !(Test-Path "$source\Pets.exe") -or
    ($files | Where-Object { $_.Name -match 'world\.json|override\.cfg|project\.godot|\.gd$|\.cs$' })) {
    throw 'Select the clean Windows release'
}
$base = (New-Item -ItemType Directory -Path (Join-Path $env:TEMP ('Pets-offline-'+[guid]::NewGuid()))).FullName
$stage = (New-Item -ItemType Directory -Path "$base\in").FullName
$out = (New-Item -ItemType Directory -Path "$base\out").FullName
Write-Output $base
$probe = Get-Content -LiteralPath "$PSScriptRoot\guest.ps1" -Raw
# Quote the local guest commands for the WSB command-line client.
$probe = $probe.Replace('"','\"')
if ($Compatibility) { New-Item -ItemType File -Path "$stage\compat" | Out-Null }
$files | ForEach-Object {
    @{path=[IO.Path]::GetRelativePath($source,$_.FullName); sha=(Get-FileHash -LiteralPath $_.FullName).Hash}
} | ConvertTo-Json | Set-Content -Encoding utf8 "$stage\manifest.json"
[IO.Compression.ZipFile]::CreateFromDirectory($source,"$stage\Pets.zip")
(Get-FileHash "$stage\Pets.zip").Hash
$config = @"
<Configuration>
<Networking>Disable</Networking><ClipboardRedirection>Disable</ClipboardRedirection>
<AudioInput>Disable</AudioInput><vGPU>Enable</vGPU><MemoryInMB>16384</MemoryInMB>
<MappedFolders>
<MappedFolder><HostFolder>$([Security.SecurityElement]::Escape($stage))</HostFolder><SandboxFolder>C:\Input</SandboxFolder><ReadOnly>true</ReadOnly></MappedFolder>
<MappedFolder><HostFolder>$([Security.SecurityElement]::Escape($out))</HostFolder><SandboxFolder>C:\Output</SandboxFolder><ReadOnly>false</ReadOnly></MappedFolder>
</MappedFolders>
</Configuration>
"@
$guest = [guid]::NewGuid().ToString()
$config | Set-Content "$base\offline.wsb"
wsb.exe start --id $guest --config $config --raw
if ($LASTEXITCODE) { throw 'Sandbox start failed' }
try {
    wsb.exe connect --id $guest
    if ($LASTEXITCODE) { throw 'Sandbox connect failed' }
    Start-Sleep -Seconds 6
    wsb.exe exec --id $guest -r ExistingLogin -c ('powershell.exe -NoProfile -WindowStyle Hidden -Command "' + $probe + '"') --raw
    if ($LASTEXITCODE) { throw 'Guest command failed' }
    $limit = (Get-Date).AddSeconds(210)
    while (!(Test-Path "$out\done.txt") -and (Get-Date) -lt $limit) { Start-Sleep -Seconds 2 }
    if (Test-Path "$out\status.txt") { Get-Content "$out\status.txt" }
    if (!(Test-Path "$out\done.txt")) { throw 'Sandbox timeout' }
    $result = Get-Content "$out\done.txt" -Raw
    if ($result.Trim() -ne 'PASS') { throw $result }
    Write-Output 'Check both guest images before accepting'
} finally {
    wsb.exe stop --id $guest
    wsb.exe list --raw
}
