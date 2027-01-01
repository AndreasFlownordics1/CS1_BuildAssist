# Runs the mod on the game's own toolbar in the Unity 5.6.7 editor, without the game. The toolbar's code, pictures and roads are read
# from the game's files. The tests click through it with a mouse of their own and save pictures in bin\bench-<test>-<screen>\Out.
# Each test and screen has its own project, so several run at the same time. Everything from the game stays in bin.
param([string]$Tests = 'plain toolbar back roads window measure steps ruler view findit rico', [string]$Screens = '3840x1933 1920x1080', [string]$Unity = 'C:\Program Files\Unity\Editor\Unity.exe',
    [string]$Game = 'C:\Program Files (x86)\Steam\steamapps\common\Cities_Skylines', [int]$AtOnce = 8)
$ErrorActionPreference = 'Stop'
$root = (Resolve-Path "$PSScriptRoot\..\..").Path
$managed = "$Game\Cities_Data\Managed"
$code = "$root\bin\bench-code"
$csc = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v3.5\csc.exe'
New-Item -ItemType Directory -Force $code | Out-Null

# The copy of the game's code is only made again after a change. A new file makes Unity import it again.
$made = Get-Item "$code\CitiesGame.dll" -ErrorAction SilentlyContinue
if (-not $made -or (Get-Item "$PSScriptRoot\Patch.cs", "$managed\Assembly-CSharp.dll" | Where-Object { $_.LastWriteTime -gt $made.LastWriteTime })) {
    Copy-Item (Join-Path (Split-Path $Unity) 'Data\Managed\Mono.Cecil.dll') $code -Force
    & $csc /nologo /warn:4 "/reference:$code\Mono.Cecil.dll" "/out:$code\Patch.exe" "$PSScriptRoot\Patch.cs"
    if ($LASTEXITCODE -ne 0) { throw 'Patch.cs did not build.' }
    & "$code\Patch.exe" $managed $code
    if ($LASTEXITCODE -ne 0) { throw 'The game''s code could not be copied.' }
    Copy-Item "$managed\ICities.dll", "$managed\ICSharpCode.SharpZipLib.dll", "$managed\PopsApiWrapper.dll" $code -Force
}
# These tests run another player's mod together with this one. They use the ones from the Workshop that are on this computer.
$workshop = "$Game\..\..\workshop\content\255710"
$guests = @{
    findit = "$workshop\2133885971\*.dll", "$workshop\2040656402\CitiesHarmony.Harmony.dll"
    rico = "$workshop\2016920607\*.dll", "$workshop\2040656402\CitiesHarmony.Harmony.dll"
}
foreach ($guest in @($guests.Keys)) {
    if ($Tests -split ' ' -notcontains $guest) { continue }
    if ($guests[$guest] | Where-Object { -not (Test-Path $_) }) {
        Write-Output "The test $guest was left out, because that mod or Harmony is not on this computer."
        $Tests = ($Tests -split ' ' | Where-Object { $_ -ne $guest }) -join ' '
        continue
    }
    New-Item -ItemType Directory -Force "$code\$guest" | Out-Null
    & "$code\Patch.exe" $managed "$code\$guest" (Get-Item $guests[$guest]).FullName
    if ($LASTEXITCODE -ne 0) { throw "The mod for $guest could not be copied." }
}
$libraries = 'CitiesGame.dll', 'CitiesGame-firstpass.dll', 'ColossalManaged.dll', 'ICities.dll', 'ICSharpCode.SharpZipLib.dll', 'PopsApiWrapper.dll'
$bench = Get-ChildItem "$PSScriptRoot\*.cs" -Exclude Patch.cs

# A mistake in the code is found here in a second, and not after Unity has started.
$references = @($libraries[0..3] | ForEach-Object { "/reference:$code\$_" }) + "/reference:$(Join-Path (Split-Path $Unity) 'Data\Managed\UnityEngine.dll')" + "/reference:$(Join-Path (Split-Path $Unity) 'Data\Managed\UnityEditor.dll')"
& $csc /nologo /target:library /define:UNITY_EDITOR /nowarn:1701,0649,0169 $references "/out:$code\Check.dll" (Get-ChildItem "$root\src\BuildAssist\*.cs").FullName $bench.FullName
if ($LASTEXITCODE -ne 0) { throw 'The test did not build.' }

$started = New-Object Collections.ArrayList
# Unity reads every file in the project the first time, and again after a change in Patch.cs. That takes a minute or two more.
function Wait-Until([scriptblock]$Done) {
    while (-not (& $Done)) {
        foreach ($r in $started) { if (-not $r.Process.HasExited -and ((Get-Date) - $r.Since).TotalSeconds -gt 240) { $r.Process.Kill(); $r.Late = $true } }
        Start-Sleep -Milliseconds 200
    }
}

