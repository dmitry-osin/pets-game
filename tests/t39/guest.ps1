# Windows Sandbox guest only. The host exposes a read-only input and an empty output folder.
$ErrorActionPreference = 'Stop'
if ($env:USERNAME -ne 'WDAGUtilityAccount' -or !(Test-Path C:\Input\Pets.zip)) { throw 'Sandbox only' }
function Confirm-Isolation {
    $online = [Net.NetworkInformation.NetworkInterface]::GetAllNetworkInterfaces() | Where-Object {
        $_.NetworkInterfaceType -ne 'Loopback' -and $_.OperationalStatus -eq 'Up'
    }
    if ($online -or (Get-Command dotnet,godot -ErrorAction SilentlyContinue) -or
        (Test-Path 'C:\Program Files*\dotnet\sdk')) { throw 'Expected no network, Godot or SDK' }
}
try {
    Confirm-Isolation
    $world = "$env:APPDATA\Godot\app_userdata\*\world\world.json"
    if (Test-Path $world) { throw 'Expected clean profile' }
    Add-Type -AssemblyName System.Drawing,System.Windows.Forms
    Add-Type -AssemblyName System.IO.Compression.FileSystem
    [IO.Compression.ZipFile]::ExtractToDirectory('C:\Input\Pets.zip','C:\Game')
    $files = Get-ChildItem C:\Game -Recurse -File
    $manifest = Get-Content C:\Input\manifest.json -Encoding UTF8 -Raw | ConvertFrom-Json
    if ($files.Count -ne $manifest.Count) { throw 'Wrong file count' }
    foreach ($row in $manifest) {
        if ((Get-FileHash -LiteralPath (Join-Path 'C:\Game' $row.path)).Hash -ne $row.sha) { throw $row.path }
    }
    "Verified $($files.Count) files" | Set-Content C:\Output\status.txt
    $extra = if (Test-Path C:\Input\compat) {'--rendering-method gl_compatibility --rendering-driver opengl3'} else {''}
    foreach ($i in 1,2) {
        Confirm-Isolation
        $log = "C:\Output\game$i.log"
        $info = New-Object Diagnostics.ProcessStartInfo
        $info.FileName = 'C:\Game\Pets.exe'
        $info.WorkingDirectory = 'C:\Game'
        $info.Arguments = "$extra --max-fps 30 --quit-after 900 --log-file $log"
        $game = [Diagnostics.Process]::Start($info)
        $limit = (Get-Date).AddSeconds(65)
        while (!(Test-Path $world) -or !$game.MainWindowHandle) {
            if ($game.HasExited -or (Get-Date) -gt $limit) { throw 'No world or window' }
            Start-Sleep -Milliseconds 250
            $game.Refresh()
        }
        Start-Sleep -Seconds 4
        $bounds = [Windows.Forms.Screen]::PrimaryScreen.Bounds
        $image = New-Object Drawing.Bitmap($bounds.Width,$bounds.Height)
        $canvas = [Drawing.Graphics]::FromImage($image)
        # A reopened world can already exist while the second process is loading.
        $visible = $false
        for ($attempt=0; $attempt -lt 28 -and !$game.HasExited; $attempt++) {
            $canvas.CopyFromScreen(0,0,0,0,$image.Size)
            $colors = foreach ($x in 2..8) {
                foreach ($y in 2..8) {
                    $image.GetPixel([int]($x*$image.Width/10),[int]($y*$image.Height/10)).ToArgb()
                }
            }
            if (($colors | Sort-Object -Unique).Count -gt 12) { $visible = $true; break }
            Start-Sleep -Milliseconds 500
        }
        $image.Save("C:\Output\frame$i.png",[Drawing.Imaging.ImageFormat]::Png)
        $canvas.Dispose()
        $image.Dispose()
        if (!$game.WaitForExit(55000) -or $game.ExitCode -ne 0) { throw 'Game exit' }
        $text = Get-Content $log -Raw
        if ($text -notmatch 'PETS_READY' -or $text -match 'ERROR:|Exception|WARNING:') { throw 'Inspect engine log' }
        if (!$visible) { throw 'No visible scene' }
        $s = Get-Content $world -Raw -Encoding UTF8 | ConvertFrom-Json
        if ($s.Version -ne 23 -or !$s.ProfileId -or $s.Life.Phase -notin 0,1 -or $s.Life.Egg.Steps -ne 0) { throw 'Expected egg' }
        $key = @($s.ProfileId,$s.Life.Story,$s.Life.Egg,$s.Life.Color,$s.Life.Preferences) | ConvertTo-Json -Depth 8
        if ($i -eq 2 -and $key -ne $previous) { throw 'World changed' }
        $previous = $key
        Confirm-Isolation
        "$i OK version $($s.Version) revision $($s.Revision)" | Add-Content C:\Output\status.txt
    }
    'PASS' | Set-Content C:\Output\done.txt
} catch {
    $_ | Out-String | Set-Content C:\Output\done.txt
}
