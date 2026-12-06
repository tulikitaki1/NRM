using System;
using System.Collections.Generic;
using Celeste;
using Celeste.Mod.CelesteNet.Client;
using Celeste.Mod.CelesteNet.Client.Entities;
using Microsoft.Xna.Framework;
using Monocle;

namespace NRM
{
    /// <summary>
    /// Entidad visual de la rueda de emotes adaptada de GhostEmoteWheel de CelesteNet para control con teclado.
    /// </summary>
    public sealed class NrmEmoteWheel : Entity
    {
        public Entity Tracking;
        public float Alpha = 1f;
        private float time;

        public bool Shown;
        private bool popupShown;
        private float popupTime = 100f;

        private bool timeRateSet;
        public readonly HashSet<string> TimeRateSkip = new HashSet<string>();
        public float TimeSkipForcedDelay = -1f;
        public bool ForceSetTimeRate;

        public float Angle;
        public int Selected = -1;
        private int prevSelected = -1;
        private float selectedTime;

        public int PageIndex;
        public int TotalPages = 1;
        public IReadOnlyList<string> Emotes = Array.Empty<string>();

        public readonly MTexture BG;
        public readonly MTexture Line;
        public readonly MTexture Indicator;

        public Color TextSelectColorA = Calc.HexToColor("84FF54");
        public Color TextSelectColorB = Calc.HexToColor("FCFF59");

        public NrmEmoteWheel(Entity tracking)
            : base(Vector2.Zero)
        {
            Tracking = tracking;
            Tag = TagsExt.SubHUD;
            Depth = -1;

            BG = GFX.Gui.Has("celestenet/iconwheel/bg") ? GFX.Gui["celestenet/iconwheel/bg"] : null;
            Line = GFX.Gui.Has("celestenet/iconwheel/line") ? GFX.Gui["celestenet/iconwheel/line"] : null;
            Indicator = GFX.Gui.Has("celestenet/iconwheel/indicator") ? GFX.Gui["celestenet/iconwheel/indicator"] : null;
        }

        public override void Update()
        {
            if (TimeRateSkip.Contains("EmptySpaceHeart") && TimeSkipForcedDelay <= 0f)
            {
                Level level = Engine.Scene as Level;
                if (level != null && !level.InCutscene)
                {
                    TimeRateSkip.Remove("EmptySpaceHeart");
                }
            }

            if (TimeSkipForcedDelay >= 0f)
            {
                TimeSkipForcedDelay -= Engine.RawDeltaTime;
            }

#pragma warning disable CS0618 // Mismo comportamiento de ralentización que GhostEmoteWheel de CelesteNet
            if (Engine.TimeRate > 0.05f && (TimeRateSkip.Count == 0 || ForceSetTimeRate))
            {
                if (Shown && !timeRateSet)
                {
                    Engine.TimeRate = 0.25f;
                    timeRateSet = true;
                }
                else if (!Shown && timeRateSet)
                {
                    Engine.TimeRate = 1f;
                    timeRateSet = false;
                }
            }
#pragma warning restore CS0618

            base.Update();

            if (Tracking == null || Tracking.Scene != Scene)
            {
                RestoreTimeRate();
                RemoveSelf();
            }
        }

        public override void Removed(Scene scene)
        {
            RestoreTimeRate();
            base.Removed(scene);
        }

        public override void SceneEnd(Scene scene)
        {
            RestoreTimeRate();
            base.SceneEnd(scene);
        }

        public void RestoreTimeRate()
        {
            if (timeRateSet)
            {
#pragma warning disable CS0618
                Engine.TimeRate = 1f;
#pragma warning restore CS0618
                timeRateSet = false;
            }
        }

