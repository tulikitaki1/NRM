using System;
using System.Collections.Generic;
using System.Net.Http;
using System.Reflection;
using Celeste.Mod;
using Celeste.Mod.Helpers;
using MonoMod.RuntimeDetour;

namespace NRM.Updater
{
    /// <summary>
    /// Integra el actualizador automático de Everest con las releases de GitHub (tulikitaki1/NRM).
    /// </summary>
    public static class NrmGitHubUpdater
    {
        public const string ModName = "NRM";
        public const string PrimaryUpdateManifestUrl = "https://github.com/tulikitaki1/NRM/releases/latest/download/update.yaml";
        public const string SecondaryUpdateManifestUrl = "https://github.com/tulikitaki1/NRM-/releases/latest/download/update.yaml";
        public const string FallbackUpdateManifestUrl = "https://github.com/tulikitaki1/NRM-Releases/releases/latest/download/update.yaml";
        public const string ReleaseUrlPrefixPrimary = "https://github.com/tulikitaki1/NRM/";
        public const string ReleaseUrlPrefixSecondary = "https://github.com/tulikitaki1/NRM-/";
        public const string ReleaseUrlPrefixFallback = "https://github.com/tulikitaki1/NRM-Releases/";
        public const string MirrorLabel = "GitHub (tulikitaki1)";

        private delegate Dictionary<string, ModUpdateInfo> OrigDownloadModUpdateList();
        private delegate IEnumerable<string> OrigGetAllMirrorUrls(ModUpdateInfo mod);

        private static Hook _downloadListHook;
        private static Hook _getMirrorsHook;

        public static void Load()
        {
            if (_downloadListHook != null || _getMirrorsHook != null)
            {
                return;
            }

            MethodInfo miDownload = typeof(ModUpdaterHelper).GetMethod(
                nameof(ModUpdaterHelper.DownloadModUpdateList),
                BindingFlags.Public | BindingFlags.Static);
            MethodInfo miMirrors = typeof(ModUpdaterHelper).GetMethod(
                nameof(ModUpdaterHelper.GetAllMirrorUrls),
                BindingFlags.Public | BindingFlags.Static,
                null,
                new[] { typeof(ModUpdateInfo) },
                null);

            if (miDownload != null)
            {
                _downloadListHook = new Hook(miDownload, HookDownloadModUpdateList);
            }

            if (miMirrors != null)
            {
                _getMirrorsHook = new Hook(miMirrors, HookGetAllMirrorUrls);
            }
        }

        public static void Unload()
        {
            _downloadListHook?.Dispose();
            _downloadListHook = null;

            _getMirrorsHook?.Dispose();
            _getMirrorsHook = null;
        }

        private static Dictionary<string, ModUpdateInfo> HookDownloadModUpdateList(OrigDownloadModUpdateList orig)
        {
            Dictionary<string, ModUpdateInfo> updates = orig();
            if (NrmModule.Settings == null || !NrmModule.Settings.CheckGitHubUpdates)
            {
                return updates;
            }

            updates ??= new Dictionary<string, ModUpdateInfo>(StringComparer.Ordinal);

            string[] urls = { PrimaryUpdateManifestUrl, SecondaryUpdateManifestUrl, FallbackUpdateManifestUrl };
            string lastError = null;

            for (int i = 0; i < urls.Length; i++)
            {
                try
                {
                    using var client = new HttpClient
                    {
                        Timeout = TimeSpan.FromSeconds(10)
                    };
                    client.DefaultRequestHeaders.UserAgent.ParseAdd("NRM-Updater/1.3.0");

                    string yaml = client.GetStringAsync(urls[i]).GetAwaiter().GetResult();
                    if (ApplyManifestYaml(updates, yaml))
                    {
                        return updates;
                    }
                }
                catch (Exception ex)
                {
                    lastError = ex.Message;
                }
            }

            if (!string.IsNullOrEmpty(lastError))
            {
                Logger.Log(LogLevel.Warn, ModName, $"No se pudo consultar update.yaml en GitHub: {lastError}");
            }

            return updates;
        }

        public static ModUpdateInfo ParseManifestYaml(string yaml)
        {
            if (string.IsNullOrWhiteSpace(yaml))
            {
                return null;
            }

            Dictionary<string, ModUpdateInfo> parsed =
                YamlHelper.Deserializer.Deserialize<Dictionary<string, ModUpdateInfo>>(yaml);

            if (parsed == null || parsed.Count == 0)
            {
                return null;
            }

            if (!parsed.TryGetValue(ModName, out ModUpdateInfo info) || info == null)
            {
                foreach (KeyValuePair<string, ModUpdateInfo> pair in parsed)
                {
                    if (pair.Value != null)
                    {
                        info = pair.Value;
                        break;
                    }
                }
            }

            if (info == null || string.IsNullOrWhiteSpace(info.Version) || string.IsNullOrWhiteSpace(info.URL))
            {
                return null;
            }

            info.Name = ModName;
            if (string.IsNullOrWhiteSpace(info.MirrorName))
            {
                info.MirrorName = MirrorLabel;
            }

            return info;
        }

        public static bool ApplyManifestYaml(Dictionary<string, ModUpdateInfo> updates, string yaml)
        {
            if (updates == null)
            {
                return false;
            }

            ModUpdateInfo info = ParseManifestYaml(yaml);
            if (info == null)
            {
                return false;
            }

            updates[ModName] = info;
            Logger.Log(LogLevel.Info, ModName, $"Manifiesto GitHub cargado: {ModName} v{info.Version}");
            return true;
        }

        public static bool IsOwnModUpdate(ModUpdateInfo mod)
        {
            if (mod == null)
            {
                return false;
            }

            if (string.Equals(mod.Name, ModName, StringComparison.Ordinal))
            {
                return true;
            }

            return !string.IsNullOrWhiteSpace(mod.URL) &&
                   (mod.URL.StartsWith(ReleaseUrlPrefixPrimary, StringComparison.OrdinalIgnoreCase) ||
                    mod.URL.StartsWith(ReleaseUrlPrefixSecondary, StringComparison.OrdinalIgnoreCase) ||
                    mod.URL.StartsWith(ReleaseUrlPrefixFallback, StringComparison.OrdinalIgnoreCase));
        }

        public static IEnumerable<string> ResolveMirrorUrls(ModUpdateInfo mod, Func<ModUpdateInfo, IEnumerable<string>> fallback)
        {
            if (IsOwnModUpdate(mod))
            {
                return !string.IsNullOrWhiteSpace(mod.URL)
                    ? new[] { mod.URL }
                    : Array.Empty<string>();
            }

            return fallback != null ? fallback(mod) : Array.Empty<string>();
        }

        private static IEnumerable<string> HookGetAllMirrorUrls(OrigGetAllMirrorUrls orig, ModUpdateInfo mod)
        {
            return ResolveMirrorUrls(mod, m => orig(m));
        }
    }
}
