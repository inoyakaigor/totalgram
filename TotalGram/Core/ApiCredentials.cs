namespace TotalGram.Core
{
    /// Telegram api_id / api_hash. Obtained once per application from
    /// https://my.telegram.org -> API development tools.
    /// Read from %APPDATA%\TotalGram\config.ini so they can be changed without a rebuild:
    ///   api_id=1234567
    ///   api_hash=0123456789abcdef0123456789abcdef
    public static class ApiCredentials
    {
        private const string DefaultApiId = "";
        private const string DefaultApiHash = "";

        private static readonly Dictionary<string, string> _ini = LoadIni();

        public static string ApiId => Get("api_id", DefaultApiId);
        public static string ApiHash => Get("api_hash", DefaultApiHash);
        public static bool Configured => ApiId.Length > 0 && ApiHash.Length > 0;

        /// log_paths=1 makes every directory request visible in Total Commander's FTP log.
        public static bool LogPaths => Get("log_paths", "0") is "1" or "true";

        /// How many items one folder may hold. Telegram is paged, so an unbounded
        /// listing of a busy channel would keep Total Commander waiting for minutes.
        /// max_items=0 removes the cap.
        public static int MaxItems =>
            int.TryParse(Get("max_items", "2000"), out var v) && v >= 0 ? v : 2000;

        /// cache_dir puts the folder listings somewhere other than %APPDATA%: a roomier
        /// disk, or one that is not the system SSD. Empty means the default location.
        public static string CacheDirSetting => Get("cache_dir", "");

        public static string ConfigPath => Path.Combine(Paths.DataDir, "config.ini");

        private static string Get(string key, string fallback) =>
            _ini.TryGetValue(key, out var v) && v.Length > 0 ? v : fallback;

        private static Dictionary<string, string> LoadIni()
        {
            var map = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            try
            {
                var path = Path.Combine(Paths.DataDir, "config.ini");
                if (!File.Exists(path)) return map;
                foreach (var raw in File.ReadAllLines(path))
                {
                    var line = raw.Trim();
                    if (line.Length == 0 || line[0] is '#' or ';' or '[') continue;
                    var eq = line.IndexOf('=');
                    if (eq <= 0) continue;
                    map[line[..eq].Trim()] = line[(eq + 1)..].Trim();
                }
            }
            catch { }
            return map;
        }
    }

    public static class Paths
    {
        public static string DataDir =>
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
                "Igor Zviagintsev", "TotalGram");

        public static string AccountsDir => Path.Combine(DataDir, "accounts");

        public static string CacheDir => Path.Combine(Path.GetTempPath(), "TotalGram");

        private static string? _listingCacheDir;

        /// Folder listings, unlike thumbnails, are worth keeping across reboots.
        /// cache_dir in config.ini moves them; the answer is worked out once, because
        /// every listing asks for this path and the check touches the disk.
        public static string ListingCacheDir => _listingCacheDir ??= ResolveListingCacheDir();

        private static string ResolveListingCacheDir()
        {
            var standard = Path.Combine(DataDir, "cache");
            var configured = ApiCredentials.CacheDirSetting;
            if (configured.Length == 0) return standard;

            try
            {
                // %LOCALAPPDATA%\TotalGram and D:\cache are both reasonable things to write
                var expanded = Environment.ExpandEnvironmentVariables(configured);

                // a relative path would resolve against Total Commander's own directory,
                // which is nobody's intention and scatters cache folders where it runs
                if (!Path.IsPathFullyQualified(expanded))
                {
                    AccountManager.Log?.Invoke(
                        $"TotalGram: cache_dir '{configured}' is not an absolute path; using {standard}");
                    return standard;
                }

                Directory.CreateDirectory(expanded);
                return expanded;
            }
            catch (Exception ex)
            {
                // a setting that cannot be used must not leave the plugin with no cache at all
                AccountManager.Log?.Invoke(
                    $"TotalGram: cache_dir '{configured}' unusable ({ex.Message}); using {standard}");
                return standard;
            }
        }
    }
}
