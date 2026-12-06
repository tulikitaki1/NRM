using System;
using System.Reflection;
using Celeste.Mod.CelesteNet.Client.Components;
using Microsoft.Xna.Framework;
using MonoMod.RuntimeDetour;
using NRM.Net;

namespace NRM
{
    /// <summary>
    /// Intercepta el envío local del chat de CelesteNet para ejecutar /pr (y /nr, /nrm) en silencio sin enviar nada al servidor ni a otros jugadores.
    /// </summary>
    public static class NrmChatCommandHook
    {
        private delegate void OrigChatSend(CelesteNetChatComponent self, string text);

        private static readonly string[] CommandPrefixes = { "/pr", "/nr", "/nrm" };
        private static Hook _chatSendHook;

        public static void Load()
        {
            if (_chatSendHook != null)
            {
                return;
            }

            MethodInfo miSend = typeof(CelesteNetChatComponent).GetMethod(
                nameof(CelesteNetChatComponent.Send),
                BindingFlags.Public | BindingFlags.Instance,
                null,
                new[] { typeof(string) },
                null);

            if (miSend != null)
            {
                _chatSendHook = new Hook(miSend, HookChatSend);
            }
        }

        public static void Unload()
        {
            _chatSendHook?.Dispose();
            _chatSendHook = null;
        }

        /// <summary>
        /// Detecta si el mensaje escrito en chat es /pr, /nr o /nrm (con o sin nombre de jugador).
        /// </summary>
        public static bool TryParseCopyCommand(string rawText, out string targetQuery)
        {
            targetQuery = null;
            if (string.IsNullOrWhiteSpace(rawText))
            {
                return false;
            }

            string trimmed = rawText.Trim();
            for (int i = 0; i < CommandPrefixes.Length; i++)
            {
                string prefix = CommandPrefixes[i];
                if (!trimmed.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                if (trimmed.Length == prefix.Length)
                {
                    targetQuery = string.Empty;
                    return true;
                }

                if (char.IsWhiteSpace(trimmed[prefix.Length]))
                {
                    targetQuery = trimmed.Substring(prefix.Length).Trim();
                    return true;
                }
            }

            return false;
        }

        private static void HookChatSend(OrigChatSend orig, CelesteNetChatComponent self, string text)
        {
            if (TryParseCopyCommand(text, out string targetQuery))
            {
                NrmNetSyncComponent netComp = NrmModule.GetActiveNetComponent();
                if (netComp != null)
                {
                    netComp.RequestEmotesByQuery(targetQuery);
                }
                else
                {
                    NrmNetSyncComponent.PostLocalChatMessage(
                        self,
                        "[NRM] Debes estar conectado a CelesteNet para usar /pr <jugador>.",
                        Color.OrangeRed);
                }

                return;
            }

            orig(self, text);
        }
    }
}
