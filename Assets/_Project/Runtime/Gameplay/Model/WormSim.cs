using System;
using System.Collections.Generic;

namespace GeckoGo.Features.Gameplay
{
    /// <summary>Mô phỏng tắc kè từ khay đi ăn pixel và về theo tuyến đã giữ chỗ.</summary>
    public sealed class WormSim
    {
        private const int MaxStepsPerTick = 64;
        private const float YieldAfterSeconds = 1f;
        private const float ReturnToYieldAfterSeconds = 6f;
        private readonly PictureModel _picture;
        private readonly TrayModel _tray;
        private readonly WormConfig _config;
        private readonly WormPathfinder _pathfinder;
        private readonly Worm[] _worms = new Worm[TrayModel.MaxSlots];
        private readonly Cell[] _doors = new Cell[TrayModel.MaxSlots];
        private readonly List<WormStep> _outbound = new List<WormStep>();
        private readonly List<WormStep> _inbound = new List<WormStep>();
        private readonly List<WormStep> _yieldOutbound = new List<WormStep>();
        private readonly List<WormStep> _yieldInbound = new List<WormStep>();
        private Cell _plannedTarget;
        private Cell _yieldTarget;
        private int _orderCounter;
        private int _trafficRevision;

        public IReadOnlyList<Worm> Worms => _worms;

        public bool IsBusy
        {
            get
            {
                foreach (Worm worm in _worms)
                {
                    if (worm.State != WormState.Home)
                    {
                        return true;
                    }
                }

                return false;
            }
        }

        /// <summary>Phát ngay khi pixel bị ăn (chỉ số ô khay, tọa độ pixel).</summary>
        public event Action<int, Cell> WormAte;

        /// <summary>Phát khi tắc kè đã chui hết vào ô khay.</summary>
        public event Action<int> WormReturned;

        public WormSim(PictureModel picture, TrayModel tray, WormConfig config = null)
        {
            _picture = picture ?? throw new ArgumentNullException(nameof(picture));
            _tray = tray ?? throw new ArgumentNullException(nameof(tray));
            _config = config ?? new WormConfig();
            _pathfinder = new WormPathfinder(picture, _config);

            int segmentCapacity = Math.Max(1, _config.MaxVisibleSegments) + 1;
            int pathCapacity = (picture.Height + PictureModel.BottomCorridorRows - PictureModel.TopCorridorRow)
                * (picture.Width + 2 * PictureModel.SideCorridorWidth);
            for (int i = 0; i < _worms.Length; i++)
            {
                _worms[i] = new Worm(i, segmentCapacity, pathCapacity);
                _doors[i] = new Cell(DoorRow(picture.Height), DoorColumn(i, picture.Width));
            }
        }

        /// <summary>
        /// Tính cột cửa của ô khay <paramref name="slot"/> trên hàng hành lang dưới tranh.
        /// Công thức thuần độc lập độ phân giải: trải đều <see cref="TrayModel.MaxSlots"/> ô trên bề rộng tranh,
        /// ánh xạ tâm ô sang cột tranh và kẹp về <c>[0, pictureWidth - 1]</c>
        /// (gần tương đương <c>wormEntry/slotX</c> của prototype nhưng không phụ thuộc hằng pixel khung 540×1000).
        /// </summary>
        public static int DoorColumn(int slot, int pictureWidth)
        {
            if (pictureWidth <= 1)
            {
                return 0;
            }

            double raw = ((slot + 0.5) * pictureWidth / TrayModel.MaxSlots) - 0.5;
            int col = (int)Math.Round(raw, MidpointRounding.AwayFromZero);
            if (col < 0)
            {
                return 0;
            }

            int maxCol = pictureWidth - 1;
            return col > maxCol ? maxCol : col;
        }

        public static int DoorRow(int height) => height + PictureModel.BottomCorridorRows - 1;

        public void Tick(float dt)
        {
            if (dt <= 0f)
            {
                return;
            }

            for (int i = 0; i < _worms.Length; i++)
            {
                StepWorm(_worms[i], _tray.Slots[i], dt);
            }
        }

        /// <summary>Khớp với điều kiện thật để chui ra, kể cả khi pixel đã lộ nhưng không có đường về.</summary>
        public bool CanAnyHomeWormEat()
        {
            for (int i = 0; i < _worms.Length; i++)
            {
                Worm worm = _worms[i];
                TraySlot slot = _tray.Slots[i];
                if (worm.State == WormState.Home && slot.IsOccupied && slot.Remaining > 0
                    && FindHomeTrip(worm, slot))
                {
                    return true;
                }
            }

            return false;
        }

