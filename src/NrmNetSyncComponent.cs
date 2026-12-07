using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Text;
using System.Threading;
using Celeste.Mod;
using Celeste.Mod.CelesteNet;
using Celeste.Mod.CelesteNet.Client;
using Celeste.Mod.CelesteNet.Client.Components;
using Celeste.Mod.CelesteNet.DataTypes;
using Microsoft.Xna.Framework;
using EverestLogger = Celeste.Mod.Logger;
using EverestLogLevel = Celeste.Mod.LogLevel;

namespace NRM.Net
{
    /// <summary>
    /// Información registrada de otro jugador con NRM conectado a CelesteNet.
    /// </summary>
    public sealed class NrmPeerInfo
    {
        public uint Id;
        public string Name;
        public string DisplayName;
        public string FullName;
        public int EmoteCount;
        public DateTime LastSeenUtc;
    }

    /// <summary>
    /// Candidato en línea al listar jugadores para copiar emotes.
    /// </summary>
    public sealed class NrmPlayerCandidate
    {
        public uint Id { get; }
        public string Name { get; }
        public string DisplayName { get; }
        public string FullName { get; }
        public bool HasNrmPeer { get; }
        public int EmoteCount { get; }

        public NrmPlayerCandidate(uint id, string name, string displayName, string fullName, bool hasNrmPeer, int emoteCount)
        {
            Id = id;
            Name = name ?? string.Empty;
            DisplayName = !string.IsNullOrWhiteSpace(displayName) ? displayName : (name ?? string.Empty);
            FullName = !string.IsNullOrWhiteSpace(fullName) ? fullName : DisplayName;
            HasNrmPeer = hasNrmPeer;
            EmoteCount = emoteCount;
        }
    }

    /// <summary>
    /// Componente silencioso de CelesteNet para descubrir usuarios con NRM y copiar emotes en caliente sin usar chat público.
    /// </summary>
    public sealed class NrmNetSyncComponent : CelesteNetGameComponent
    {
        private const double RequestTimeoutSeconds = 4.0;

        private sealed class PendingEmoteRequest
        {
            public ushort RequestId;
            public uint TargetPlayerId;
            public string TargetDisplayName;
            public DateTime CreatedUtc;
        }

        private readonly ConcurrentDictionary<uint, NrmPeerInfo> _peers = new ConcurrentDictionary<uint, NrmPeerInfo>();
        private readonly ConcurrentDictionary<uint, DateTime> _lastReplySentUtc = new ConcurrentDictionary<uint, DateTime>();
        private readonly ConcurrentDictionary<ushort, PendingEmoteRequest> _pendingRequests = new ConcurrentDictionary<ushort, PendingEmoteRequest>();

        private int _nextRequestId;
        private static int _localChatIdCounter;
        private bool _disposed;

        public bool IsConnected =>
            !_disposed &&
            Client != null &&
            Client.IsAlive &&
            Client.IsReady &&
            Client.PlayerInfo != null;

        public uint LocalPlayerId => Client?.PlayerInfo?.ID ?? 0u;

        public NrmNetSyncComponent(CelesteNetClientContext context, Game game)
            : base(context, game)
        {
            Visible = false;
            Persistent = true;
            AutoDispose = false;
        }

        public override void Init()
        {
            try
            {
                DataContext data = Client?.Data;
                if (data != null)
                {
                    Type[] required =
                    {
                        typeof(DataNrmHello),
                        typeof(DataNrmEmoteRequest),
                        typeof(DataNrmEmoteList),
                        typeof(DataNrmEmoteColor)
                    };

                    List<Type> missing = null;
                    for (int i = 0; i < required.Length; i++)
                    {
                        if (!data.DataTypeToID.ContainsKey(required[i]))
                        {
                            missing ??= new List<Type>(required.Length);
                            missing.Add(required[i]);
                        }
                    }

                    if (missing != null && missing.Count > 0)
                    {
                        data.RescanDataTypes(missing.ToArray());
                    }
                }

                EverestLogger.Log(EverestLogLevel.Info, "NRM", "Componente P2P silencioso NRM inicializado en CelesteNet.");
            }
            catch (Exception ex)
            {
                EverestLogger.Log(EverestLogLevel.Warn, "NRM", $"No se pudieron registrar paquetes NRM: {ex.Message}");
            }

            base.Init();
            SendHello(isReply: false);
        }

