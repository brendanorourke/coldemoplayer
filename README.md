compLexity Demo Player is the official Counter-Strike demo player of compLexity Gaming.

## Building on current Windows systems

The desktop application targets the full .NET Framework 4.8. Restore and build it with a current Visual Studio/MSBuild installation:

```powershell
msbuild ".\compLexity Demo Player.sln" /restore /p:Configuration=Release
```

The reference-assemblies package is restored automatically, so a separately installed .NET Framework 4.8 developer/targeting pack is not required. Runtime configuration, icons, overviews, and previews are copied alongside the executable in `compLexity Demo Player\bin\Release`.

## Steam CS 1.6 playback

Steam's `libraryfolders.vdf` and AppID 10 manifest are used to locate Half-Life/Counter-Strike, including installs in a secondary Steam library. A manually selected `hl.exe` in Options > Preferences remains authoritative. Old Counter-Strike network protocols 43–46 are fully converted to protocol 48 before a uniquely named temporary demo and config are staged in the game folder; both files are removed after playback or a launch failure.

Features of note:

    * Play any 1.0 to 1.6 demo with the current version of 1.6.
    * Detailed demo analysis: view events, player information, scores and player network statistics.
    * A built-in server browser to assist in monitoring and joining HLTV and SourceTV servers. Includes scraping of Gotfrag's scoreboard page. 

Playback of demos from games other than Counter-Strike is also supported:

Steam, Half-Life engine

    * Counter-Strike
    * Team Fortress Classic
    * Day of Defeat
    * Deathmatch Classic
    * Half-Life: Opposing Force
    * Ricochet
    * Half-Life
    * Counter-Strike: Condition Zero
    * Counter-Strike: Condition Zero Deleted Scenes
    * Half-Life: Blue Shift 

Steam, Source engine

    * Half-Life 2
    * Counter-Strike: Source
    * Half-Life: Source
    * Day of Defeat: Source
    * Half-Life 2: Lost Coast
    * Half-Life: Source Deathmatch
    * Half-Life 2: Episode One
    * Portal
    * Team Fortress 2
    * Garry's Mod
    * Left 4 Dead 

Pre-Steam

    * Half-Life and all mods (Half-Life engine version 1.0.0.4 and later). 