$runs = foreach ($test in $Tests -split ' ') { foreach ($screen in $Screens -split ' ') {
    # The game without the mod is only there to compare with, so one screen is enough.
    if ($test -eq 'plain' -and $screen -ne ($Screens -split ' ')[-1]) { continue }
    $project = "$root\bin\bench-$test-$screen"
    New-Item -ItemType Directory -Force "$project\Assets\Mod", "$project\Assets\Bench", "$project\Assets\Plugins", "$project\Assets\Fonts", "$project\Files\Locale", "$project\Out" | Out-Null
    if (-not (Test-Path "$project\Assets\Fonts\OpenSans.ttf")) {
        python "$PSScriptRoot\fonts.py" $Game "$project\Assets\Fonts"
        if ($LASTEXITCODE -ne 0) { throw 'The game''s fonts were not found.' }
    }
    Copy-Item ($libraries | ForEach-Object { "$code\$_" }) "$project\Assets\Plugins" -Force
    if ($guests.ContainsKey($test)) { Copy-Item "$code\$test\*.dll" "$project\Assets\Plugins" -Force }
    Copy-Item "$Game\Files\Locale\en.locale" "$project\Files\Locale" -Force
    Copy-Item "$root\src\BuildAssist\*.cs" "$project\Assets\Mod" -Force
    Copy-Item ($bench.FullName + (Get-ChildItem "$PSScriptRoot\*.shader").FullName) "$project\Assets\Bench" -Force
    Set-Content "$project\setup.txt" $screen, $Game, $test -Encoding utf8
    # Settings from the last run, both the game's and those another mod has saved in the project. The test starts as a new player.
    Remove-Item "$project\test.txt", "$project\snapshot.txt", "$project\*.xml", "$project\Out\*.png", "$project\Data" -Recurse -ErrorAction SilentlyContinue
    # With more of them they all get so slow that some run out of time.
    Wait-Until { @($started | Where-Object { -not $_.Process.HasExited }).Count -lt $AtOnce }
    $process = Start-Process $Unity -ArgumentList "-batchmode -projectPath `"$project`" -executeMethod Bench.BenchTest.Run -logFile `"$project\test.log`"" -PassThru
    # Windows only remembers how it ended for those who hold on to it.
    $null = $process.Handle
    $run = [pscustomobject]@{ Name = "$test $screen"; Project = $project; Process = $process; Since = Get-Date; Late = $false }
    $null = $started.Add($run)
    $run
} }
$bad = 0
foreach ($run in $runs) {
    Wait-Until { $run.Process.HasExited }
    if ($run.Late) { Write-Output "$($run.Name): Unity took too long and was stopped."; $bad++; continue }
    if (-not (Test-Path "$($run.Project)\test.txt")) {
        Write-Output "$($run.Name): no result, see $($run.Project)\test.log"
        Select-String -Path "$($run.Project)\test.log" -Pattern 'error CS' | ForEach-Object { $_.Line } | Select-Object -Unique
        $bad++; continue
    }
    Write-Output "== $($run.Name)"
    Get-Content "$($run.Project)\test.txt" -Encoding utf8
    if ($run.Process.ExitCode -ne 0) { $bad++ }
}

# Before it starts, the mod must not have changed anything but how fast the toolbar is filled.
$screen = ($Screens -split ' ')[-1]
$plain = "$root\bin\bench-plain-$screen\snapshot.txt"
$filled = "$root\bin\bench-back-$screen\snapshot.txt"
if ($Tests -match 'plain' -and $Tests -match 'back' -and (Test-Path $plain) -and (Test-Path $filled)) {
    $a = [IO.File]::ReadAllLines($plain); $b = [IO.File]::ReadAllLines($filled)
    $other = @(for ($i = 0; $i -lt [Math]::Max($a.Length, $b.Length); $i++) { if ($a[$i] -cne $b[$i]) { $i } })
    if ($other.Count -eq 0) { Write-Output "== The toolbar the mod filled is the same as the game's, in all $($a.Length) parts." }
    else {
        $bad++
        Write-Output "== The toolbar the mod filled is not the game's in $($other.Count) of $($a.Length) parts:"
        foreach ($i in $other | Select-Object -First 8) {
            $x = "$($a[$i])" -split "`t"; $y = "$($b[$i])" -split "`t"
            Write-Output "  $($x[0]) $($y[0]): $((0..([Math]::Max($x.Length, $y.Length) - 1) | Where-Object { $_ -gt 0 -and $x[$_] -cne $y[$_] } | Select-Object -First 6 | ForEach-Object { "$($x[$_]) became $($y[$_])" }) -join ', ')"
        }
    }
}
exit $bad
