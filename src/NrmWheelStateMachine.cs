using System;

namespace NRM
{
    /// <summary>
    /// Snapshot de entradas por frame consumido por la máquina de estados de la rueda.
    /// </summary>
    public struct NrmWheelInput
    {
        public bool Enabled;
        public bool CanInteract;
        public WheelActivationMode Mode;
        public bool WDown;
        public bool WPressed;
        public bool WReleased;
        public bool UpDown;
        public bool DownDown;
        public bool LeftDown;
        public bool RightDown;
        public bool UpPressed;
        public bool DownPressed;
        public bool LeftPressed;
        public bool RightPressed;
        public bool CancelPressed;
        public bool ConfirmPressed;
        public bool SpamPressed;
        public bool SpamDown;
        public bool PrevPagePressed;
        public bool NextPagePressed;
        public int TotalEmotes;
        public int PageSize;
        public int ExplicitTotalPages;
        public int CurrentPageEmoteCount;
        public float RawDeltaTime;
    }

    /// <summary>
    /// Resultado de un paso de actualización de la rueda.
    /// </summary>
    public struct NrmWheelStepResult
    {
        public bool ShouldSuppressPlayerInput;
        public bool ShouldSuppressCancelAction;
        public bool ShouldSuppressOpenKeyAction;
        public int SendSlotIndex;
        public bool OpenedThisFrame;
        public bool ClosedThisFrame;
    }

    /// <summary>
    /// Máquina de estados pura para abrir/cerrar la rueda, navegar con flechas
    /// (incluyendo diagonales con gracia al soltar o giro ampliado de 12/16 casillas),
    /// cancelar y enviar.
    /// </summary>
    public sealed class NrmWheelStateMachine
    {
        public const float DiagonalGraceDuration = 0.12f;
        public const float ExpandedRepeatDelay = 0.22f;
        public const float ExpandedRepeatInterval = 0.11f;
        public const float SpamAutoRepeatDelay = 0.20f;
        public const float SpamAutoRepeatInterval = 0.12f;

        private enum ExpandedDirection
        {
            None = 0,
            Right = 1,
            Down = 2,
            Left = 3,
            Up = 4
        }

        private bool _waitForWRelease;
        private bool _wasDiagonal;
        private int _lastDiagonalDx;
        private int _lastDiagonalDy;
        private int _lastDiagonalSlot = -1;
        private float _diagonalGraceTimer;
        private ExpandedDirection _heldExpandedDir;
        private float _expandedRepeatTimer;
        private float _spamRepeatTimer;
        private int _lastSpammedSlot = -1;

        public bool IsOpen { get; private set; }
        public int Selected { get; private set; } = -1;
        public int PageIndex { get; private set; }
        public float Angle { get; private set; }

