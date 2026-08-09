using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;

namespace compLexity_Demo_Player
{
    /// <summary>
    /// Describes a Steam game installation resolved from an app manifest.
    /// </summary>
    public sealed class SteamGameInstallation
    {
        public String LibraryPath { get; private set; }
        public String InstallPath { get; private set; }
        public String InstallDirectoryName { get; private set; }
        public String ExecutablePath { get; private set; }
        public Boolean UsesExplicitExecutablePath { get; private set; }

        internal SteamGameInstallation(String libraryPath, String installPath, String installDirectoryName, String executablePath, Boolean usesExplicitExecutablePath)
        {
            LibraryPath = libraryPath;
            InstallPath = installPath;
            InstallDirectoryName = installDirectoryName;
            ExecutablePath = executablePath;
            UsesExplicitExecutablePath = usesExplicitExecutablePath;
        }
    }

    /// <summary>
    /// Resolves Steam game installations without assuming that the game is in
    /// the same Steam library as Steam.exe.
    /// </summary>
    public static class SteamLibraryResolver
    {
        private const Int32 HalfLifeAppId = 10;
        private const String HalfLifeInstallDirectoryName = "Half-Life";
        private const String HalfLifeExecutableFileName = "hl.exe";

        /// <summary>
        /// Finds an installed Steam app by reading libraryfolders.vdf and the
        /// app's manifest. Returns null when no valid manifest can be found.
        /// </summary>
        public static SteamGameInstallation FindGameInstallation(String steamExeFullPath, Int32 appId)
        {
            return FindGameInstallation(steamExeFullPath, appId, null);
        }

        /// <summary>
        /// Finds an installed Steam app and optionally requires an executable
        /// to exist in the app's install directory.
        /// </summary>
        public static SteamGameInstallation FindGameInstallation(String steamExeFullPath, Int32 appId, String executableFileName)
        {
            GetSteamRootPath(steamExeFullPath);
            IList<String> libraryPaths = FindLibraryPaths(steamExeFullPath);

            for (Int32 i = 0; i < libraryPaths.Count; i++)
            {
                String libraryPath = libraryPaths[i];
                String manifestPath = Path.Combine(Path.Combine(libraryPath, "steamapps"), "appmanifest_" + appId.ToString(CultureInfo.InvariantCulture) + ".acf");

                if (!File.Exists(manifestPath))
                {
                    continue;
                }

                String installDirectoryName;

                try
                {
                    if (!TryParseAppManifest(File.ReadAllText(manifestPath), appId, out installDirectoryName))
                    {
                        continue;
                    }
                }
                catch (IOException)
                {
                    continue;
                }
                catch (UnauthorizedAccessException)
                {
                    continue;
                }

                SteamGameInstallation installation = CreateManifestInstallation(libraryPath, installDirectoryName, executableFileName);

                if (installation != null)
                {
                    return installation;
                }
            }

            return null;
        }

        /// <summary>
        /// Resolves Steam's Half-Life installation. A configured hl.exe path is
        /// authoritative when supplied and is validated instead of silently
        /// falling back to a different installation.
        /// </summary>
        public static SteamGameInstallation FindHalfLifeInstallation(String steamExeFullPath, String explicitHlExeFullPath)
        {
            SteamGameInstallation installation;
            String errorMessage;

            if (!TryFindHalfLifeInstallation(steamExeFullPath, explicitHlExeFullPath, out installation, out errorMessage))
            {
                throw new ApplicationException(errorMessage);
            }

            return installation;
        }

