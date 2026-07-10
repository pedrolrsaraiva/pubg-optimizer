using System;
using System.Collections.Generic;
using System.IO;
using System.Web.Script.Serialization;

namespace PubgOptimizer
{
    public enum OptimizationProfile
    {
        Safe,
        Balanced,
        Aggressive,
        Custom
    }

    public sealed class AppConfig
    {
        public int Width { get; set; }
        public int Height { get; set; }
        public int FrequencyHz { get; set; }
        public OptimizationProfile Profile { get; set; }
        public bool CloseBackgroundProcesses { get; set; }
        public bool PauseSysMain { get; set; }
        public bool PauseWindowsUpdate { get; set; }
        public bool UseHighPerformancePlan { get; set; }
        public bool SetHighPriority { get; set; }
        public bool CloseSmallTslGameProcesses { get; set; }
        public bool MinimizeToTray { get; set; }
        public List<string> BackgroundProcesses { get; set; }

        public AppConfig()
        {
            Width = 1728;
            Height = 1080;
            FrequencyHz = 144;
            Profile = OptimizationProfile.Balanced;
            MinimizeToTray = true;
            BackgroundProcesses = new List<string>
            {
                "OneDrive", "GameBar", "GameBarFTServer", "YourPhone",
                "Widgets", "WidgetService", "SearchApp", "SearchHost",
                "Teams", "ms-teams", "PhoneExperienceHost",
                "GameBarPresenceWriter", "msedge"
            };
            ApplyProfile(OptimizationProfile.Balanced);
        }

        public void ApplyProfile(OptimizationProfile profile)
        {
            Profile = profile;
            UseHighPerformancePlan = true;
            SetHighPriority = true;

            if (profile == OptimizationProfile.Safe)
            {
                CloseBackgroundProcesses = false;
                PauseSysMain = false;
                PauseWindowsUpdate = false;
                CloseSmallTslGameProcesses = false;
            }
            else if (profile == OptimizationProfile.Balanced)
            {
                CloseBackgroundProcesses = true;
                PauseSysMain = true;
                PauseWindowsUpdate = false;
                CloseSmallTslGameProcesses = false;
            }
            else if (profile == OptimizationProfile.Aggressive)
            {
                CloseBackgroundProcesses = true;
                PauseSysMain = true;
                PauseWindowsUpdate = true;
                CloseSmallTslGameProcesses = true;
            }
        }
    }

    public sealed class SessionState
    {
        public int OriginalWidth { get; set; }
        public int OriginalHeight { get; set; }
        public int OriginalFrequencyHz { get; set; }
        public bool ResolutionChanged { get; set; }
        public string OriginalPowerPlanGuid { get; set; }
        public bool PowerPlanChanged { get; set; }
        public Dictionary<string, string> OriginalServiceStates { get; set; }
        public List<string> ChangedServices { get; set; }
        public DateTime StartedAt { get; set; }

        public SessionState()
        {
            OriginalServiceStates = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            ChangedServices = new List<string>();
            StartedAt = DateTime.Now;
        }
    }

    public static class AppPaths
    {
        public static readonly string DataDirectory = ResolveDataDirectory();

        public static readonly string ConfigFile = Path.Combine(DataDirectory, "config.json");
        public static readonly string SessionFile = Path.Combine(DataDirectory, "active-session.json");
        public static readonly string LogFile = Path.Combine(DataDirectory, "pubg-optimizer.log");
        public static readonly string PreviousLogFile = Path.Combine(DataDirectory, "pubg-optimizer.previous.log");

        public static void EnsureCreated()
        {
            Directory.CreateDirectory(DataDirectory);
        }