        private void StepWorm(Worm worm, TraySlot slot, float dt)
        {
            if (!slot.IsOccupied)
            {
                if (worm.State != WormState.Home)
                {
                    ResetToHome(worm);
                }

                worm.FailedAtPixels = -1;
                worm.TimeAtHome = 0f;
                worm.YieldToSlot = -1;
                return;
            }

            if (worm.State == WormState.Home)
            {
                if (slot.Remaining <= 0)
                {
                    if (slot.Shown <= 0)
                    {
                        _tray.Clear(worm.SlotIndex);
                    }

                    return;
                }

                worm.TimeAtHome += dt;
                if (WaitForYieldedWorm(worm))
                {
                    return;
                }

                if (FindHomeTrip(worm, slot))
                {
                    CommitTrip(worm);
                    Cell door = _doors[worm.SlotIndex];
                    worm.BodyList.Add(door);
                    worm.PrevBodyList.Add(door);
                    worm.TurnSides.Add(default);
                    worm.Direction = Cell.Dirs4[0];
                    worm.StepProgress = 0f;
                    worm.TimeAtHome = 0f;
                    worm.Order = ++_orderCounter;
                }

                return;
            }

            float speed = _config.Speed > 0f ? _config.Speed : 16f;
            float returnMultiplier = _config.ReturnSpeedMultiplier > 0f ? _config.ReturnSpeedMultiplier : 1f;
            worm.StepAccumulator += dt * speed * (worm.State == WormState.Seek ? 1f : returnMultiplier);
            if (worm.State == WormState.In)
            {
                ProcessInSteps(worm, slot);
            }
            else
            {
                ProcessMoveSteps(worm, slot);
            }
        }

        private bool WaitForYieldedWorm(Worm worm)
        {
            if (worm.YieldToSlot < 0)
            {
                return false;
            }

            Worm other = _worms[worm.YieldToSlot];
            TraySlot otherSlot = _tray.Slots[worm.YieldToSlot];
            // Con được nhường cũng đang chờ nhường (vòng chờ nhau) thì thôi chờ, nếu không cả hai đứng yên mãi
            // và màn không bao giờ thắng / thua.
            if (other.State == WormState.Home && other.YieldToSlot < 0 && otherSlot.IsOccupied && otherSlot.Remaining > 0
                && FindHomeTrip(other, otherSlot))
            {
                return true;
            }

            worm.YieldToSlot = -1;
            return false;
        }

        private bool FindHomeTrip(Worm worm, TraySlot slot)
        {
            if (worm.FailedAtPixels == _picture.PixelsLeft && worm.FailedAtTraffic == _trafficRevision
                && worm.FailedGeckoId == slot.GeckoId && worm.FailedColor == slot.Color)
            {
                return false;
            }

            if (FindTrip(worm, slot.Color, _doors[worm.SlotIndex], 0))
            {
                return true;
            }

            worm.FailedAtPixels = _picture.PixelsLeft;
            worm.FailedAtTraffic = _trafficRevision;
            worm.FailedGeckoId = slot.GeckoId;
            worm.FailedColor = slot.Color;
            return false;
        }

        private bool FindTrip(Worm worm, int color, Cell start, int heading, Worm ignored = null, int yieldSlot = -1)
        {
            _pathfinder.SetTraffic(_worms, worm, ignored);
            if (yieldSlot >= 0)
            {
                _pathfinder.ReserveForWaitingWorm(_doors[yieldSlot], _yieldTarget, _yieldOutbound, _yieldInbound, start);
            }

            return _pathfinder.FindTrip(start, heading, _doors[worm.SlotIndex], color, _tray.Slots[worm.SlotIndex].Remaining, worm.BodyList,
                _outbound, _inbound, out _plannedTarget);
        }

