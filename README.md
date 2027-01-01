# CS1_BuildAssist

A mod for Cities: Skylines 1 for those who build. The toolbar holds more icons, and roads sit in tabs of their own. While you draw, the length, the slope and the angles stand on the map. A ruler measures anything, and you choose what the map shows.

[Get it on the Steam Workshop](https://steamcommunity.com/sharedfiles/filedetails/?id=3863179808)

![BuildAssist](picture.png)

## What is here

This is the source code of version 1.2.0, the same that comes with the mod on the Workshop.

| Folder | What it holds |
| --- | --- |
| `src/BuildAssist` | The mod, in C# 3 |
| `tests` | What checks the mod, run by `test.ps1`. Some of it plays the mod in Unity and needs more than the game |
| `workshop` | What belongs to the Workshop page. `WORKSHOP.txt` has the text of the page |

Almost every file begins by telling what it is for. Good places to start: `Controller.cs` ties the parts together, `Toolbar.cs` and `RoadTabs.cs` hold the larger toolbar, and `Readouts.cs` and `Ruler.cs` the numbers on the map.

## Build it

You need the game and the C# compiler from .NET Framework 3.5.

```powershell
powershell -ExecutionPolicy Bypass -File .\build.ps1
```

If the game is not in `C:\Program Files (x86)\Steam`, add `-Game` with the path to the folder `Cities_Skylines`.

To use your own build, close the game and copy `bin\CS1_BuildAssist\CS1_BuildAssist.dll` to `%LOCALAPPDATA%\Colossal Order\Cities_Skylines\Addons\Mods\CS1_BuildAssist`. Then turn the copy from the Workshop off in Content Manager.

## How it was made

Most of the code was written with AI (Claude).

The ideas come from older mods: Yet Another Toolbar by sway, Better Road Toolbar and Sane Snapping Settings by Delta 5-1, Measure It! and Toggle It! by Keallu, Precision Engineering by Simie and No Problem Notifications by macsergey. Their code is not used.

If something here needs credit and does not have it, please open an issue.