        /// <summary>
        /// Avanza un frame la lógica de la rueda y devuelve qué acción ejecutar.
        /// </summary>
        public NrmWheelStepResult Step(in NrmWheelInput input)
        {
            var result = new NrmWheelStepResult
            {
                SendSlotIndex = -1
            };

            int pageSize = input.PageSize > 0 ? input.PageSize : 8;
            bool expandedMode = pageSize > 8;
            int totalPages = input.ExplicitTotalPages > 0
                ? input.ExplicitTotalPages
                : (input.TotalEmotes > 0 ? Math.Max(1, (input.TotalEmotes + pageSize - 1) / pageSize) : 1);
            if (PageIndex < 0 || PageIndex >= totalPages)
            {
                PageIndex = 0;
            }

            if (!input.Enabled || !input.CanInteract)
            {
                if (IsOpen)
                {
                    CloseInternal(ref result);
                }

                _waitForWRelease = input.WDown;
                return result;
            }

            if (!input.WDown)
            {
                _waitForWRelease = false;
            }

            bool openedNow = false;
            if (!IsOpen)
            {
                if (input.Mode == WheelActivationMode.Hold)
                {
                    if (input.WDown && !_waitForWRelease)
                    {
                        OpenInternal(ref result);
                        openedNow = true;
                    }
                }
                else
                {
                    if (input.WPressed)
                    {
                        OpenInternal(ref result);
                        openedNow = true;
                    }
                }

                if (!IsOpen)
                {
                    return result;
                }
            }

            if (!openedNow)
            {
                if (input.CancelPressed)
                {
                    CloseInternal(ref result);
                    result.ShouldSuppressCancelAction = true;
                    if (input.Mode == WheelActivationMode.Hold && input.WDown)
                    {
                        _waitForWRelease = true;
                    }
                    return result;
                }

                if (input.Mode == WheelActivationMode.Toggle && input.WPressed)
                {
                    CloseInternal(ref result);
                    result.ShouldSuppressOpenKeyAction = true;
                    return result;
                }

                if (input.Mode == WheelActivationMode.Hold && !input.WDown)
                {
                    int pageCountOnClose = input.ExplicitTotalPages > 0
                        ? Math.Clamp(input.CurrentPageEmoteCount, 0, pageSize)
                        : GetPageItemCount(input.TotalEmotes, pageSize, PageIndex);
                    if (Selected >= 0 && Selected < pageCountOnClose && Selected != _lastSpammedSlot)
                    {
                        result.SendSlotIndex = Selected;
                    }

                    CloseInternal(ref result);
                    return result;
                }
            }
            else if (input.CancelPressed)
            {
                CloseInternal(ref result);
                result.ShouldSuppressCancelAction = true;
                if (input.Mode == WheelActivationMode.Hold && input.WDown)
                {
                    _waitForWRelease = true;
                }
                return result;
            }

            // Cambio de página si hay más de una pestaña.
            if (totalPages > 1)
            {
                if (input.PrevPagePressed)
                {
                    PageIndex = (PageIndex - 1 + totalPages) % totalPages;
                    ResetSelection();
                }
                else if (input.NextPagePressed)
                {
                    PageIndex = (PageIndex + 1) % totalPages;
                    ResetSelection();
                }
            }

            int pageItemCount = input.ExplicitTotalPages > 0
                ? Math.Clamp(input.CurrentPageEmoteCount, 0, pageSize)
                : GetPageItemCount(input.TotalEmotes, pageSize, PageIndex);
            if (expandedMode)
            {
                StepExpandedNavigation(in input, pageItemCount, ref result);
            }
            else
            {
                StepClassic8WayNavigation(in input, pageItemCount, ref result);
            }

            result.ShouldSuppressPlayerInput = IsOpen;
            return result;
        }

        private void StepClassic8WayNavigation(in NrmWheelInput input, int pageItemCount, ref NrmWheelStepResult result)
        {
            ClearExpandedHold();

            int dx = (input.RightDown ? 1 : 0) - (input.LeftDown ? 1 : 0);
            int dy = (input.DownDown ? 1 : 0) - (input.UpDown ? 1 : 0);

            if (pageItemCount <= 0)
            {
                ResetSelection();
                return;
            }

            if (dx != 0 || dy != 0)
            {
                if (dx != 0 && dy != 0)
                {
                    int slot = CalcSlotFromDirection(dx, dy, pageItemCount);
                    Selected = slot;
                    Angle = MathF.Atan2(dy, dx);
                    _wasDiagonal = true;
                    _lastDiagonalDx = dx;
                    _lastDiagonalDy = dy;
                    _lastDiagonalSlot = slot;
                    _diagonalGraceTimer = DiagonalGraceDuration;
                }
                else
                {
                    bool isComponentOfLastDiagonal =
                        _wasDiagonal &&
                        _diagonalGraceTimer > 0f &&
                        _lastDiagonalSlot >= 0 &&
                        _lastDiagonalSlot < pageItemCount &&
                        ((dx != 0 && dx == _lastDiagonalDx && dy == 0) ||
                         (dy != 0 && dy == _lastDiagonalDy && dx == 0));

                    if (isComponentOfLastDiagonal)
                    {
                        _diagonalGraceTimer -= MathF.Max(0f, input.RawDeltaTime);
                        if (_diagonalGraceTimer > 0f)
                        {
                            Selected = _lastDiagonalSlot;
                            Angle = MathF.Atan2(_lastDiagonalDy, _lastDiagonalDx);
                        }
                        else
                        {
                            ClearDiagonalGrace();
                            Angle = MathF.Atan2(dy, dx);
                            Selected = CalcSlotFromDirection(dx, dy, pageItemCount);
                        }
                    }
                    else
                    {
                        ClearDiagonalGrace();
                        Angle = MathF.Atan2(dy, dx);
                        Selected = CalcSlotFromDirection(dx, dy, pageItemCount);
                    }
                }
            }
            else
            {
                // Todas las flechas se soltaron: envía el emote seleccionado una sola vez.
                if (Selected >= 0 && Selected < pageItemCount)
                {
                    result.SendSlotIndex = Selected;
                }

                ResetSelection();
            }
        }

