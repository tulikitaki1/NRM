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
        public bool CancelPressed;
        public bool PrevPagePressed;
        public bool NextPagePressed;
        public int TotalEmotes;
        public int PageSize;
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
    /// (incluyendo diagonales con gracia al soltar), cancelar y enviar al soltar flechas.
    /// </summary>
    public sealed class NrmWheelStateMachine
    {
        public const float DiagonalGraceDuration = 0.12f;

        private bool _waitForWRelease;
        private bool _wasDiagonal;
        private int _lastDiagonalDx;
        private int _lastDiagonalDy;
        private int _lastDiagonalSlot = -1;
        private float _diagonalGraceTimer;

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
            int totalPages = input.TotalEmotes > 0 ? Math.Max(1, (input.TotalEmotes + pageSize - 1) / pageSize) : 1;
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
                    int pageCountOnClose = GetPageItemCount(input.TotalEmotes, pageSize, PageIndex);
                    if (Selected >= 0 && Selected < pageCountOnClose)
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

            // Cambio de página con Q / E si hay más de 8 emotes configurados.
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

            int pageItemCount = GetPageItemCount(input.TotalEmotes, pageSize, PageIndex);
            int dx = (input.RightDown ? 1 : 0) - (input.LeftDown ? 1 : 0);
            int dy = (input.DownDown ? 1 : 0) - (input.UpDown ? 1 : 0);

            if (pageItemCount <= 0)
            {
                ResetSelection();
            }
            else if (dx != 0 || dy != 0)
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

            result.ShouldSuppressPlayerInput = IsOpen;
            return result;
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
        }

        private void ClearDiagonalGrace()
        {
            _wasDiagonal = false;
            _lastDiagonalDx = 0;
            _lastDiagonalDy = 0;
            _lastDiagonalSlot = -1;
            _diagonalGraceTimer = 0f;
        }
    }
}