        /// <summary>
        /// Try-pattern form of FindHalfLifeInstallation for tests and callers
        /// that want to present their own validation message.
        /// </summary>
        public static Boolean TryFindHalfLifeInstallation(String steamExeFullPath, String explicitHlExeFullPath, out SteamGameInstallation installation, out String errorMessage)
        {
            installation = null;
            errorMessage = null;

            if (!String.IsNullOrEmpty(explicitHlExeFullPath) && explicitHlExeFullPath.Trim().Length != 0)
            {
                String normalisedExplicitPath;

                try
                {
                    normalisedExplicitPath = Path.GetFullPath(explicitHlExeFullPath.Trim());
                }
                catch (Exception exception)
                {
                    if (!(exception is ArgumentException) && !(exception is NotSupportedException) && !(exception is PathTooLongException))
                    {
                        throw;
                    }

                    errorMessage = "The configured Steam Half-Life executable path is invalid: \"" + explicitHlExeFullPath + "\".";
                    return false;
                }

                if (!String.Equals(Path.GetFileName(normalisedExplicitPath), HalfLifeExecutableFileName, StringComparison.OrdinalIgnoreCase))
                {
                    errorMessage = "The configured Steam Half-Life executable must be named \"hl.exe\": \"" + normalisedExplicitPath + "\".";
                    return false;
                }

                if (!File.Exists(normalisedExplicitPath))
                {
                    errorMessage = "The configured Steam Half-Life executable does not exist: \"" + normalisedExplicitPath + "\". Select the installed hl.exe in Options\\Preferences, or clear the setting to use automatic Steam library discovery.";
                    return false;
                }

                String installPath = Path.GetDirectoryName(normalisedExplicitPath);
                String libraryPath = TryGetOwningLibraryPath(installPath);
                installation = new SteamGameInstallation(libraryPath, installPath, Path.GetFileName(installPath), normalisedExplicitPath, true);
                return true;
            }

            try
            {
                installation = FindGameInstallation(steamExeFullPath, HalfLifeAppId, HalfLifeExecutableFileName);
            }
            catch (Exception exception)
            {
                if (!(exception is ArgumentException) && !(exception is FileNotFoundException) && !(exception is DirectoryNotFoundException) && !(exception is InvalidDataException) && !(exception is IOException) && !(exception is UnauthorizedAccessException) && !(exception is NotSupportedException) && !(exception is PathTooLongException))
                {
                    throw;
                }

                errorMessage = "Unable to inspect Steam libraries for Half-Life. " + exception.Message;
                return false;
            }

            if (installation != null)
            {
                return true;
            }

            // Older Steam layouts did not always have a usable app manifest.
            // Preserve the previous primary-library fallback when it is valid.
            try
            {
                String steamRootPath = GetSteamRootPath(steamExeFullPath);
                String conventionalInstallPath = Path.Combine(Path.Combine(Path.Combine(steamRootPath, "steamapps"), "common"), HalfLifeInstallDirectoryName);
                String conventionalExecutablePath = Path.Combine(conventionalInstallPath, HalfLifeExecutableFileName);

                if (File.Exists(conventionalExecutablePath))
                {
                    installation = new SteamGameInstallation(steamRootPath, Path.GetFullPath(conventionalInstallPath), HalfLifeInstallDirectoryName, Path.GetFullPath(conventionalExecutablePath), false);
                    return true;
                }
            }
            catch (Exception exception)
            {
                if (!(exception is ArgumentException) && !(exception is FileNotFoundException) && !(exception is DirectoryNotFoundException) && !(exception is IOException) && !(exception is UnauthorizedAccessException) && !(exception is NotSupportedException) && !(exception is PathTooLongException))
                {
                    throw;
                }

                errorMessage = "Unable to inspect Steam libraries for Half-Life. " + exception.Message;
                return false;
            }

            errorMessage = "Steam AppID 10 (Half-Life/Counter-Strike) could not be found in any Steam library. Install it in Steam, select its hl.exe in Options\\Preferences, or verify Steam's libraryfolders.vdf and appmanifest_10.acf files.";
            return false;
        }

        /// <summary>
        /// Returns Steam's primary library followed by all libraries declared
        /// in steamapps/libraryfolders.vdf. Duplicate paths are removed.
        /// </summary>
        public static IList<String> FindLibraryPaths(String steamExeFullPath)
        {
            String steamRootPath = GetSteamRootPath(steamExeFullPath);
            String libraryFoldersPath = Path.Combine(Path.Combine(steamRootPath, "steamapps"), "libraryfolders.vdf");
            List<String> paths = new List<String>();
            AddUniquePath(paths, steamRootPath);

            if (File.Exists(libraryFoldersPath))
            {
                IList<String> parsedPaths = ParseLibraryPaths(steamRootPath, File.ReadAllText(libraryFoldersPath));

                for (Int32 i = 0; i < parsedPaths.Count; i++)
                {
                    AddUniquePath(paths, parsedPaths[i]);
                }
            }

            return paths.AsReadOnly();
        }