        public override void Update(GameTime gameTime)
        {
            base.Update(gameTime);

            if (_pendingRequests.IsEmpty)
            {
                return;
            }

            DateTime now = DateTime.UtcNow;
            foreach (KeyValuePair<ushort, PendingEmoteRequest> pair in _pendingRequests)
            {
                if ((now - pair.Value.CreatedUtc).TotalSeconds >= RequestTimeoutSeconds &&
                    _pendingRequests.TryRemove(pair.Key, out PendingEmoteRequest expired))
                {
                    PostLocalChatMessage(
                        $"[NRM] {expired.TargetDisplayName} no respondió (puede que no tenga NRM o esté en otra versión).",
                        Color.Orange);
                }
            }
        }

        public void Handle(CelesteNetConnection con, DataNrmHello data)
        {
            if (_disposed || data?.Player == null || data.Player.ID == 0u || data.Player.ID == LocalPlayerId)
            {
                return;
            }

            string cleanDisplay = StripColorTags(data.Player.DisplayName ?? data.Player.Name);
            _peers[data.Player.ID] = new NrmPeerInfo
            {
                Id = data.Player.ID,
                Name = data.Player.Name ?? string.Empty,
                DisplayName = !string.IsNullOrWhiteSpace(cleanDisplay) ? cleanDisplay : (data.Player.Name ?? $"#{data.Player.ID}"),
                FullName = data.Player.FullName ?? data.Player.Name ?? string.Empty,
                EmoteCount = data.EmoteCount,
                LastSeenUtc = DateTime.UtcNow
            };

            if (!data.IsReply)
            {
                DateTime now = DateTime.UtcNow;
                if (!_lastReplySentUtc.TryGetValue(data.Player.ID, out DateTime lastReply) ||
                    (now - lastReply).TotalSeconds >= 2.0)
                {
                    _lastReplySentUtc[data.Player.ID] = now;
                    SendHello(isReply: true);
                }
            }
        }

        public void Handle(CelesteNetConnection con, DataNrmEmoteRequest data)
        {
            if (_disposed || data?.Player == null || data.Player.ID == 0u || !IsConnected)
            {
                return;
            }

            if (data.TargetPlayerId != LocalPlayerId || data.Player.ID == LocalPlayerId)
            {
                return;
            }

            try
            {
                string[] ownEmotes = NrmModule.Instance?.EmoteConfig?.Emotes ?? Array.Empty<string>();
                Client.Send(new DataNrmEmoteList
                {
                    Player = Client.PlayerInfo,
                    ProtocolVersion = NrmProtocolConstants.CurrentProtocolVersion,
                    TargetPlayerId = data.Player.ID,
                    RequestId = data.RequestId,
                    Emotes = ownEmotes
                });
            }
            catch (Exception ex)
            {
                EverestLogger.Log(EverestLogLevel.Warn, "NRM", $"Error respondiendo emotes P2P: {ex.Message}");
            }
        }

        public void Handle(CelesteNetConnection con, DataNrmEmoteList data)
        {
            if (_disposed || data?.Player == null || !IsConnected)
            {
                return;
            }

            if (data.TargetPlayerId != LocalPlayerId)
            {
                return;
            }

            if (!_pendingRequests.TryRemove(data.RequestId, out PendingEmoteRequest req))
            {
                return;
            }

            string senderName = !string.IsNullOrWhiteSpace(req.TargetDisplayName)
                ? req.TargetDisplayName
                : StripColorTags(data.Player.DisplayName ?? data.Player.Name ?? $"#{data.Player.ID}");

            string[] incoming = data.Emotes ?? Array.Empty<string>();

            MainThreadHelper.Schedule(() =>
            {
                NrmModule module = NrmModule.Instance;
                NrmEmoteConfig config = module?.EmoteConfig;
                if (config == null)
                {
                    return;
                }

                string[] merged = NrmEmoteConfig.MergeEmotes(config.Emotes, incoming, out int addedCount);
                if (addedCount > 0)
                {
                    module.ApplyEmotesAndPersist(merged);
                    PostLocalChatMessage(
                        $"[NRM] Copiados {addedCount} emotes nuevos de {senderName} (total: {merged.Length}).",
                        Color.LightGreen);
                }
                else
                {
                    PostLocalChatMessage(
                        $"[NRM] {senderName} no tiene emotes nuevos que no tengas ya ({incoming.Length} revisados).",
                        Color.LightSkyBlue);
                }
            });
        }