        private void StepExpandedNavigation(in NrmWheelInput input, int pageItemCount, ref NrmWheelStepResult result)
        {
            ClearDiagonalGrace();

            if (pageItemCount <= 0)
            {
                ResetSelection();
                return;
            }

            if (Selected >= pageItemCount)
            {
                Selected = pageItemCount - 1;
            }

            ExpandedDirection triggerDir = ExpandedDirection.None;
            if (input.RightPressed) triggerDir = ExpandedDirection.Right;
            else if (input.LeftPressed) triggerDir = ExpandedDirection.Left;
            else if (input.DownPressed) triggerDir = ExpandedDirection.Down;
            else if (input.UpPressed) triggerDir = ExpandedDirection.Up;

            ExpandedDirection heldDir = ResolveHeldExpandedDirection(in input);
            if (triggerDir != ExpandedDirection.None)
            {
                _heldExpandedDir = triggerDir;
                _expandedRepeatTimer = ExpandedRepeatDelay;
            }
            else if (heldDir != ExpandedDirection.None)
            {
                if (heldDir != _heldExpandedDir)
                {
                    _heldExpandedDir = heldDir;
                    _expandedRepeatTimer = ExpandedRepeatDelay;
                    triggerDir = heldDir;
                }
                else
                {
                    _expandedRepeatTimer -= MathF.Max(0f, input.RawDeltaTime);
                    if (_expandedRepeatTimer <= 0f)
                    {
                        _expandedRepeatTimer += ExpandedRepeatInterval;
                        if (_expandedRepeatTimer < 0f)
                        {
                            _expandedRepeatTimer = ExpandedRepeatInterval;
                        }
                        triggerDir = heldDir;
                    }
                }
            }
            else
            {
                ClearExpandedHold();
            }

            if (triggerDir != ExpandedDirection.None)
            {
                ApplyExpandedStep(triggerDir, pageItemCount);
            }

            if (Selected >= 0 && Selected < pageItemCount)
            {
                if (input.SpamPressed)
                {
                    result.SendSlotIndex = Selected;
                    _spamRepeatTimer = SpamAutoRepeatDelay;
                    _lastSpammedSlot = Selected;
                }
                else if (input.SpamDown)
                {
                    _spamRepeatTimer -= MathF.Max(0f, input.RawDeltaTime);
                    if (_spamRepeatTimer <= 0f)
                    {
                        _spamRepeatTimer += SpamAutoRepeatInterval;
                        if (_spamRepeatTimer <= 0f)
                        {
                            _spamRepeatTimer = SpamAutoRepeatInterval;
                        }
                        result.SendSlotIndex = Selected;
                        _lastSpammedSlot = Selected;
                    }
                }
                else
                {
                    _spamRepeatTimer = 0f;
                }

                if (input.Mode == WheelActivationMode.Toggle &&
                    input.ConfirmPressed &&
                    result.SendSlotIndex < 0)
                {
                    result.SendSlotIndex = Selected;
                }
            }
            else
            {
                _spamRepeatTimer = 0f;
            }
        }