        /// <summary>
        /// Pure parsing hook for current object-style and legacy string-style
        /// libraryfolders.vdf files.
        /// </summary>
        public static IList<String> ParseLibraryPaths(String steamRootPath, String libraryFoldersVdf)
        {
            if (String.IsNullOrEmpty(steamRootPath))
            {
                throw new ArgumentException("A Steam root path is required.", "steamRootPath");
            }

            if (libraryFoldersVdf == null)
            {
                throw new ArgumentNullException("libraryFoldersVdf");
            }

            VdfObject document = VdfParser.Parse(libraryFoldersVdf);
            VdfObject libraryFolders = document.GetObject("libraryfolders");

            if (libraryFolders == null)
            {
                libraryFolders = document;
            }

            List<String> paths = new List<String>();
            AddUniquePath(paths, steamRootPath);

            for (Int32 i = 0; i < libraryFolders.Entries.Count; i++)
            {
                VdfEntry entry = libraryFolders.Entries[i];
                Int32 libraryIndex;

                if (!Int32.TryParse(entry.Key, NumberStyles.None, CultureInfo.InvariantCulture, out libraryIndex))
                {
                    continue;
                }

                String path = entry.StringValue;

                if (entry.ObjectValue != null)
                {
                    path = entry.ObjectValue.GetString("path");
                }

                if (String.IsNullOrEmpty(path))
                {
                    continue;
                }

                try
                {
                    AddUniquePath(paths, Path.GetFullPath(path));
                }
                catch (Exception exception)
                {
                    if (!(exception is ArgumentException) && !(exception is NotSupportedException) && !(exception is PathTooLongException))
                    {
                        throw;
                    }
                }
            }

            return paths.AsReadOnly();
        }

        /// <summary>
        /// Pure parsing hook for appmanifest_&lt;appid&gt;.acf files.
        /// </summary>
        public static Boolean TryParseAppManifest(String appManifestVdf, Int32 expectedAppId, out String installDirectoryName)
        {
            installDirectoryName = null;

            if (appManifestVdf == null)
            {
                return false;
            }

            VdfObject document;

            try
            {
                document = VdfParser.Parse(appManifestVdf);
            }
            catch (InvalidDataException)
            {
                return false;
            }

            VdfObject appState = document.GetObject("AppState");

            if (appState == null)
            {
                appState = document;
            }

            Int32 manifestAppId;
            String appIdString = appState.GetString("appid");

            if (!Int32.TryParse(appIdString, NumberStyles.None, CultureInfo.InvariantCulture, out manifestAppId) || manifestAppId != expectedAppId)
            {
                return false;
            }

            String value = appState.GetString("installdir");

            if (String.IsNullOrEmpty(value) || value.Trim().Length == 0)
            {
                return false;
            }

            installDirectoryName = value.Trim();
            return true;
        }

        private static SteamGameInstallation CreateManifestInstallation(String libraryPath, String installDirectoryName, String executableFileName)
        {
            String commonPath = Path.GetFullPath(Path.Combine(Path.Combine(libraryPath, "steamapps"), "common"));
            String installPath = Path.GetFullPath(Path.Combine(commonPath, installDirectoryName));
            String commonPathPrefix = AppendDirectorySeparator(commonPath);

            // A malformed local manifest must not be able to escape its
            // library's steamapps/common directory.
            if (!installPath.StartsWith(commonPathPrefix, StringComparison.OrdinalIgnoreCase))
            {
                return null;
            }

            if (!Directory.Exists(installPath))
            {
                return null;
            }

            String executablePath = null;

            if (!String.IsNullOrEmpty(executableFileName))
            {
                executablePath = Path.Combine(installPath, executableFileName);

                if (!File.Exists(executablePath))
                {
                    return null;
                }

                executablePath = Path.GetFullPath(executablePath);
            }

            return new SteamGameInstallation(Path.GetFullPath(libraryPath), installPath, installDirectoryName, executablePath, false);
        }

