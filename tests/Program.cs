using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Text;
using System.Threading;
using compLexity_Demo_Player;

namespace compLexity_Demo_Player.RegressionTests
{
    internal static class Program
    {
        private const UInt32 ExpectedMapChecksum = 1159425449;
        private const Int32 ExpectedPlaybackFrames = 19723;
        private const Single ExpectedDuration = 1208.285f;

        private static Int32 passed;
        private static Int32 failed;
        private static Int32 skipped;
        private static String repositoryRoot;

        [STAThread]
        private static Int32 Main(String[] args)
        {
            try
            {
                repositoryRoot = FindRepositoryRoot(args);
                ConfigureApplicationState();

                Run("CS 1.5 demo metadata and directory", TestOriginalDemo);
                Run("CS 1.5 protocol 46 to 48 conversion", TestConversion);
                Run("Installed de_dust2 checksum (optional)", TestInstalledMapChecksum);
                Run("Split Steam library resolution", TestSplitSteamLibraryResolution);
                Run("Live split Steam library resolution (optional)", TestLiveSplitSteamLibraryResolution);
                Run("Architecture-safe exact Steam process lookup (optional)", TestLiveSteamProcessLookup);
            }
            catch (Exception exception)
            {
                failed++;
                Console.Error.WriteLine("[FAIL] Regression test setup");
                Console.Error.WriteLine(exception);
            }

            Console.WriteLine();
            Console.WriteLine("Result: {0} passed, {1} skipped, {2} failed", passed, skipped, failed);
            return failed == 0 ? 0 : 1;
        }

        private static void Run(String name, Action test)
        {
            try
            {
                test();
                passed++;
                Console.WriteLine("[PASS] " + name);
            }
            catch (SkipTestException exception)
            {
                skipped++;
                Console.WriteLine("[SKIP] {0}: {1}", name, exception.Message);
            }
            catch (Exception exception)
            {
                failed++;
                Console.Error.WriteLine("[FAIL] " + name);
                Console.Error.WriteLine(exception);
            }
        }

        private static void ConfigureApplicationState()
        {
            String applicationDataPath = Path.Combine(Path.GetTempPath(), "coldemoplayer-regression-settings");
            SetPrivateStaticProperty(typeof(Config), "ProgramExeFullPath", Assembly.GetExecutingAssembly().Location);
            SetPrivateStaticProperty(typeof(Config), "ProgramPath", Path.Combine(repositoryRoot, "bin"));
            SetPrivateStaticProperty(typeof(Config), "ProgramDataPath", applicationDataPath);

            ProgramSettings settings = new ProgramSettings();
            settings.PlaybackProgramOldCs = ProgramSettings.PlaybackProgram.Steam;
            settings.PlaybackRemoveShowscores = false;
            settings.PlaybackRemoveFtb = false;
            settings.PlaybackRemoveHltvAds = false;
            settings.PlaybackRemoveHltvSlowMotion = false;
            settings.PlaybackRemoveWeaponAnimations = false;
            SetPrivateStaticProperty(typeof(Config), "Settings", settings);

            GameManager.Initialise(Path.Combine(repositoryRoot, "bin", "config"));
        }

        private static void TestOriginalDemo()
        {
            String demoPath = Path.Combine(repositoryRoot, "demos", "itkvsn00bsT.dem");
            HalfLifeDemo demo = ReadDemo(demoPath);

            Equal(Demo.StatusEnum.Ok, demo.Status, "demo status");
            Equal((UInt32)5, demo.DemoProtocol, "demo protocol");
            Equal((UInt32)46, demo.NetworkProtocol, "network protocol");
            Equal("de_dust2", demo.MapName, "map name");
            Equal("cstrike", demo.GameFolderName, "game folder");
            Equal(ExpectedMapChecksum, demo.MapChecksum, "map checksum");
            Equal(2056, demo.BuildNumber, "engine build");
            Equal("iTk | Snakey", demo.RecorderName, "recorder name");
            Equal(Demo.Perspectives.Pov, demo.Perspective, "perspective");
            Equal(Demo.Engines.HalfLife, demo.Engine, "engine family");
            Near(ExpectedDuration, demo.DurationInSeconds, 0.01f, "duration");
            True(demo.Game != null, "Counter-Strike game metadata was not resolved");

            DemoFileLayout layout = ReadAndValidateLayout(demoPath, 46);
            Equal(ExpectedPlaybackFrames, layout.PlaybackFrames, "playback frame count");
            Near(ExpectedDuration, layout.PlaybackDuration, 0.01f, "directory playback duration");
        }