        public void Handle(CelesteNetConnection con, DataNrmEmoteColor data)
        {
            if (_disposed || data?.Player == null || data.Player.ID == 0u || !IsConnected)
            {
                return;
            }

            if (data.Player.ID == LocalPlayerId || string.IsNullOrWhiteSpace(data.Text))
            {
                return;
            }

            uint rgb = data.ColorRgb & 0x00FFFFFFu;
            if (rgb == 0x00FFFFFFu)
            {
                NrmColoredEmoteRenderer.ClearRecentColor(data.Player.ID, data.Text);
                return;
            }

            Color color = new Color(
                (int)((rgb >> 16) & 0xFFu),
                (int)((rgb >> 8) & 0xFFu),
                (int)(rgb & 0xFFu));
            NrmColoredEmoteRenderer.RecordRecentColor(data.Player.ID, data.Text, color);
        }

        public void SendEmoteColor(string plainText, Color color)
        {
            if (!IsConnected || string.IsNullOrWhiteSpace(plainText))
            {
                return;
            }

            try
            {
                uint rgb = ((uint)color.R << 16) | ((uint)color.G << 8) | color.B;
                Client.Send(new DataNrmEmoteColor
                {
                    Player = Client.PlayerInfo,
                    ProtocolVersion = NrmProtocolConstants.CurrentProtocolVersion,
                    Text = plainText.Trim(),
                    ColorRgb = rgb & 0x00FFFFFFu
                });
            }
            catch (Exception ex)
            {
                EverestLogger.Log(EverestLogLevel.Warn, "NRM", $"Error enviando color de emote P2P: {ex.Message}");
            }
        }

        public void RequestEmotesByQuery(string query)
        {
            if (!IsConnected)
            {
                PostLocalChatMessage("[NRM] Debes estar conectado a CelesteNet para copiar emotes.", Color.OrangeRed);
                return;
            }

            List<NrmPlayerCandidate> candidates = GetPlayerCopyCandidates();

            if (string.IsNullOrWhiteSpace(query))
            {
                var nrmNames = new List<string>();
                for (int i = 0; i < candidates.Count; i++)
                {
                    if (candidates[i].HasNrmPeer)
                    {
                        nrmNames.Add($"{candidates[i].DisplayName} ({candidates[i].EmoteCount})");
                    }
                }

                string peersText = nrmNames.Count > 0
                    ? string.Join(", ", nrmNames)
                    : "ninguno detectado aún";
                PostLocalChatMessage(
                    $"[NRM] Uso: /pr <jugador> (silencioso, nadie lo ve). Jugadores con NRM: {peersText}.",
                    Color.Gold);
                return;
            }

            NrmPlayerCandidate match = FindMatchingPlayer(candidates, query, out List<NrmPlayerCandidate> ambiguous);
            if (ambiguous != null && ambiguous.Count > 1)
            {
                var names = new List<string>(ambiguous.Count);
                for (int i = 0; i < ambiguous.Count && i < 6; i++)
                {
                    names.Add(ambiguous[i].DisplayName);
                }
                PostLocalChatMessage(
                    $"[NRM] Hay varios jugadores que coinciden con '{query}': {string.Join(", ", names)}. Escribe más letras.",
                    Color.Gold);
                return;
            }

            if (match == null)
            {
                PostLocalChatMessage($"[NRM] No se encontró ningún jugador llamado '{query}' en CelesteNet.", Color.OrangeRed);
                return;
            }

            RequestEmotesFromPlayer(match.Id, match.DisplayName);
        }

