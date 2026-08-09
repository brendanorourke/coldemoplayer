# Regression tests

This directory contains a package-free console test runner (apart from the build-only .NET Framework reference-assemblies package). It does not launch Counter-Strike and never writes to a Steam or Half-Life installation.

The runner validates:

- parsing `demos/itkvsn00bsT.dem` and its known CS 1.5 metadata;
- protocol 46 to protocol 48 conversion followed by a full re-parse;
- GoldSrc directory-entry offsets, lengths, duration, and frame counts;
- the installed `D:\SteamLibrary\steamapps\common\Half-Life\cstrike\maps\de_dust2.bsp` checksum when that file exists;
- split Steam-library discovery using disposable synthetic VDF/ACF fixtures;
- read-only discovery of the live `C:` Steam / `D:` Half-Life split when both expected paths exist; and
- exact-path lookup of a live 64-bit `Steam.exe` from the 32-bit regression runner, when Steam is running.

The live installation, map, and process checks report `SKIP` when their expected local prerequisites are absent. The Steam process check also reports the runner bitness and Steam PE architecture so the cross-architecture condition is visible in test output.

Build and run from a Visual Studio Developer PowerShell:

```powershell
msbuild .\tests\compLexity.DemoPlayer.RegressionTests.csproj /restore /p:Configuration=Release
.\tests\bin\Release\compLexity.DemoPlayer.RegressionTests.exe
```

The repository root is discovered automatically. It can also be passed as the first executable argument or supplied through `COLDEMOPLAYER_REPO_ROOT`.