        private int FindWormToYieldTo(Worm active)
        {
            int waitingSlot = -1;
            float longestWait = YieldAfterSeconds;
            foreach (Worm waiting in _worms)
            {
                TraySlot slot = _tray.Slots[waiting.SlotIndex];
                if (waiting.State != WormState.Home || waiting.TimeAtHome < longestWait
                    || !slot.IsOccupied || slot.Remaining <= 0 || FindHomeTrip(waiting, slot))
                {
                    continue;
                }

                // Nhường khi chính tuyến của con đang ở ngoài là phần chắn đường đi/về của con chờ.
                if (FindTrip(waiting, slot.Color, _doors[waiting.SlotIndex], 0, active))
                {
                    waitingSlot = waiting.SlotIndex;
                    longestWait = waiting.TimeAtHome;
                    _yieldTarget = _plannedTarget;
                    _yieldOutbound.Clear();
                    _yieldOutbound.AddRange(_outbound);
                    _yieldInbound.Clear();
                    _yieldInbound.AddRange(_inbound);
                }
            }

            return waitingSlot;
        }

        private void CommitTrip(Worm worm)
        {
            worm.ClearPath();
            worm.Path.AddRange(_outbound);
            worm.ReturnPath.Clear();
            worm.ReturnPath.AddRange(_inbound);
            worm.Target = _plannedTarget;
            worm.HasTarget = true;
            worm.State = WormState.Seek;
            _trafficRevision++;
        }

        private void ProcessMoveSteps(Worm worm, TraySlot slot)
        {
            int guard = 0;
            while (worm.StepAccumulator >= 1f && guard++ < MaxStepsPerTick)
            {
                if (worm.PendingEat)
                {
                    FinishEatingStep(worm, slot);
                }

                if (worm.State == WormState.Seek && !worm.HasRemainingPath)
                {
                    ContinueOrReturn(worm, slot);
                }

                if (worm.State == WormState.Back && !worm.HasRemainingPath)
                {
                    // Hoàn thành bước hình ảnh cuối trước khi chui xuống lỗ.
                    worm.State = WormState.In;
                    worm.ClearPath();
                    worm.PrevBodyList.Clear();
                    worm.PrevBodyList.AddRange(worm.BodyList);
                    worm.HeadEnteringHole = true;
                    worm.StepAccumulator -= 1f;
                    // Keep the diving head for this interval. Each follower takes its leader's old position.
                    for (int i = worm.BodyList.Count - 1; i > 0; i--)
                    {
                        worm.BodyList[i] = worm.PrevBodyList[i - 1];
                        worm.TurnSides[i] = worm.TurnSides[i - 1];
                    }
                    Cell lip = worm.PrevBodyList[0];
                    worm.BodyList[0] = new Cell(lip.R + 1, lip.C); // Lòng lỗ, bên dưới hành lang cuối.
                    worm.TurnSides[0] = default;
                    _trafficRevision++;
                    ProcessInSteps(worm, slot);
                    return;
                }

                worm.StepAccumulator -= 1f;
                WormStep step = worm.Path[worm.PathIndex++];
                Cell head = worm.BodyList[0];
                Cell next = step.Destination;
                worm.Direction = new Cell(next.R - head.R, next.C - head.C);
                bool isFoodStep = worm.State == WormState.Seek
                    && (step.EatsPixel || (!worm.HasRemainingPath && next == worm.Target));
                worm.PendingEat = isFoodStep && slot.Remaining > 0 && IsEdible(next, slot.Color);
                int bodyCount = worm.BodyList.Count;
                AdvanceBody(worm, step, worm.PendingEat);
                worm.PendingGrowth = worm.BodyList.Count > bodyCount;
                _trafficRevision++;
            }

            worm.StepProgress = Math.Min(1f, worm.StepAccumulator);
        }

        private bool IsEdible(Cell cell, int color)
        {
            return _picture.ColorAt(cell.R, cell.C) == color && _picture.IsExposed(cell.R, cell.C);
        }

        private void FinishEatingStep(Worm worm, TraySlot slot)
        {
            // Chỉ xóa pixel khi đã nội suy xong bước vào ô đích.
            worm.PendingEat = false;
            Cell head = worm.BodyList[0];
            worm.StepProgress = 1f;
            if (slot.Remaining > 0 && IsEdible(head, slot.Color) && _picture.EatPixel(head.R, head.C))
            {
                _tray.ConsumeRemaining(worm.SlotIndex, 1);
                worm.Eaten++;
                worm.Order = ++_orderCounter;
                WormAte?.Invoke(worm.SlotIndex, head);
            }
            else if (worm.PendingGrowth)
            {
                int tail = worm.BodyList.Count - 1;
                worm.BodyList.RemoveAt(tail);
                worm.PrevBodyList.RemoveAt(tail);
                worm.TurnSides.RemoveAt(tail);
            }

            worm.PendingGrowth = false;
        }

