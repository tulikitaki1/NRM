using System;
using System.Collections.Generic;

namespace NRM
{
    /// <summary>
    /// Controla la secuencia tipo Rainbow que envía todos los emotes de la rueda en orden
    /// sin modificar ni desorganizar la lista original.
    /// </summary>
    public sealed class NrmRainbowEmoteController
    {
        public const float EmoteInterval = 0.15f;

        private float _timer;

        public bool IsActive { get; private set; }
        public int NextIndex { get; private set; }

        /// <summary>
        /// Detiene inmediatamente la secuencia Rainbow y reinicia su cursor.
        /// </summary>
        public void Reset()
        {
            IsActive = false;
            NextIndex = 0;
            _timer = 0f;
        }

        /// <summary>
        /// Avanza un frame la secuencia Rainbow y devuelve el siguiente emote a enviar, o null si no toca enviar en este frame.
        /// </summary>
        public string Step(bool canRun, bool togglePressed, IReadOnlyList<string> emotes, float rawDeltaTime)
        {
            if (!canRun || emotes == null || emotes.Count == 0)
            {
                Reset();
                return null;
            }

            if (togglePressed)
            {
                if (IsActive)
                {
                    Reset();
                    return null;
                }

                NextIndex = 0;
                string first = TryDequeueNextEmote(emotes);
                if (first != null && NextIndex < emotes.Count)
                {
                    IsActive = true;
                    _timer = EmoteInterval;
                }
                else
                {
                    Reset();
                }

                return first;
            }

            if (!IsActive)
            {
                return null;
            }

            _timer -= MathF.Max(0f, rawDeltaTime);
            if (_timer > 0f)
            {
                return null;
            }

            string next = TryDequeueNextEmote(emotes);
            if (next != null && NextIndex < emotes.Count)
            {
                _timer += EmoteInterval;
                if (_timer <= 0f)
                {
                    _timer = EmoteInterval;
                }
            }
            else
            {
                Reset();
            }

            return next;
        }

        private string TryDequeueNextEmote(IReadOnlyList<string> emotes)
        {
            while (NextIndex < emotes.Count)
            {
                string candidate = NrmEmoteConfig.RepairUnsafeEmote(emotes[NextIndex]);
                NextIndex++;
                if (!string.IsNullOrWhiteSpace(candidate))
                {
                    return candidate;
                }
            }

            return null;
        }
    }
}
