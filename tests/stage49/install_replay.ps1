# Install beside a dedicated review package, keeping the previous direct link for rollback.
param([Parameter(Mandatory)][string]$Build)
$ErrorActionPreference = 'Stop'
$Build = (Get-Item -LiteralPath $Build).FullName
$base = Split-Path -Parent $Build
$backup = Join-Path $base 'Day15-backup'
$launcher = Join-Path $base 'replay_change.py'
$python = (Get-Command pythonw.exe -CommandType Application | Select-Object -First 1).Source
$desktop = [Environment]::GetFolderPath('DesktopDirectory')
$label = 'Перед превращением 0.3'
$link = Join-Path $desktop "$label.lnk"
$old = Join-Path $base 'original.lnk'
$stage = Join-Path $base 'replay.lnk'
$exe = Join-Path $Build 'Pets.exe'
foreach ($file in @($exe, "$Build/Pets.pck", "$backup/world.json", $python)) {
    if (!(Test-Path -LiteralPath $file -PathType Leaf)) { throw "Missing $file" }
}
foreach ($file in @($launcher, $stage, $old, "$Build/override.cfg")) {
    if (Test-Path -LiteralPath $file) { throw "Already exists $file" }
}
$folder = (New-Object -ComObject Shell.Application).NameSpace($desktop)
$replace = Test-Path -LiteralPath $link
if ($replace) {
    $current = $folder.ParseName("$label.lnk").GetLink
    if ($current.Path -ne $exe -or $current.Arguments) { throw 'Unrelated shortcut' }
}
[IO.File]::Copy((Join-Path $PSScriptRoot 'replay_change.py'), $launcher)
$shell = New-Object -ComObject WScript.Shell
$shortcut = $shell.CreateShortcut($stage)
$shortcut.TargetPath = $python
$shortcut.Arguments = '-I -B "{0}" "{1}" "{2}"' -f $launcher, $Build, $backup
$shortcut.WorkingDirectory = $Build
$shortcut.IconLocation = "$exe,0"
$shortcut.Description = 'Каждый запуск начинает 15-й день до выбора веточки'
$shortcut.Save()
$saved = $shell.CreateShortcut($stage)
if ($saved.TargetPath -ne $python -or $saved.Arguments -ne $shortcut.Arguments) {
    throw 'Invalid replay link'
}
if ($replace) {
    [IO.File]::Replace($stage, $link, $old)
} else {
    [IO.File]::Move($stage, $link)
}
Write-Output $link
