# Runs the checks that need no game to run. The real roads are read from the game's files the first time and kept in bin.
param([string]$Game = 'C:\Program Files (x86)\Steam\steamapps\common\Cities_Skylines')
$ErrorActionPreference = 'Stop'
$csc = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v3.5\csc.exe'
$bin = "$PSScriptRoot\bin"
$s = "$PSScriptRoot\src\BuildAssist"
New-Item -ItemType Directory -Force $bin | Out-Null
if (-not (Test-Path "$bin\game\roads.txt")) {
    & powershell -NoProfile -ExecutionPolicy Bypass -File "$PSScriptRoot\tests\game\read.ps1" -Game $Game
    if ($LASTEXITCODE -ne 0) { throw 'The roads could not be read from the game.' }
}
& $csc /nologo /optimize+ /warn:4 "/out:$bin\Tests.exe" "$s\RoadSort.cs" "$s\Snaps.cs" "$s\Layout.cs" "$s\Settings.cs" "$s\Look.cs" "$s\Geometry.cs" "$s\Numbers.cs" "$PSScriptRoot\tests\Tests.cs"
if ($LASTEXITCODE -ne 0) { throw 'The tests did not build.' }
& "$bin\Tests.exe" "$bin\game\roads.txt"
exit $LASTEXITCODE
