using System.Collections.Generic;
using Celeste;
using Celeste.Mod;
using Microsoft.Xna.Framework;
using Monocle;
using NRM.Net;

namespace NRM
{
    /// <summary>
    /// Menú dentro del juego para elegir a un jugador conectado y copiar sus emotes faltantes.
    /// </summary>
    public sealed class NrmCopyPlayerEmotesUI : TextMenu
    {
        private readonly TextMenu _parentMenu;
        private readonly bool _parentMenuWasVisible;
        private bool _restoredParent;

        public NrmCopyPlayerEmotesUI(TextMenu parentMenu)
        {
            _parentMenu = parentMenu;
            if (_parentMenu != null)
            {
                _parentMenuWasVisible = _parentMenu.Visible;
                _parentMenu.Focused = false;
                _parentMenu.Visible = false;
            }

            AutoScroll = true;
            CompactWidthMode = true;
            MinWidth = 700f;

            OnESC = OnCancel = () =>
            {
                Audio.Play(SFX.ui_main_button_back);
                CloseAndReturnFocus();
            };

            BuildList();
        }

        public override void Render()
        {
            Draw.Rect(-10f, -10f, 1940f, 1100f, Color.Black * 0.88f);
            base.Render();
        }

        public override void Removed(Scene scene)
        {
            RestoreParentMenu();
            base.Removed(scene);
        }

        public override void SceneEnd(Scene scene)
        {
            RestoreParentMenu();
            base.SceneEnd(scene);
        }

        private void BuildList()
        {
            string title = "MODOPTIONS_NRM_COPY_TITLE".DialogCleanOrNull() ?? "COPIAR EMOTES (NRM)";
            string hint = "MODOPTIONS_NRM_COPY_HINT".DialogCleanOrNull() ?? "O usa /pr <jugador> en el chat sin que nadie lo vea.";
            string backLabel = "MODOPTIONS_NRM_BACK".DialogCleanOrNull() ?? "Volver";

            Add(new Header(title));
            Add(new SubHeader(hint, topPadding: false));

            NrmNetSyncComponent netComp = NrmModule.GetActiveNetComponent();
            if (netComp == null || !netComp.IsConnected)
            {
                var disconnected = new Button("No conectado a CelesteNet.") { Disabled = true };
                Add(disconnected);
            }
            else
            {
                List<NrmPlayerCandidate> candidates = netComp.GetPlayerCopyCandidates();
                if (candidates.Count == 0)
                {
                    var empty = new Button("No hay otros jugadores conectados en CelesteNet.") { Disabled = true };
                    Add(empty);
                }
                else
                {
                    for (int i = 0; i < candidates.Count; i++)
                    {
                        NrmPlayerCandidate candidate = candidates[i];
                        string label = candidate.HasNrmPeer
                            ? $"{candidate.DisplayName}  [NRM - {candidate.EmoteCount} emotes]"
                            : candidate.DisplayName;

                        var btn = new Button(label);
                        btn.Pressed(() =>
                        {
                            Audio.Play(SFX.ui_main_button_select);
                            CloseAndReturnFocus();
                            netComp.RequestEmotesFromPlayer(candidate.Id, candidate.DisplayName);
                        });
                        Add(btn);
                    }
                }
            }

            var backBtn = new Button(backLabel);
            backBtn.Pressed(() =>
            {
                Audio.Play(SFX.ui_main_button_back);
                CloseAndReturnFocus();
            });
            Add(backBtn);

            if (Items.Count > 0)
            {
                Selection = FirstPossibleSelection;
            }

            RecalculateSize();
            Position.Y = ScrollTargetY;
        }

        private void CloseAndReturnFocus()
        {
            RestoreParentMenu();
            Close();
        }

        private void RestoreParentMenu()
        {
            if (_restoredParent)
            {
                return;
            }

            _restoredParent = true;
            if (_parentMenu != null)
            {
                _parentMenu.Visible = _parentMenuWasVisible;
                _parentMenu.Focused = true;
            }
        }
    }
}