        private void ContinueOrReturn(Worm worm, TraySlot slot)
        {
            worm.HasTarget = false;
            worm.YieldToSlot = slot.Remaining > 0 ? FindWormToYieldTo(worm) : -1;
            int heading = Array.IndexOf(Cell.Dirs4, worm.Direction);
            Cell head = worm.BodyList[0];
            bool canContinue = slot.Remaining > 0 && FindTrip(worm, slot.Color, head, heading, yieldSlot: worm.YieldToSlot);
            if (!canContinue && worm.YieldToSlot >= 0
                && _worms[worm.YieldToSlot].TimeAtHome < ReturnToYieldAfterSeconds)
            {
                canContinue = FindTrip(worm, slot.Color, head, heading);
            }

            if (canContinue)
            {
                worm.YieldToSlot = -1;
                CommitTrip(worm);
                return;
            }

            worm.State = WormState.Back;
            worm.ClearPath();
            worm.Path.AddRange(worm.ReturnPath);
            worm.ReturnPath.Clear();
        }

        private void ProcessInSteps(Worm worm, TraySlot slot)
        {
            int slotIndex = worm.SlotIndex;

            while (worm.StepAccumulator >= 1f && worm.BodyList.Count > 0)
            {
                worm.StepAccumulator -= 1f;

                int remainingSegments = worm.BodyList.Count;
                int newCount = remainingSegments - 1;

                // Đầu dẫn qua cửa, các đốt phía sau trượt tiến lên một vị trí.
                worm.PrevBodyList.Clear();
                for (int k = 1; k < remainingSegments; k++)
                {
                    worm.PrevBodyList.Add(worm.BodyList[k]);
                }

                worm.HeadEnteringHole = false;
                worm.BodyList.RemoveAt(newCount);
                worm.TurnSides.RemoveAt(newCount);
                _trafficRevision++;

                if (worm.Eaten > 0)
                {
                    int share = (worm.Eaten + remainingSegments - 1) / remainingSegments;
                    worm.Eaten -= share;
                    _tray.ReturnShown(slotIndex, share);
                }
            }

            if (worm.BodyList.Count == 0)
            {
                if (worm.Eaten > 0)
                {
                    int leftover = worm.Eaten;
                    worm.Eaten = 0;
                    _tray.ReturnShown(slotIndex, leftover);
                }

                ResetToHome(worm);

                if (slot.IsOccupied && slot.Shown == 0 && slot.Remaining == 0)
                {
                    _tray.Clear(slotIndex);
                }

                WormReturned?.Invoke(slotIndex);
            }
            else
            {
                worm.StepProgress = Math.Min(1f, worm.StepAccumulator);
            }
        }

        private void AdvanceBody(Worm worm, WormStep step, bool isEat)
        {
            List<Cell> body = worm.BodyList;
            List<Cell> prev = worm.PrevBodyList;
            int count = body.Count;
            int maxSegs = _config.MaxVisibleSegments > 0 ? _config.MaxVisibleSegments : 1;
            bool grow = isEat && count < maxSegs;

            prev.Clear();
            prev.AddRange(body);
            if (grow)
            {
                // Đốt mới giữ vị trí đuôi cũ trong bước này.
                prev.Add(body[count - 1]);
                body.Add(body[count - 1]);
                worm.TurnSides.Add(default);
            }

            for (int k = count - 1; k > 0; k--)
            {
                body[k] = body[k - 1];
                worm.TurnSides[k] = worm.TurnSides[k - 1];
            }

            body[0] = step.Destination;
            worm.TurnSides[0] = step.TurnSide;
        }

        private void ResetToHome(Worm worm)
        {
            worm.BodyList.Clear();
            worm.PrevBodyList.Clear();
            worm.TurnSides.Clear();
            worm.ClearPath();
            worm.ReturnPath.Clear();
            worm.HasTarget = false;
            worm.State = WormState.Home;
            worm.PendingEat = false;
            worm.PendingGrowth = false;
            worm.StepAccumulator = 0f;
            worm.StepProgress = 1f;
            worm.Eaten = 0;
            _trafficRevision++;
        }
    }
}