        private static void TestConversion()
        {
            String sourcePath = Path.Combine(repositoryRoot, "demos", "itkvsn00bsT.dem");
            String temporaryDirectory = CreateTemporaryDirectory();
            String convertedPath = Path.Combine(temporaryDirectory, "itkvsn00bsT-protocol48.dem");

            try
            {
                HalfLifeDemo sourceDemo = ReadDemo(sourcePath);
                WriteDemo(sourceDemo, convertedPath);

                True(File.Exists(convertedPath), "the converter did not create an output demo");
                DemoFileLayout layout = ReadAndValidateLayout(convertedPath, HalfLifeDemo.CurrentNetworkProtocol);
                True(layout.PlaybackFrames > 19000, "converted playback segment lost an implausible number of frames");

                HalfLifeDemo convertedDemo = ReadDemo(convertedPath);
                Equal(Demo.StatusEnum.Ok, convertedDemo.Status, "converted demo status");
                Equal((UInt32)5, convertedDemo.DemoProtocol, "converted demo protocol");
                Equal((UInt32)HalfLifeDemo.CurrentNetworkProtocol, convertedDemo.NetworkProtocol, "converted network protocol");
                Equal("de_dust2", convertedDemo.MapName, "converted map name");
                Equal("cstrike", convertedDemo.GameFolderName, "converted game folder");
                Equal(ExpectedMapChecksum, convertedDemo.MapChecksum, "converted map checksum");
                Equal("iTk | Snakey", convertedDemo.RecorderName, "converted recorder name");
                True(convertedDemo.DurationInSeconds > 1200.0f, "converted duration is unexpectedly short");
            }
            finally
            {
                DeleteTemporaryDirectory(temporaryDirectory);
            }
        }

        private static void TestInstalledMapChecksum()
        {
            const String mapPath = @"D:\SteamLibrary\steamapps\common\Half-Life\cstrike\maps\de_dust2.bsp";

            if (!File.Exists(mapPath))
            {
                throw new SkipTestException("map is not installed at " + mapPath);
            }

            Equal(ExpectedMapChecksum, HalfLifeMapChecksum.Calculate(mapPath), "installed map checksum");
        }

        private static void TestSplitSteamLibraryResolution()
        {
            String fixtureRoot = CreateTemporaryDirectory();

            try
            {
                String steamRoot = Path.Combine(fixtureRoot, "primary-steam-install");
                String secondaryLibrary = Path.Combine(fixtureRoot, "secondary-game-library");
                String steamApps = Path.Combine(steamRoot, "steamapps");
                String secondarySteamApps = Path.Combine(secondaryLibrary, "steamapps");
                String halfLifePath = Path.Combine(secondarySteamApps, "common", "Half-Life");
                String steamExePath = Path.Combine(steamRoot, "Steam.exe");
                String halfLifeExePath = Path.Combine(halfLifePath, "hl.exe");

                Directory.CreateDirectory(steamApps);
                Directory.CreateDirectory(halfLifePath);
                File.WriteAllText(steamExePath, "synthetic Steam fixture");
                File.WriteAllText(halfLifeExePath, "synthetic Half-Life fixture");

                String libraryFoldersVdf =
                    "\"libraryfolders\"\r\n" +
                    "{\r\n" +
                    "    \"0\" { \"path\" \"" + EscapeVdfPath(steamRoot) + "\" }\r\n" +
                    "    \"1\" { \"path\" \"" + EscapeVdfPath(secondaryLibrary) + "\" \"apps\" { \"10\" \"1\" } }\r\n" +
                    "}\r\n";
                File.WriteAllText(Path.Combine(steamApps, "libraryfolders.vdf"), libraryFoldersVdf);

                String appManifestVdf =
                    "\"AppState\"\r\n" +
                    "{\r\n" +
                    "    \"appid\" \"10\"\r\n" +
                    "    \"installdir\" \"Half-Life\"\r\n" +
                    "}\r\n";
                File.WriteAllText(Path.Combine(secondarySteamApps, "appmanifest_10.acf"), appManifestVdf);

                SteamGameInstallation installation = SteamLibraryResolver.FindGameInstallation(steamExePath, 10, "hl.exe");
                True(installation != null, "AppID 10 was not found in the secondary library");
                PathsEqual(secondaryLibrary, installation.LibraryPath, "resolved library path");
                PathsEqual(halfLifePath, installation.InstallPath, "resolved install path");
                PathsEqual(halfLifeExePath, installation.ExecutablePath, "resolved executable path");
                Equal("Half-Life", installation.InstallDirectoryName, "manifest install directory");
                True(!installation.UsesExplicitExecutablePath, "manifest discovery was incorrectly marked explicit");

                SteamGameInstallation halfLifeInstallation = SteamLibraryResolver.FindHalfLifeInstallation(steamExePath, null);
                PathsEqual(halfLifeExePath, halfLifeInstallation.ExecutablePath, "Half-Life convenience resolver path");

                SteamGameInstallation explicitInstallation = SteamLibraryResolver.FindHalfLifeInstallation(steamExePath, halfLifeExePath);
                True(explicitInstallation.UsesExplicitExecutablePath, "manual hl.exe override provenance was lost");
                PathsEqual(halfLifeExePath, explicitInstallation.ExecutablePath, "manual hl.exe override path");
            }
            finally
            {
                DeleteTemporaryDirectory(fixtureRoot);
            }
        }

