# Builds and tests, then copies the mod to the game's local mods folder. Close the game first.
$ErrorActionPreference = 'Stop'
if (Get-Process Cities -ErrorAction SilentlyContinue) { throw 'Close Cities: Skylines first.' }
& "$PSScriptRoot\build.ps1"
& powershell -NoProfile -ExecutionPolicy Bypass -File "$PSScriptRoot\test.ps1"
if ($LASTEXITCODE -ne 0) { throw 'The tests failed. Nothing was installed.' }
# The tests take a while, and the game may have been started since. It loads a mod again when its file changes.
if (Get-Process Cities -ErrorAction SilentlyContinue) { throw 'Close Cities: Skylines first. Nothing was installed.' }
$source = "$PSScriptRoot\bin\CS1_BuildAssist\CS1_BuildAssist.dll"
# See Copy in src\BuildAssist\Mod.cs.
$shared = 'C:\Program Files (x86)\Steam\steamapps\workshop\content\255710\3863179808\CS1_BuildAssist.dll'
if ((Test-Path $shared) -and [Reflection.AssemblyName]::GetAssemblyName($shared).Version -eq [Reflection.AssemblyName]::GetAssemblyName($source).Version) {
    throw 'The copy from the Workshop has the same version, so the game would leave this one out. Nothing was installed.'
}
$target = Join-Path $env:LOCALAPPDATA 'Colossal Order\Cities_Skylines\Addons\Mods\CS1_BuildAssist\CS1_BuildAssist.dll'
New-Item -ItemType Directory -Force (Split-Path $target) | Out-Null
Copy-Item $source $target -Force
if ((Get-FileHash $source).Hash -ne (Get-FileHash $target).Hash) { throw "$target differs from the build." }
Write-Output "INSTALLED $target"