        public void RequestEmotesFromPlayer(uint targetPlayerId, string targetDisplayName)
        {
            if (!IsConnected)
            {
                PostLocalChatMessage("[NRM] No estás conectado a CelesteNet.", Color.OrangeRed);
                return;
            }

            if (targetPlayerId == 0u || targetPlayerId == LocalPlayerId)
            {
                return;
            }

            SendHello(isReply: false);

            ushort requestId = unchecked((ushort)Interlocked.Increment(ref _nextRequestId));
            if (requestId == 0)
            {
                requestId = unchecked((ushort)Interlocked.Increment(ref _nextRequestId));
            }

            string cleanName = string.IsNullOrWhiteSpace(targetDisplayName) ? $"#{targetPlayerId}" : targetDisplayName;
            _pendingRequests[requestId] = new PendingEmoteRequest
            {
                RequestId = requestId,
                TargetPlayerId = targetPlayerId,
                TargetDisplayName = cleanName,
                CreatedUtc = DateTime.UtcNow
            };

            try
            {
                Client.Send(new DataNrmEmoteRequest
                {
                    Player = Client.PlayerInfo,
                    ProtocolVersion = NrmProtocolConstants.CurrentProtocolVersion,
                    TargetPlayerId = targetPlayerId,
                    RequestId = requestId
                });

                PostLocalChatMessage($"[NRM] Pidiendo emotes de {cleanName} en silencio...", Color.LightGray);
            }
            catch (Exception ex)
            {
                _pendingRequests.TryRemove(requestId, out _);
                EverestLogger.Log(EverestLogLevel.Warn, "NRM", $"Error enviando solicitud NRM P2P: {ex.Message}");
                PostLocalChatMessage($"[NRM] No se pudo consultar a {cleanName}.", Color.OrangeRed);
            }
        }

        public List<NrmPlayerCandidate> GetPlayerCopyCandidates()
        {
            var result = new List<NrmPlayerCandidate>();
            if (!IsConnected)
            {
                return result;
            }

            var seenIds = new HashSet<uint>();
            uint localId = LocalPlayerId;

            try
            {
                DataPlayerInfo[] onlinePlayers = Client?.Data?.GetRefs<DataPlayerInfo>();
                if (onlinePlayers != null)
                {
                    for (int i = 0; i < onlinePlayers.Length; i++)
                    {
                        DataPlayerInfo p = onlinePlayers[i];
                        if (p == null || p.ID == 0u || p.ID == localId || !seenIds.Add(p.ID))
                        {
                            continue;
                        }

                        bool hasNrm = _peers.TryGetValue(p.ID, out NrmPeerInfo peer);
                        string display = StripColorTags(p.DisplayName ?? p.Name);
                        string full = StripColorTags(p.FullName ?? p.Name);
                        result.Add(new NrmPlayerCandidate(
                            p.ID,
                            StripColorTags(p.Name),
                            display,
                            full,
                            hasNrm,
                            hasNrm ? peer.EmoteCount : 0));
                    }
                }
            }
            catch
            {
                // Ignora errores si DataContext cambia durante desconexión.
            }

            foreach (NrmPeerInfo peer in _peers.Values)
            {
                if (peer.Id != 0u && peer.Id != localId && seenIds.Add(peer.Id))
                {
                    result.Add(new NrmPlayerCandidate(
                        peer.Id,
                        peer.Name,
                        peer.DisplayName,
                        peer.FullName,
                        true,
                        peer.EmoteCount));
                }
            }

            result.Sort((a, b) =>
            {
                int cmp = b.HasNrmPeer.CompareTo(a.HasNrmPeer);
                return cmp != 0 ? cmp : string.Compare(a.DisplayName, b.DisplayName, StringComparison.OrdinalIgnoreCase);
            });

            return result;
        }

        /// <summary>
        /// Busca el jugador que mejor coincide con el texto ingresado (exacto, prefijo o subcadena).
        /// </summary>
        public static NrmPlayerCandidate FindMatchingPlayer(
            IEnumerable<NrmPlayerCandidate> players,
            string query,
            out List<NrmPlayerCandidate> ambiguousMatches)
        {
            ambiguousMatches = null;
            if (players == null || string.IsNullOrWhiteSpace(query))
            {
                return null;
            }

            string cleanQuery = StripColorTags(query).Trim();
            if (cleanQuery.Length == 0)
            {
                return null;
            }

            var exact = new List<NrmPlayerCandidate>();
            var prefix = new List<NrmPlayerCandidate>();
            var substring = new List<NrmPlayerCandidate>();

            foreach (NrmPlayerCandidate p in players)
            {
                if (p == null)
                {
                    continue;
                }

                int tier = MatchCandidateTier(p, cleanQuery);
                switch (tier)
                {
                    case 3:
                        exact.Add(p);
                        break;
                    case 2:
                        prefix.Add(p);
                        break;
                    case 1:
                        substring.Add(p);
                        break;
                }
            }

            List<NrmPlayerCandidate> bestTier = exact.Count > 0
                ? exact
                : (prefix.Count > 0 ? prefix : substring);

            if (bestTier.Count == 0)
            {
                return null;
            }

            if (bestTier.Count == 1)
            {
                return bestTier[0];
            }

            ambiguousMatches = bestTier;
            return null;
        }