        public override void Render()
        {
            base.Render();

            IReadOnlyList<string> emotes = Emotes;
            if (emotes == null || emotes.Count == 0 || BG == null)
            {
                return;
            }

            time += Engine.RawDeltaTime;

            if (!Shown)
            {
                Selected = -1;
            }

            selectedTime += Engine.RawDeltaTime;
            if (prevSelected != Selected)
            {
                selectedTime = 0f;
                prevSelected = Selected;
            }

            popupTime += Engine.RawDeltaTime;
            if (Shown && !popupShown)
            {
                popupTime = 0f;
            }
            else if ((Shown && popupTime > 1f) || (!Shown && popupTime < 1f))
            {
                popupTime = 1f;
            }

            popupShown = Shown;

            float popupAlpha;
            float popupScale;
            if (popupTime < 0.1f)
            {
                float t = popupTime / 0.1f;
                popupAlpha = Ease.CubeOut(t);
                popupScale = Ease.ElasticOut(t);
            }
            else if (popupTime < 1f)
            {
                popupAlpha = 1f;
                popupScale = 1f;
            }
            else
            {
                float t = (popupTime - 1f) / 0.2f;
                popupAlpha = 1f - Ease.CubeIn(t);
                popupScale = 1f - 0.2f * Ease.CubeIn(t);
            }

            float alpha = Alpha * popupAlpha;
            if (alpha <= 0f)
            {
                return;
            }

            if (Tracking == null)
            {
                return;
            }

            Level level = SceneAs<Level>();
            if (level == null)
            {
                return;
            }

            float scale = popupScale * CelesteNetClientUtils.GetScreenScale(level);
            float radius = BG.Width * 0.5f * 0.75f * scale;

            CelesteNetClientUtils.GetClampedScreenPos(Tracking.Position, level, out Vector2 center, radius, radius, 0f, -8f);

            Color wheelTint = Color.White * alpha * alpha * alpha;
            BG.DrawCentered(center, wheelTint, Vector2.One * scale);

            if (Indicator != null && Shown && Selected >= 0)
            {
                Indicator.DrawCentered(center, wheelTint, Vector2.One * scale, Angle);
            }

            float selectedScale = 1.2f
                - 0.2f * Calc.Clamp(Ease.CubeOut(selectedTime / 0.1f), 0f, 1f)
                + (float)Math.Sin(time * 1.8f) * 0.05f;

            int count = emotes.Count;
            for (int i = 0; i < count; i++)
            {
                if (Line != null && count > 1)
                {
                    float lineAngle = (i + 0.5f) / count * 2f * (float)Math.PI;
                    Line.DrawCentered(center, wheelTint, Vector2.One * scale, lineAngle);
                }

                string emote = emotes[i];
                if (string.IsNullOrEmpty(emote))
                {
                    continue;
                }

                float itemAngle = (float)i / count * 2f * (float)Math.PI;
                Vector2 itemPos = center + new Vector2((float)Math.Cos(itemAngle), (float)Math.Sin(itemAngle)) * radius;

                bool isSelected = Selected == i;

                if (GhostEmote.IsIcon(emote))
                {
                    MTexture icon = GhostEmote.GetIcon(emote, isSelected ? selectedTime : 0f);
                    if (icon == null)
                    {
                        continue;
                    }

                    Vector2 iconSize = new Vector2(icon.Width, icon.Height);
                    float iconScale = GhostEmote.Size / Math.Max(iconSize.X, iconSize.Y) * 0.24f * scale;
                    float iconAlpha = !isSelected
                        ? 0.7f
                        : (Calc.BetweenInterval(selectedTime, 0.1f) ? 0.9f : 1f);

                    icon.DrawCentered(
                        itemPos,
                        Color.White * iconAlpha * alpha,
                        Vector2.One * (isSelected ? selectedScale : 1f) * iconScale
                    );
                }
                else
                {
                    Vector2 textSize = CelesteNetClientFont.Measure(emote);
                    float maxDim = Math.Max(textSize.X, textSize.Y);
                    if (maxDim <= 0f)
                    {
                        continue;
                    }

                    float textScale = GhostEmote.Size / maxDim * 0.24f * scale;
                    Color textColor = !isSelected
                        ? Color.LightSlateGray
                        : (Calc.BetweenInterval(selectedTime, 0.1f) ? TextSelectColorA : TextSelectColorB);

                    CelesteNetClientFont.DrawOutline(
                        emote,
                        itemPos,
                        new Vector2(0.5f, 0.5f),
                        Vector2.One * (isSelected ? selectedScale : 1f) * textScale,
                        textColor * alpha,
                        2f,
                        Color.Black * alpha * alpha * alpha
                    );
                }
            }

            if (TotalPages > 1)
            {
                string pageText = $"{PageIndex + 1}/{TotalPages}";
                CelesteNetClientFont.DrawOutline(
                    pageText,
                    center,
                    new Vector2(0.5f, 0.5f),
                    Vector2.One * 0.22f * scale,
                    Color.White * (alpha * 0.85f),
                    2f,
                    Color.Black * (alpha * alpha * alpha)
                );
            }
        }
    }
}