        private static void TestLiveSplitSteamLibraryResolution()
        {
            const String steamExePath = @"C:\Program Files (x86)\Steam\steam.exe";
            const String halfLifeExePath = @"D:\SteamLibrary\steamapps\common\Half-Life\hl.exe";

            if (!File.Exists(steamExePath) || !File.Exists(halfLifeExePath))
            {
                throw new SkipTestException("the expected split Steam/Half-Life installation is not present");
            }

            SteamGameInstallation installation = SteamLibraryResolver.FindHalfLifeInstallation(steamExePath, null);
            True(installation != null, "the live Half-Life installation was not resolved");
            PathsEqual(Path.GetDirectoryName(halfLifeExePath), installation.InstallPath, "live Half-Life install path");
            PathsEqual(halfLifeExePath, installation.ExecutablePath, "live Half-Life executable path");
            True(!installation.UsesExplicitExecutablePath, "automatic live discovery was incorrectly marked explicit");
        }

        private static void TestLiveSteamProcessLookup()
        {
            const String steamExePath = @"C:\Program Files (x86)\Steam\steam.exe";

            if (!File.Exists(steamExePath))
            {
                throw new SkipTestException("Steam is not installed at " + steamExePath);
            }

            Process[] observedSteamProcesses = Process.GetProcessesByName("Steam");

            try
            {
                if (observedSteamProcesses.Length == 0)
                {
                    throw new SkipTestException("Steam is not currently running");
                }
            }
            finally
            {
                DisposeProcesses(observedSteamProcesses);
            }

            String steamImageMachine = ReadPortableExecutableMachine(steamExePath);

            Console.WriteLine(
                "       Runner process: {0}-bit; Steam image: {1}",
                Environment.Is64BitProcess ? 64 : 32,
                steamImageMachine);

            if (!Environment.Is64BitOperatingSystem)
            {
                throw new SkipTestException("a 64-bit operating system is required for the cross-architecture lookup test");
            }

            True(!Environment.Is64BitProcess, "the regression runner must execute as a 32-bit process on 64-bit Windows");

            if (!String.Equals(steamImageMachine, "x64 (0x8664)", StringComparison.Ordinal))
            {
                throw new SkipTestException("the installed Steam executable is not x64");
            }

            Process steamProcess = Common.FindProcess("Steam", steamExePath);

            if (steamProcess == null)
            {
                Process[] remainingSteamProcesses = Process.GetProcessesByName("Steam");

                try
                {
                    if (remainingSteamProcesses.Length == 0)
                    {
                        throw new SkipTestException("Steam exited while the lookup test was running");
                    }
                }
                finally
                {
                    DisposeProcesses(remainingSteamProcesses);
                }

                throw new TestFailureException("Common.FindProcess did not match the running Steam process using its exact executable path");
            }

            try
            {
                True(steamProcess.Id > 0, "Common.FindProcess returned an invalid Steam process ID");
                Equal("steam", steamProcess.ProcessName.ToLowerInvariant(), "resolved process name");
            }
            finally
            {
                steamProcess.Dispose();
            }
        }

