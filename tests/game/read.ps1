# Reads the game's own roads for the tests. Takes about 15 seconds and needs Python. Nothing from the game is kept outside bin.
param([string]$Game = 'C:\Program Files (x86)\Steam\steamapps\common\Cities_Skylines')
$ErrorActionPreference = 'Stop'
$root = Split-Path (Split-Path $PSScriptRoot)
$work = "$root\bin\game"
New-Item -ItemType Directory -Force $work | Out-Null
& (Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v3.5\csc.exe') /nologo /optimize+ "/out:$work\Fields.exe" "$PSScriptRoot\Fields.cs"
if ($LASTEXITCODE -ne 0) { throw 'Fields.cs did not build.' }
& "$work\Fields.exe" "$Game\Cities_Data\Managed" "$work\fields.txt"
if ($LASTEXITCODE -ne 0) { throw 'The fields could not be read.' }
& python "$PSScriptRoot\roads.py" "$Game\Cities_Data" $work
exit $LASTEXITCODE
