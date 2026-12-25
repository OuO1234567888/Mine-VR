# Run against a fresh Windows x64 build. Extract and test the exact ZIP contents.
param([Parameter(Mandatory)][string]$BuildDirectory)
$ErrorActionPreference = 'Stop'
$build = (Resolve-Path -LiteralPath $BuildDirectory).Path
$target = Join-Path (Split-Path $build -Parent) ("check-" + [Guid]::NewGuid().ToString("N"))
New-Item -ItemType Directory -Path $target | Out-Null
$zip = Join-Path $target 'Mine-VR-Win64.zip'
$files = @(Get-ChildItem -LiteralPath $build | Where-Object {
    $_.Name -notmatch 'DoNotShip|BackUpThisFolder|\.pdb$|\.log$'
} | ForEach-Object { $_.Name })
foreach ($required in 'Mine-VR.exe','Mine-VR_Data','UnityPlayer.dll') {
    if ($required -notin $files) { throw "Missing $required in $build" }
}
& tar.exe -a -cf $zip -C $build -- @files
if ($LASTEXITCODE -ne 0) { throw 'ZIP creation failed' }
$extract = Join-Path $target 'extracted'
New-Item -ItemType Directory -Path $extract | Out-Null
& tar.exe -xf $zip -C $extract
if ($LASTEXITCODE -ne 0) { throw 'ZIP extraction failed' }
$log = Join-Path $target 'player.log'
$player = Start-Process -FilePath (Join-Path $extract 'Mine-VR.exe') -WorkingDirectory $extract -ArgumentList "-batchmode -mineCheck -logFile `"$log`"" -WindowStyle Hidden -PassThru
if (!$player.WaitForExit(150000)) {
    $player.Kill()
    throw "Player timed out. See $log"
}
if ($player.ExitCode -ne 0 -or !(Select-String -LiteralPath $log -SimpleMatch '[PlayerCheck] PASS' -Quiet)) {
    throw "Player check failed. See $log"
}
Get-FileHash -LiteralPath $zip -Algorithm SHA256