        private static ExpandedDirection ResolveHeldExpandedDirection(in NrmWheelInput input)
        {
            bool right = input.RightDown;
            bool left = input.LeftDown;
            bool down = input.DownDown;
            bool up = input.UpDown;

            if (right && !left) return ExpandedDirection.Right;
            if (left && !right) return ExpandedDirection.Left;
            if (down && !up) return ExpandedDirection.Down;
            if (up && !down) return ExpandedDirection.Up;
            return ExpandedDirection.None;
        }

        private void ApplyExpandedStep(ExpandedDirection dir, int pageItemCount)
        {
            if (Selected < 0)
            {
                int initialSlot = dir switch
                {
                    ExpandedDirection.Right => 0,
                    ExpandedDirection.Down => pageItemCount / 4,
                    ExpandedDirection.Left => pageItemCount / 2,
                    ExpandedDirection.Up => (3 * pageItemCount) / 4,
                    _ => 0
                };
                Selected = Math.Clamp(initialSlot, 0, pageItemCount - 1);
            }
            else if (pageItemCount > 1)
            {
                int quarterStep = Math.Max(2, pageItemCount / 4);
                int delta = dir switch
                {
                    ExpandedDirection.Right => 1,
                    ExpandedDirection.Left => -1,
                    ExpandedDirection.Down => quarterStep,
                    ExpandedDirection.Up => -quarterStep,
                    _ => 0
                };
                Selected = ((Selected + delta) % pageItemCount + pageItemCount) % pageItemCount;
            }
            else
            {
                Selected = 0;
            }

            Angle = pageItemCount > 0 ? (float)Selected / pageItemCount * 2f * MathF.PI : 0f;
            _lastSpammedSlot = -1;
        }

        /// <summary>
        /// Calcula el índice de la rueda correspondiente a una dirección (dx, dy) en orden horario desde la derecha.
        /// </summary>
        public static int CalcSlotFromDirection(int dx, int dy, int count)
        {
            if (count <= 0)
            {
                return -1;
            }

            if (count == 1)
            {
                return 0;
            }

            const float twoPi = MathF.PI * 2f;
            float angle = (MathF.Atan2(dy, dx) + twoPi) % twoPi;
            float step = twoPi / count;
            int index = (int)MathF.Floor(angle / step + 0.5f) % count;
            return index < 0 ? index + count : index;
        }

        /// <summary>
        /// Reinicia por completo el estado interno (por ejemplo al descargar el mod).
        /// </summary>
        public void Reset()
        {
            IsOpen = false;
            _waitForWRelease = false;
            PageIndex = 0;
            ResetSelection();
        }

        private static int GetPageItemCount(int totalEmotes, int pageSize, int pageIndex)
        {
            if (totalEmotes <= 0)
            {
                return 0;
            }

            int start = pageIndex * pageSize;
            if (start >= totalEmotes)
            {
                return 0;
            }

            return Math.Min(pageSize, totalEmotes - start);
        }

        private void OpenInternal(ref NrmWheelStepResult result)
        {
            IsOpen = true;
            result.OpenedThisFrame = true;
            ResetSelection();
        }

        private void CloseInternal(ref NrmWheelStepResult result)
        {
            IsOpen = false;
            result.ClosedThisFrame = true;
            ResetSelection();
        }

        private void ResetSelection()
        {
            Selected = -1;
            Angle = 0f;
            ClearDiagonalGrace();
            ClearExpandedHold();
            _spamRepeatTimer = 0f;
            _lastSpammedSlot = -1;
        }

        private void ClearDiagonalGrace()
        {
            _wasDiagonal = false;
            _lastDiagonalDx = 0;
            _lastDiagonalDy = 0;
            _lastDiagonalSlot = -1;
            _diagonalGraceTimer = 0f;
        }

        private void ClearExpandedHold()
        {
            _heldExpandedDir = ExpandedDirection.None;
            _expandedRepeatTimer = 0f;
        }
    }
}