        private static String GetSteamRootPath(String steamExeFullPath)
        {
            if (String.IsNullOrEmpty(steamExeFullPath) || steamExeFullPath.Trim().Length == 0)
            {
                throw new ArgumentException("A Steam.exe path is required.", "steamExeFullPath");
            }

            String normalisedPath = Path.GetFullPath(steamExeFullPath.Trim());

            if (!File.Exists(normalisedPath))
            {
                throw new FileNotFoundException("Steam.exe does not exist at \"" + normalisedPath + "\".", normalisedPath);
            }

            String steamRootPath = Path.GetDirectoryName(normalisedPath);

            if (String.IsNullOrEmpty(steamRootPath))
            {
                throw new DirectoryNotFoundException("Steam's installation directory could not be determined from \"" + normalisedPath + "\".");
            }

            return Path.GetFullPath(steamRootPath);
        }

        private static String TryGetOwningLibraryPath(String installPath)
        {
            DirectoryInfo installDirectory = new DirectoryInfo(installPath);
            DirectoryInfo commonDirectory = installDirectory.Parent;

            if (commonDirectory == null || !String.Equals(commonDirectory.Name, "common", StringComparison.OrdinalIgnoreCase))
            {
                return null;
            }

            DirectoryInfo steamAppsDirectory = commonDirectory.Parent;

            if (steamAppsDirectory == null || !String.Equals(steamAppsDirectory.Name, "steamapps", StringComparison.OrdinalIgnoreCase))
            {
                return null;
            }

            return steamAppsDirectory.Parent == null ? null : steamAppsDirectory.Parent.FullName;
        }

        private static void AddUniquePath(List<String> paths, String path)
        {
            if (String.IsNullOrEmpty(path))
            {
                return;
            }

            String normalisedPath = Path.GetFullPath(path);

            for (Int32 i = 0; i < paths.Count; i++)
            {
                if (String.Equals(paths[i], normalisedPath, StringComparison.OrdinalIgnoreCase))
                {
                    return;
                }
            }

            paths.Add(normalisedPath);
        }

        private static String AppendDirectorySeparator(String path)
        {
            if (path.EndsWith(Path.DirectorySeparatorChar.ToString()) || path.EndsWith(Path.AltDirectorySeparatorChar.ToString()))
            {
                return path;
            }

            return path + Path.DirectorySeparatorChar;
        }

        private sealed class VdfEntry
        {
            public String Key;
            public String StringValue;
            public VdfObject ObjectValue;
        }

        private sealed class VdfObject
        {
            public readonly List<VdfEntry> Entries = new List<VdfEntry>();

            public String GetString(String key)
            {
                for (Int32 i = 0; i < Entries.Count; i++)
                {
                    if (String.Equals(Entries[i].Key, key, StringComparison.OrdinalIgnoreCase) && Entries[i].ObjectValue == null)
                    {
                        return Entries[i].StringValue;
                    }
                }

                return null;
            }

            public VdfObject GetObject(String key)
            {
                for (Int32 i = 0; i < Entries.Count; i++)
                {
                    if (String.Equals(Entries[i].Key, key, StringComparison.OrdinalIgnoreCase) && Entries[i].ObjectValue != null)
                    {
                        return Entries[i].ObjectValue;
                    }
                }

                return null;
            }
        }

        private enum VdfTokenType
        {
            End,
            Text,
            OpenBrace,
            CloseBrace
        }

        private sealed class VdfToken
        {
            public VdfTokenType Type;
            public String Text;
        }

        private sealed class VdfParser
        {
            private readonly String text;
            private Int32 position;
            private VdfToken lookahead;

            private VdfParser(String text)
            {
                this.text = text;
            }

            public static VdfObject Parse(String text)
            {
                VdfParser parser = new VdfParser(text);
                VdfObject value = parser.ParseObject(false);

                if (parser.Peek().Type != VdfTokenType.End)
                {
                    throw new InvalidDataException("Unexpected data after the VDF document.");
                }

                return value;
            }