        private static string ResolveDataDirectory()
        {
            string custom = Environment.GetEnvironmentVariable("PUBG_OPTIMIZER_DATA_DIR");
            if (!string.IsNullOrWhiteSpace(custom)) return custom;
            return Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "PubgOptimizer");
        }
    }

    public static class JsonStorage
    {
        private static readonly JavaScriptSerializer Serializer = new JavaScriptSerializer();

        public static AppConfig LoadConfig()
        {
            AppPaths.EnsureCreated();
            if (File.Exists(AppPaths.ConfigFile))
            {
                try
                {
                    AppConfig config = Serializer.Deserialize<AppConfig>(File.ReadAllText(AppPaths.ConfigFile));
                    if (config.BackgroundProcesses == null || config.BackgroundProcesses.Count == 0)
                        config.BackgroundProcesses = new AppConfig().BackgroundProcesses;
                    return config;
                }
                catch { }
            }

            AppConfig imported = TryImportLegacyConfig();
            SaveConfig(imported);
            return imported;
        }

        private static AppConfig TryImportLegacyConfig()
        {
            AppConfig result = new AppConfig();
            string[] candidates =
            {
                Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "config-pubg-v2.json"),
                Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "config-pubg.json"),
                @"C:\Scripts\config-pubg-v2.json",
                @"C:\Scripts\config-pubg.json"
            };

            foreach (string file in candidates)
            {
                if (!File.Exists(file)) continue;
                try
                {
                    Dictionary<string, object> values = Serializer.Deserialize<Dictionary<string, object>>(File.ReadAllText(file));
                    result.Width = ReadInt(values, "Largura", result.Width);
                    result.Height = ReadInt(values, "Altura", result.Height);
                    result.FrequencyHz = ReadInt(values, "FrequenciaHz", result.FrequencyHz);
                    result.CloseBackgroundProcesses = ReadBool(values, "FecharProcessosExtras", result.CloseBackgroundProcesses);
                    result.PauseSysMain = ReadBool(values, "PausarSysMain", result.PauseSysMain);
                    result.PauseWindowsUpdate = ReadBool(values, "PausarWindowsUpdate", result.PauseWindowsUpdate);
                    result.UseHighPerformancePlan = ReadBool(values, "UsarAltoDesempenho", true);
                    result.SetHighPriority = ReadBool(values, "PrioridadeAlta", true);
                    result.CloseSmallTslGameProcesses = ReadBool(values, "FecharSubprocessosTslGame", true);
                    result.Profile = OptimizationProfile.Custom;
                    return result;
                }
                catch { }
            }
            return result;
        }

        private static int ReadInt(Dictionary<string, object> values, string key, int fallback)
        {
            object value;
            int parsed;
            return values.TryGetValue(key, out value) && int.TryParse(Convert.ToString(value), out parsed) ? parsed : fallback;
        }

        private static bool ReadBool(Dictionary<string, object> values, string key, bool fallback)
        {
            object value;
            bool parsed;
            return values.TryGetValue(key, out value) && bool.TryParse(Convert.ToString(value), out parsed) ? parsed : fallback;
        }

        public static void SaveConfig(AppConfig config)
        {
            AppPaths.EnsureCreated();
            AtomicWrite(AppPaths.ConfigFile, Serializer.Serialize(config));
        }

        public static void SaveSession(SessionState state)
        {
            AppPaths.EnsureCreated();
            AtomicWrite(AppPaths.SessionFile, Serializer.Serialize(state));
        }

        public static SessionState LoadSession()
        {
            if (!File.Exists(AppPaths.SessionFile)) return null;
            try { return Serializer.Deserialize<SessionState>(File.ReadAllText(AppPaths.SessionFile)); }
            catch { return null; }
        }

        public static void ClearSession()
        {
            try { if (File.Exists(AppPaths.SessionFile)) File.Delete(AppPaths.SessionFile); }
            catch { }
        }

        private static void AtomicWrite(string path, string contents)
        {
            string temporary = path + ".tmp";
            File.WriteAllText(temporary, contents);
            if (File.Exists(path)) File.Delete(path);
            File.Move(temporary, path);
        }
    }
}