        /// <summary>
        /// Elimina etiquetas de color tipo CelesteNet ({#RRGGBB}) para comparar nombres de jugador limpiamente.
        /// </summary>
        public static string StripColorTags(string input)
        {
            if (string.IsNullOrEmpty(input))
            {
                return string.Empty;
            }

            if (input.IndexOf('{') < 0)
            {
                return input;
            }

            var sb = new StringBuilder(input.Length);
            bool insideBraces = false;
            for (int i = 0; i < input.Length; i++)
            {
                char c = input[i];
                if (c == '{')
                {
                    insideBraces = true;
                    continue;
                }

                if (c == '}' && insideBraces)
                {
                    insideBraces = false;
                    continue;
                }

                if (!insideBraces)
                {
                    sb.Append(c);
                }
            }

            return sb.ToString();
        }

        public void PostLocalChatMessage(string text, Color color)
        {
            PostLocalChatMessage(Context?.Chat, text, color);
        }

        internal static void PostLocalChatMessage(CelesteNetChatComponent chat, string text, Color color)
        {
            if (chat == null || string.IsNullOrWhiteSpace(text))
            {
                return;
            }

            var msg = new DataChat
            {
                ID = unchecked(uint.MaxValue - (uint)Interlocked.Increment(ref _localChatIdCounter)),
                CreatedByServer = true,
                Player = new DataPlayerInfo
                {
                    ID = 0u,
                    Name = "NRM",
                    FullName = "NRM",
                    DisplayName = "NRM"
                },
                Tag = string.Empty,
                Text = text,
                Color = color,
                Date = DateTime.UtcNow,
                ReceivedDate = DateTime.UtcNow
            };

            lock (chat.Log)
            {
                chat.Log.Add(msg);
                chat.LogSpecial.Add(msg);
            }
        }

        private void SendHello(bool isReply)
        {
            if (!IsConnected)
            {
                return;
            }

            try
            {
                int count = NrmModule.Instance?.EmoteConfig?.Emotes?.Length ?? 0;
                Client.Send(new DataNrmHello
                {
                    Player = Client.PlayerInfo,
                    ProtocolVersion = NrmProtocolConstants.CurrentProtocolVersion,
                    EmoteCount = (ushort)Math.Clamp(count, 0, ushort.MaxValue),
                    IsReply = isReply
                });
            }
            catch (Exception ex)
            {
                EverestLogger.Log(EverestLogLevel.Warn, "NRM", $"Error enviando presencia NRM: {ex.Message}");
            }
        }

        private static int MatchCandidateTier(NrmPlayerCandidate candidate, string query)
        {
            string[] fields = { candidate.DisplayName, candidate.Name, candidate.FullName };
            int bestTier = 0;

            for (int i = 0; i < fields.Length; i++)
            {
                string f = StripColorTags(fields[i]).Trim();
                if (f.Length == 0)
                {
                    continue;
                }

                if (string.Equals(f, query, StringComparison.OrdinalIgnoreCase))
                {
                    return 3;
                }

                if (f.StartsWith(query, StringComparison.OrdinalIgnoreCase))
                {
                    bestTier = Math.Max(bestTier, 2);
                }
                else if (f.IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    bestTier = Math.Max(bestTier, 1);
                }
            }

            return bestTier;
        }

        public override void Disconnect(bool forceDispose = false)
        {
            _peers.Clear();
            _lastReplySentUtc.Clear();
            _pendingRequests.Clear();
            base.Disconnect(forceDispose);
        }

        protected override void Dispose(bool disposing)
        {
            _disposed = true;
            _peers.Clear();
            _lastReplySentUtc.Clear();
            _pendingRequests.Clear();
            base.Dispose(disposing);
        }
    }
}