            private VdfObject ParseObject(Boolean expectCloseBrace)
            {
                VdfObject value = new VdfObject();

                while (true)
                {
                    VdfToken key = Read();

                    if (key.Type == VdfTokenType.End)
                    {
                        if (expectCloseBrace)
                        {
                            throw new InvalidDataException("The VDF object is missing a closing brace.");
                        }

                        return value;
                    }

                    if (key.Type == VdfTokenType.CloseBrace)
                    {
                        if (!expectCloseBrace)
                        {
                            throw new InvalidDataException("Unexpected closing brace in VDF document.");
                        }

                        return value;
                    }

                    if (key.Type != VdfTokenType.Text)
                    {
                        throw new InvalidDataException("Expected a VDF key.");
                    }

                    VdfToken item = Read();
                    VdfEntry entry = new VdfEntry();
                    entry.Key = key.Text;

                    if (item.Type == VdfTokenType.OpenBrace)
                    {
                        entry.ObjectValue = ParseObject(true);
                    }
                    else if (item.Type == VdfTokenType.Text)
                    {
                        entry.StringValue = item.Text;
                    }
                    else
                    {
                        throw new InvalidDataException("Expected a value or object after VDF key \"" + key.Text + "\".");
                    }

                    value.Entries.Add(entry);
                }
            }

            private VdfToken Peek()
            {
                if (lookahead == null)
                {
                    lookahead = ReadNextToken();
                }

                return lookahead;
            }

            private VdfToken Read()
            {
                VdfToken value = Peek();
                lookahead = null;
                return value;
            }

            private VdfToken ReadNextToken()
            {
                SkipWhitespaceAndComments();

                if (position >= text.Length)
                {
                    return new VdfToken { Type = VdfTokenType.End };
                }

                Char value = text[position++];

                if (value == '{')
                {
                    return new VdfToken { Type = VdfTokenType.OpenBrace };
                }

                if (value == '}')
                {
                    return new VdfToken { Type = VdfTokenType.CloseBrace };
                }

                if (value == '"')
                {
                    return new VdfToken { Type = VdfTokenType.Text, Text = ReadQuotedText() };
                }

                Int32 start = position - 1;

                while (position < text.Length && !Char.IsWhiteSpace(text[position]) && text[position] != '{' && text[position] != '}')
                {
                    position++;
                }

                return new VdfToken { Type = VdfTokenType.Text, Text = text.Substring(start, position - start) };
            }

            private String ReadQuotedText()
            {
                System.Text.StringBuilder builder = new System.Text.StringBuilder();

                while (position < text.Length)
                {
                    Char value = text[position++];

                    if (value == '"')
                    {
                        return builder.ToString();
                    }

                    if (value != '\\' || position >= text.Length)
                    {
                        builder.Append(value);
                        continue;
                    }

                    Char escaped = text[position++];

                    switch (escaped)
                    {
                        case '\\':
                            builder.Append('\\');
                            break;
                        case '"':
                            builder.Append('"');
                            break;
                        case 'n':
                            builder.Append('\n');
                            break;
                        case 'r':
                            builder.Append('\r');
                            break;
                        case 't':
                            builder.Append('\t');
                            break;
                        default:
                            // Unknown escapes are preserved because old Steam
                            // files sometimes contain singly escaped paths.
                            builder.Append('\\');
                            builder.Append(escaped);
                            break;
                    }
                }

                throw new InvalidDataException("The VDF document contains an unterminated quoted string.");
            }

            private void SkipWhitespaceAndComments()
            {
                while (position < text.Length)
                {
                    if (Char.IsWhiteSpace(text[position]))
                    {
                        position++;
                        continue;
                    }

                    if (text[position] != '/' || position + 1 >= text.Length)
                    {
                        return;
                    }

                    if (text[position + 1] == '/')
                    {
                        position += 2;

                        while (position < text.Length && text[position] != '\r' && text[position] != '\n')
                        {
                            position++;
                        }

                        continue;
                    }

                    if (text[position + 1] == '*')
                    {
                        position += 2;
                        Boolean closed = false;

                        while (position + 1 < text.Length)
                        {
                            if (text[position] == '*' && text[position + 1] == '/')
                            {
                                position += 2;
                                closed = true;
                                break;
                            }

                            position++;
                        }

                        if (!closed)
                        {
                            throw new InvalidDataException("The VDF document contains an unterminated comment.");
                        }

                        continue;
                    }

                    return;
                }
            }
        }
    }
}