        private static void DisposeProcesses(Process[] processes)
        {
            for (Int32 i = 0; i < processes.Length; i++)
            {
                processes[i].Dispose();
            }
        }

        private static String ReadPortableExecutableMachine(String path)
        {
            try
            {
                using (FileStream stream = File.Open(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
                using (BinaryReader reader = new BinaryReader(stream))
                {
                    if (reader.ReadUInt16() != 0x5a4d || stream.Length < 64)
                    {
                        return "unknown";
                    }

                    stream.Seek(0x3c, SeekOrigin.Begin);
                    Int32 peHeaderOffset = reader.ReadInt32();

                    if (peHeaderOffset < 0 || peHeaderOffset > stream.Length - 6)
                    {
                        return "unknown";
                    }

                    stream.Seek(peHeaderOffset, SeekOrigin.Begin);

                    if (reader.ReadUInt32() != 0x00004550)
                    {
                        return "unknown";
                    }

                    UInt16 machine = reader.ReadUInt16();

                    switch (machine)
                    {
                        case 0x014c:
                            return "x86 (0x014C)";
                        case 0x8664:
                            return "x64 (0x8664)";
                        case 0xaa64:
                            return "ARM64 (0xAA64)";
                        default:
                            return String.Format("machine 0x{0:X4}", machine);
                    }
                }
            }
            catch (IOException)
            {
                return "unavailable";
            }
            catch (UnauthorizedAccessException)
            {
                return "unavailable";
            }
        }

        private static HalfLifeDemo ReadDemo(String path)
        {
            True(File.Exists(path), "demo does not exist: " + path);

            Demo createdDemo = DemoFactory.CreateDemo(path);
            HalfLifeDemo demo = createdDemo as HalfLifeDemo;
            True(demo != null, "DemoFactory did not create a HalfLifeDemo");

            ReadCallbacks callbacks = new ReadCallbacks();
            Thread thread = demo.Read(callbacks, callbacks);

            if (!thread.Join(TimeSpan.FromMinutes(2)))
            {
                AbortTimedOutThread(thread);
                throw new TimeoutException("demo parsing did not finish within two minutes");
            }

            if (callbacks.ErrorException != null)
            {
                throw callbacks.ErrorException;
            }

            True(callbacks.LoadedDemo != null, "demo parsing returned no demo");
            True(Object.ReferenceEquals(demo, callbacks.LoadedDemo), "demo callback returned a different object");
            return demo;
        }

        private static void WriteDemo(HalfLifeDemo demo, String destinationPath)
        {
            WriteCallbacks callbacks = new WriteCallbacks();
            Thread thread = demo.Write(callbacks);
            thread.IsBackground = true;
            thread.Start(destinationPath);

            if (!thread.Join(TimeSpan.FromMinutes(5)))
            {
                AbortTimedOutThread(thread);
                throw new TimeoutException("demo conversion did not finish within five minutes");
            }

            if (callbacks.ErrorException != null)
            {
                throw callbacks.ErrorException;
            }

            True(callbacks.Result.HasValue, "demo converter did not report a result");
            True(callbacks.Result.Value, "demo converter reported failure");
        }

        private static DemoFileLayout ReadAndValidateLayout(String path, UInt32 expectedNetworkProtocol)
        {
            using (FileStream stream = File.Open(path, FileMode.Open, FileAccess.Read, FileShare.Read))
            using (BinaryReader reader = new BinaryReader(stream))
            {
                Equal("HLDEMO", ReadFixedAscii(reader, 8), "file magic");
                Equal((UInt32)5, reader.ReadUInt32(), "raw demo protocol");
                Equal(expectedNetworkProtocol, reader.ReadUInt32(), "raw network protocol");
                Equal("de_dust2", ReadFixedAscii(reader, 260), "raw map name");
                Equal("cstrike", ReadFixedAscii(reader, 260), "raw game folder");
                Equal(ExpectedMapChecksum, reader.ReadUInt32(), "raw map checksum");

                UInt32 directoryOffset = reader.ReadUInt32();
                True(directoryOffset >= HalfLifeDemo.HeaderSizeInBytes, "directory offset precedes frame data");
                True(directoryOffset < stream.Length, "directory offset is outside the file");
                stream.Seek(directoryOffset, SeekOrigin.Begin);

                Int32 entryCount = reader.ReadInt32();
                Equal(2, entryCount, "directory entry count");
                Equal(stream.Length - 4L - entryCount * HalfLifeDemo.DirectoryEntrySizeInBytes, (Int64)directoryOffset, "directory offset/file length relationship");

                DirectoryEntry loading = ReadDirectoryEntry(reader);
                DirectoryEntry playback = ReadDirectoryEntry(reader);
                Equal("LOADING", loading.Title, "loading entry title");
                Equal("Playback", playback.Title, "playback entry title");
                Equal((UInt32)HalfLifeDemo.HeaderSizeInBytes, loading.Offset, "loading entry offset");
                Equal((Int64)playback.Offset, (Int64)loading.Offset + loading.Length, "directory segments are not contiguous");
                Equal((Int64)directoryOffset, (Int64)playback.Offset + playback.Length, "playback segment does not end at the directory");
                True(playback.Frames > 0, "playback frame count is empty");
                True(playback.Duration > 0.0f, "playback duration is empty");

                return new DemoFileLayout(playback.Frames, playback.Duration);
            }
        }

        private static DirectoryEntry ReadDirectoryEntry(BinaryReader reader)
        {
            reader.ReadInt32();
            String title = ReadFixedAscii(reader, 64);
            reader.ReadInt32();
            reader.ReadInt32();
            Single duration = reader.ReadSingle();
            Int32 frames = reader.ReadInt32();
            UInt32 offset = reader.ReadUInt32();
            UInt32 length = reader.ReadUInt32();
            return new DirectoryEntry(title, duration, frames, offset, length);
        }

        private static String ReadFixedAscii(BinaryReader reader, Int32 length)
        {
            Byte[] bytes = reader.ReadBytes(length);
            Equal(length, bytes.Length, "fixed-length string data");
            Int32 terminator = Array.IndexOf(bytes, (Byte)0);

            if (terminator < 0)
            {
                terminator = bytes.Length;
            }

            return Encoding.ASCII.GetString(bytes, 0, terminator);
        }

        private static String FindRepositoryRoot(String[] args)
        {
            if (args.Length > 0 && !String.IsNullOrEmpty(args[0]))
            {
                String requestedRoot = Path.GetFullPath(args[0]);
                ValidateRepositoryRoot(requestedRoot);
                return requestedRoot;
            }

            String environmentRoot = Environment.GetEnvironmentVariable("COLDEMOPLAYER_REPO_ROOT");

            if (!String.IsNullOrEmpty(environmentRoot))
            {
                environmentRoot = Path.GetFullPath(environmentRoot);
                ValidateRepositoryRoot(environmentRoot);
                return environmentRoot;
            }

            String[] startingPaths = { Environment.CurrentDirectory, AppDomain.CurrentDomain.BaseDirectory };

            for (Int32 i = 0; i < startingPaths.Length; i++)
            {
                DirectoryInfo directory = new DirectoryInfo(startingPaths[i]);

                while (directory != null)
                {
                    if (IsRepositoryRoot(directory.FullName))
                    {
                        return directory.FullName;
                    }

                    directory = directory.Parent;
                }
            }

            throw new DirectoryNotFoundException("Could not locate the repository. Pass its path as the first argument or set COLDEMOPLAYER_REPO_ROOT.");
        }

        private static void ValidateRepositoryRoot(String path)
        {
            if (!IsRepositoryRoot(path))
            {
                throw new DirectoryNotFoundException("Not a coldemoplayer repository root: " + path);
            }
        }

        private static Boolean IsRepositoryRoot(String path)
        {
            return File.Exists(Path.Combine(path, "demos", "itkvsn00bsT.dem")) &&
                   File.Exists(Path.Combine(path, "compLexity Demo Player", "compLexity Demo Player.csproj"));
        }

        private static void SetPrivateStaticProperty(Type type, String name, Object value)
        {
            PropertyInfo property = type.GetProperty(name, BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static);
            MethodInfo setter = property == null ? null : property.GetSetMethod(true);

            if (setter == null)
            {
                throw new MissingMemberException(type.FullName, name);
            }

            setter.Invoke(null, new[] { value });
        }

        private static String CreateTemporaryDirectory()
        {
            String path = Path.Combine(Path.GetTempPath(), "coldemoplayer-regression-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(path);
            return path;
        }

        private static void DeleteTemporaryDirectory(String path)
        {
            if (String.IsNullOrEmpty(path) || !Directory.Exists(path))
            {
                return;
            }

            String fullPath = Path.GetFullPath(path);
            String allowedPrefix = Path.Combine(Path.GetTempPath(), "coldemoplayer-regression-");

            if (!fullPath.StartsWith(allowedPrefix, StringComparison.OrdinalIgnoreCase))
            {
                throw new InvalidOperationException("Refusing to delete a directory outside the regression-test namespace: " + fullPath);
            }

            Directory.Delete(fullPath, true);
        }

        private static void AbortTimedOutThread(Thread thread)
        {
            try
            {
#pragma warning disable 618
                thread.Abort();
#pragma warning restore 618
                thread.Join(TimeSpan.FromSeconds(5));
            }
            catch (ThreadStateException)
            {
            }
        }

        private static String EscapeVdfPath(String path)
        {
            return path.Replace("\\", "\\\\").Replace("\"", "\\\"");
        }

        private static void PathsEqual(String expected, String actual, String description)
        {
            String expectedPath = Path.GetFullPath(expected).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
            String actualPath = Path.GetFullPath(actual).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);

            if (!String.Equals(expectedPath, actualPath, StringComparison.OrdinalIgnoreCase))
            {
                throw new TestFailureException(String.Format("{0}: expected \"{1}\", got \"{2}\"", description, expectedPath, actualPath));
            }
        }

        private static void Near(Single expected, Single actual, Single tolerance, String description)
        {
            if (Math.Abs(expected - actual) > tolerance)
            {
                throw new TestFailureException(String.Format("{0}: expected {1} +/- {2}, got {3}", description, expected, tolerance, actual));
            }
        }

        private static void True(Boolean condition, String message)
        {
            if (!condition)
            {
                throw new TestFailureException(message);
            }
        }

        private static void Equal<T>(T expected, T actual, String description)
        {
            if (!EqualityComparer<T>.Default.Equals(expected, actual))
            {
                throw new TestFailureException(String.Format("{0}: expected \"{1}\", got \"{2}\"", description, expected, actual));
            }
        }

        private sealed class ReadCallbacks : IMainWindow, IDemoListView
        {
            public Exception ErrorException { get; private set; }
            public Demo LoadedDemo { get; private set; }

            public Boolean OpenDemo(String fileName)
            {
                return false;
            }

            public void Error(String errorMessage, Exception exception)
            {
                ErrorException = new ApplicationException(errorMessage, exception);
            }

            public void DemoLoadingFinished(Demo demo)
            {
                LoadedDemo = demo;
            }
        }

        private sealed class WriteCallbacks : IProgressWindow
        {
            public Boolean? Result { get; private set; }
            public Exception ErrorException { get; private set; }

            public void SetTitle(String title)
            {
            }

            public void UpdateProgress(Int32 percent)
            {
            }

            public void CloseWithResult(Boolean result)
            {
                Result = result;
            }

            public void Error(String errorMessage, Exception exception, Boolean continueAbort, Procedure<MessageWindow.Result> setResult)
            {
                ErrorException = new ApplicationException(errorMessage, exception);

                if (setResult != null)
                {
                    setResult(MessageWindow.Result.Abort);
                }
            }
        }

        private sealed class DirectoryEntry
        {
            public String Title { get; private set; }
            public Single Duration { get; private set; }
            public Int32 Frames { get; private set; }
            public UInt32 Offset { get; private set; }
            public UInt32 Length { get; private set; }

            public DirectoryEntry(String title, Single duration, Int32 frames, UInt32 offset, UInt32 length)
            {
                Title = title;
                Duration = duration;
                Frames = frames;
                Offset = offset;
                Length = length;
            }
        }

        private sealed class DemoFileLayout
        {
            public Int32 PlaybackFrames { get; private set; }
            public Single PlaybackDuration { get; private set; }

            public DemoFileLayout(Int32 playbackFrames, Single playbackDuration)
            {
                PlaybackFrames = playbackFrames;
                PlaybackDuration = playbackDuration;
            }
        }

        private sealed class TestFailureException : Exception
        {
            public TestFailureException(String message)
                : base(message)
            {
            }
        }

        private sealed class SkipTestException : Exception
        {
            public SkipTestException(String message)
                : base(message)
            {
            }
        }
    }
}
