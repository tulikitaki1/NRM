using System;
using System.Collections.Generic;
using System.IO;
using System.Net.Http;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using Celeste;
using Celeste.Mod;
using Celeste.Mod.Core;
using Celeste.Mod.Helpers;
using MonoMod.RuntimeDetour;
using Monocle;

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
        private static int _isUpdating;
        private static int _startupAutoUpdateAttempted;

        public static bool IsUpdating => Volatile.Read(ref _isUpdating) != 0;

        public static void Load()
        {
            if (_downloadListHook == null)
            {
                MethodInfo miDownload = typeof(ModUpdaterHelper).GetMethod(
                    nameof(ModUpdaterHelper.DownloadModUpdateList),
                    BindingFlags.Public | BindingFlags.Static);
                if (miDownload != null)
                {
                    _downloadListHook = new Hook(miDownload, HookDownloadModUpdateList);
                }
            }

            if (_getMirrorsHook == null)
            {
                MethodInfo miMirrors = typeof(ModUpdaterHelper).GetMethod(
                    nameof(ModUpdaterHelper.GetAllMirrorUrls),
                    BindingFlags.Public | BindingFlags.Static,
                    null,
                    new[] { typeof(ModUpdateInfo) },
                    null);
                if (miMirrors != null)
                {
                    _getMirrorsHook = new Hook(miMirrors, HookGetAllMirrorUrls);
                }
            }

            Everest.Events.Celeste.OnSceneTransition -= OnSceneTransition;
            Everest.Events.Celeste.OnSceneTransition += OnSceneTransition;
        }

        public static void Unload()
        {
            Everest.Events.Celeste.OnSceneTransition -= OnSceneTransition;

            _downloadListHook?.Dispose();
            _downloadListHook = null;

            _getMirrorsHook?.Dispose();
            _getMirrorsHook = null;
        }

        private static void OnSceneTransition(Scene last, Scene next)
        {
            if (next is not Overworld)
            {
                return;
            }

            if (Interlocked.CompareExchange(ref _startupAutoUpdateAttempted, 1, 0) != 0)
            {
                return;
            }

            if (CoreModule.Settings?.AutoUpdateModsOnStartup == true)
            {
                return;
            }

            EverestModuleMetadata meta = NrmModule.Instance?.Metadata;
            if (meta == null || string.IsNullOrEmpty(meta.PathArchive))
            {
                return;
            }

            _ = Task.Run(() => TryStartupAutoUpdateAsync(meta));
        }

        private static async Task TryStartupAutoUpdateAsync(EverestModuleMetadata meta)
        {
            if (Engine.Instance == null || meta == null || string.IsNullOrEmpty(meta.PathArchive))
            {
                return;
            }

            if (Interlocked.CompareExchange(ref _isUpdating, 1, 0) != 0)
            {
                return;
            }

            string tempZip = null;
            try
            {
                using var client = new HttpClient
                {
                    Timeout = TimeSpan.FromSeconds(25)
                };
                string modVer = meta.VersionString ?? "1.7.1";
                client.DefaultRequestHeaders.UserAgent.ParseAdd($"NRM-Updater/{modVer}");
                client.DefaultRequestHeaders.TryAddWithoutValidation("Cache-Control", "no-cache");

                ModUpdateInfo remote = null;
                string[] urls = { PrimaryUpdateManifestUrl, SecondaryUpdateManifestUrl, FallbackUpdateManifestUrl };
                for (int i = 0; i < urls.Length; i++)
                {
                    try
                    {
                        string manifestUrl = $"{urls[i]}?t={DateTimeOffset.UtcNow.ToUnixTimeMilliseconds()}";
                        string yaml = await client.GetStringAsync(manifestUrl).ConfigureAwait(false);
                        remote = ParseManifestYaml(yaml);
                        if (remote != null)
                        {
                            break;
                        }
                    }
                    catch
                    {
                        // Prueba siguiente espejo.
                    }
                }

                if (remote == null || string.IsNullOrWhiteSpace(remote.URL) ||
                    !IsRemoteVersionNewer(meta.Version, remote.Version))
                {
                    return;
                }

                Logger.Log(LogLevel.Info, ModName, $"Actualización automática al iniciar detectada: v{remote.Version}. Descargando...");
                tempZip = Path.Combine(Path.GetTempPath(), $"NRM_startup_{Guid.NewGuid():N}.zip");
                using (HttpResponseMessage resp = await client.GetAsync(remote.URL, HttpCompletionOption.ResponseHeadersRead).ConfigureAwait(false))
                {
                    resp.EnsureSuccessStatusCode();
                    await using Stream remoteStream = await resp.Content.ReadAsStreamAsync().ConfigureAwait(false);
                    await using FileStream fs = File.Create(tempZip);
                    await remoteStream.CopyToAsync(fs).ConfigureAwait(false);
                }

                ModUpdaterHelper.VerifyChecksum(remote, tempZip);
                ModUpdaterHelper.InstallModUpdate(remote, meta, tempZip);
                tempZip = null;

                _ = MainThreadHelper.Schedule(() =>
                {
                    if (Engine.Scene is Level)
                    {
                        return;
                    }
                    Everest.QuickFullRestart();
                });
            }
            catch (Exception ex)
            {
                Logger.Log(LogLevel.Warn, ModName, $"No se pudo auto-actualizar NRM al iniciar: {ex.Message}");
            }
            finally
            {
                if (!string.IsNullOrEmpty(tempZip) && File.Exists(tempZip))
                {
                    try
                    {
                        File.Delete(tempZip);
                    }
                    catch
                    {
                        // Ignora error limpiando temporal.
                    }
                }
                Interlocked.Exchange(ref _isUpdating, 0);
            }
        }

        private static Dictionary<string, ModUpdateInfo> HookDownloadModUpdateList(OrigDownloadModUpdateList orig)
        {
            Dictionary<string, ModUpdateInfo> updates = orig();
            updates ??= new Dictionary<string, ModUpdateInfo>(StringComparer.Ordinal);

            string modVer = NrmModule.Instance?.Metadata?.VersionString ?? "1.7.1";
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
                    client.DefaultRequestHeaders.UserAgent.ParseAdd($"NRM-Updater/{modVer}");

                    string url = $"{urls[i]}?t={DateTimeOffset.UtcNow.ToUnixTimeMilliseconds()}";
                    string yaml = client.GetStringAsync(url).GetAwaiter().GetResult();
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

        public static bool IsRemoteVersionNewer(Version localVersion, string remoteVersionText)
        {
            if (localVersion == null || string.IsNullOrWhiteSpace(remoteVersionText))
            {
                return false;
            }

            string trimmed = remoteVersionText.Trim();
            if (trimmed.StartsWith("v", StringComparison.OrdinalIgnoreCase))
            {
                trimmed = trimmed.Substring(1);
            }

            int dashIdx = trimmed.IndexOf('-');
            if (dashIdx > 0)
            {
                trimmed = trimmed.Substring(0, dashIdx);
            }

            if (!Version.TryParse(trimmed, out Version remoteVersion))
            {
                return false;
            }

            return remoteVersion > NormalizeVersion(localVersion);
        }

        private static Version NormalizeVersion(Version v)
        {
            if (v == null)
            {
                return new Version(0, 0, 0);
            }

            int minor = v.Minor >= 0 ? v.Minor : 0;
            int build = v.Build >= 0 ? v.Build : 0;
            return v.Revision > 0
                ? new Version(v.Major, minor, build, v.Revision)
                : new Version(v.Major, minor, build);
        }

        public static void TriggerInGameUpdateCheck(Action<string> onStatusChanged)
        {
            if (Interlocked.CompareExchange(ref _isUpdating, 1, 0) != 0)
            {
                return;
            }

            EverestModuleMetadata meta = NrmModule.Instance?.Metadata;
            if (meta == null || string.IsNullOrEmpty(meta.PathArchive))
            {
                Interlocked.Exchange(ref _isUpdating, 0);
                onStatusChanged?.Invoke("MODOPTIONS_NRM_UPD_ZIP_ONLY".DialogCleanOrNull() ?? "Solo disponible en ZIP");
                return;
            }

            onStatusChanged?.Invoke("MODOPTIONS_NRM_UPD_CHECKING".DialogCleanOrNull() ?? "Buscando...");

            _ = Task.Run(async () =>
            {
                string tempZip = null;
                try
                {
                    using var client = new HttpClient
                    {
                        Timeout = TimeSpan.FromSeconds(25)
                    };
                    string modVer = meta.VersionString ?? "1.7.1";
                    client.DefaultRequestHeaders.UserAgent.ParseAdd($"NRM-Updater/{modVer}");
                    client.DefaultRequestHeaders.TryAddWithoutValidation("Cache-Control", "no-cache");

                    ModUpdateInfo remote = null;
                    string[] urls = { PrimaryUpdateManifestUrl, SecondaryUpdateManifestUrl, FallbackUpdateManifestUrl };
                    for (int i = 0; i < urls.Length; i++)
                    {
                        try
                        {
                            string manifestUrl = $"{urls[i]}?t={DateTimeOffset.UtcNow.ToUnixTimeMilliseconds()}";
                            string yaml = await client.GetStringAsync(manifestUrl).ConfigureAwait(false);
                            remote = ParseManifestYaml(yaml);
                            if (remote != null)
                            {
                                break;
                            }
                        }
                        catch
                        {
                            // Prueba siguiente espejo.
                        }
                    }

                    if (remote == null || string.IsNullOrWhiteSpace(remote.URL))
                    {
                        throw new InvalidOperationException("No se pudo obtener update.yaml de NRM.");
                    }

                    if (!IsRemoteVersionNewer(meta.Version, remote.Version))
                    {
                        string upToDateFmt = "MODOPTIONS_NRM_UPD_UP_TO_DATE".DialogCleanOrNull() ?? "Al día (v{0})";
                        onStatusChanged?.Invoke(string.Format(upToDateFmt, meta.VersionString ?? remote.Version));
                        return;
                    }

                    string dlFmt = "MODOPTIONS_NRM_UPD_DOWNLOADING".DialogCleanOrNull() ?? "Descargando v{0}...";
                    onStatusChanged?.Invoke(string.Format(dlFmt, remote.Version));

                    tempZip = Path.Combine(Path.GetTempPath(), $"NRM_upd_{Guid.NewGuid():N}.zip");
                    using (HttpResponseMessage resp = await client.GetAsync(remote.URL, HttpCompletionOption.ResponseHeadersRead).ConfigureAwait(false))
                    {
                        resp.EnsureSuccessStatusCode();
                        await using Stream remoteStream = await resp.Content.ReadAsStreamAsync().ConfigureAwait(false);
                        await using FileStream fs = File.Create(tempZip);
                        await remoteStream.CopyToAsync(fs).ConfigureAwait(false);
                    }

                    ModUpdaterHelper.VerifyChecksum(remote, tempZip);

                    onStatusChanged?.Invoke("MODOPTIONS_NRM_UPD_INSTALLING".DialogCleanOrNull() ?? "Instalando...");
                    ModUpdaterHelper.InstallModUpdate(remote, meta, tempZip);
                    tempZip = null;

                    onStatusChanged?.Invoke("MODOPTIONS_NRM_UPD_RESTARTING".DialogCleanOrNull() ?? "Reiniciando juego...");
                    _ = MainThreadHelper.Schedule(() => Everest.QuickFullRestart());
                }
                catch (Exception ex)
                {
                    Logger.Log(LogLevel.Warn, ModName, $"Error en actualización directa de NRM: {ex.Message}");
                    onStatusChanged?.Invoke("MODOPTIONS_NRM_UPD_FAILED".DialogCleanOrNull() ?? "Error al actualizar");
                }
                finally
                {
                    if (!string.IsNullOrEmpty(tempZip) && File.Exists(tempZip))
                    {
                        try
                        {
                            File.Delete(tempZip);
                        }
                        catch
                        {
                            // Ignora errores al limpiar el zip temporal.
                        }
                    }
                    Interlocked.Exchange(ref _isUpdating, 0);
                }
            });
        }
    }
}
