using System;
using System.Collections.Generic;

namespace SnackyGo.Features.Gameplay
{
    /// <summary>Mô phỏng tắc kè từ khay đi ăn pixel và về theo tuyến đã giữ chỗ.</summary>
    public sealed class WormSim
    {
        private const int MaxStepsPerTick = 64;
        private const float YieldAfterSeconds = 1f;
        private const float ReturnToYieldAfterSeconds = 6f;
        private const float RunnerReleaseInterval = 0.048f;
        private readonly PictureModel _picture;
        private readonly TrayModel _tray;
        private readonly WormConfig _config;
        private readonly WormPathfinder _pathfinder;
        private readonly WormPlanner _planner;
        private readonly List<WormPlanner.Request> _planRequests = new List<WormPlanner.Request>(TrayModel.MaxSlots);
        private readonly int[] _plannedGecko = new int[TrayModel.MaxSlots];
        private bool _planDirty;
        private readonly Worm[] _worms = new Worm[TrayModel.MaxSlots];
        private readonly Cell[] _doors = new Cell[TrayModel.MaxSlots];
        private readonly float[] _launchDelay = new float[TrayModel.MaxSlots];
        private readonly int[] _inFlight = new int[TrayModel.MaxSlots];
        private readonly float[] _waveCooldown = new float[TrayModel.MaxSlots];
        private readonly List<Cell> _runnerPathScratch = new List<Cell>(64);
        private int[] _bfsDist;
        private int[] _bfsParent;
        private int[] _bfsQueue;
        private int _bfsCols;
        private int _bfsRows;
        private readonly List<WormStep> _outbound = new List<WormStep>();
        private readonly List<WormStep> _inbound = new List<WormStep>();
        private readonly List<WormStep> _yieldOutbound = new List<WormStep>();
        private readonly List<WormStep> _yieldInbound = new List<WormStep>();
        private Cell _plannedTarget;
        private Cell _yieldTarget;
        private int _orderCounter;
        private int _trafficRevision;

        public IReadOnlyList<Worm> Worms => _worms;

        /// <summary>
        /// Khi bật: thay vì từng con sâu bò lên ăn lần lượt, mọi pixel lộ ra khớp màu sẽ đứng dậy
        /// theo từng đợt gần như đồng thời và chạy về miệng rắn trên khay; số hiển thị giảm khi từng khối tới miệng.
        /// </summary>
        public bool SimultaneousRunnerMode { get; set; }

        public bool IsBusy
        {
            get
            {
                if (SimultaneousRunnerMode)
                {
                    for (int i = 0; i < _inFlight.Length; i++)
                    {
                        if (_inFlight[i] > 0)
                        {
                            return true;
                        }
                    }

                    return false;
                }

                for (int i = 0; i < _worms.Length; i++)
                {
                    if (_worms[i].State != WormState.Home || _launchDelay[i] > 0f)
                    {
                        return true;
                    }
                }

                return false;
            }
        }

        /// <summary>Phát ngay khi pixel bị ăn (chỉ số ô khay, tọa độ pixel).</summary>
        public event Action<int, Cell> WormAte;

        /// <summary>Phát khi một khối chibi rời tranh kèm đường đi tránh khối tĩnh về cửa ô khay (chỉ số ô khay, ô pixel, đường đi).</summary>
        public event Action<int, Cell, IReadOnlyList<Cell>> RunnerLaunched;

        /// <summary>Phát khi một đốt tắc kè bò về chui qua cửa ô khay (chỉ số ô khay, thứ tự đốt từ 0 = đầu).</summary>
        public event Action<int, int> WormSegmentEnteringTray;

        /// <summary>Phát khi tắc kè đã chui hết vào ô khay.</summary>
        public event Action<int> WormReturned;

        public WormSim(PictureModel picture, TrayModel tray, WormConfig config = null)
        {
            _picture = picture ?? throw new ArgumentNullException(nameof(picture));
            _tray = tray ?? throw new ArgumentNullException(nameof(tray));
            _config = config ?? new WormConfig();
            _pathfinder = new WormPathfinder(picture, _config);
            _planner = new WormPlanner(picture);
            _pathfinder.SetPlan(_planner.Owner, _planner.Depth);
            Array.Fill(_plannedGecko, -1);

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

        /// <summary>Số bước nhảy giữa ô cửa và miệng lỗ khay; các ô ảo (cửa.R + 1 .. + HopSteps) nằm dưới ô cửa, cửa.R + HopSteps + 1 là lòng lỗ.</summary>
        public const int HopSteps = 3;

        public static int DoorRow(int height) => height + PictureModel.BottomCorridorRows - 1;

        /// <summary>
        /// Tạm giữ rắn ở ô khay <paramref name="slotIndex"/> chưa xuất phát trong <paramref name="seconds"/> giây
        /// để đồng bộ hoàn hảo với thời gian rắn chui lỗ + vệt sao chổi bay từ bảng lên khay.
        /// </summary>
        public void DelaySlotLaunch(int slotIndex, float seconds)
        {
            if (slotIndex < 0 || slotIndex >= _launchDelay.Length || seconds <= 0f)
            {
                return;
            }

            if (seconds > _launchDelay[slotIndex])
            {
                _launchDelay[slotIndex] = seconds;
            }
        }

        public void Tick(float dt)
        {
            if (dt <= 0f)
            {
                return;
            }

            if (SimultaneousRunnerMode)
            {
                TickSimultaneousRunners(dt);
                return;
            }

            ReplanIfTrayChanged();
            for (int i = 0; i < _worms.Length; i++)
            {
                StepWorm(_worms[i], _tray.Slots[i], dt);
            }
        }

        /// <summary>Có tắc kè lên / rời khay hoặc 1 con vừa về khay: chia lại vùng ăn cho mọi con.</summary>
        private void ReplanIfTrayChanged()
        {
            for (int i = 0; i < _plannedGecko.Length; i++)
            {
                TraySlot slot = _tray.Slots[i];
                int gecko = slot.IsOccupied ? slot.GeckoId : -1;
                if (gecko != _plannedGecko[i])
                {
                    _plannedGecko[i] = gecko;
                    _planDirty = true;
                }
            }

            if (!_planDirty)
            {
                return;
            }

            _planDirty = false;
            _planRequests.Clear();
            for (int i = 0; i < _worms.Length; i++)
            {
                TraySlot slot = _tray.Slots[i];
                Worm worm = _worms[i];
                if (!slot.IsOccupied || slot.Remaining <= 0)
                {
                    continue;
                }

                // Đầu còn trong đoạn nhảy (dưới ô cửa) thì lập kế hoạch từ ô cửa.
                bool outside = worm.State != WormState.Home && worm.BodyList.Count > 0 && worm.BodyList[0].R <= _doors[i].R;
                _planRequests.Add(new WormPlanner.Request
                {
                    Slot = i,
                    Color = slot.Color,
                    Quota = slot.Remaining,
                    Start = outside ? worm.BodyList[0] : _doors[i],
                    HasTarget = worm.State == WormState.Seek && worm.HasTarget,
                    Target = worm.Target,
                });
            }

            _planner.Plan(_planRequests);
            _trafficRevision++;
        }

        /// <summary>Báo một khối chibi chạy đã chui vào miệng rắn ở ô khay <paramref name="slotIndex"/>.</summary>
        public void NotifyRunnerArrived(int slotIndex)
        {
            if (slotIndex < 0 || slotIndex >= _inFlight.Length)
            {
                return;
            }

            if (_inFlight[slotIndex] > 0)
            {
                _inFlight[slotIndex]--;
            }

            TraySlot slot = _tray.Slots[slotIndex];
            if (!slot.IsOccupied)
            {
                return;
            }

            if (slot.Shown > 0)
            {
                _tray.ReturnShown(slotIndex, 1);
            }

            if (slot.IsOccupied && slot.Remaining == 0 && slot.Shown == 0 && _inFlight[slotIndex] == 0)
            {
                _tray.Clear(slotIndex);
                WormReturned?.Invoke(slotIndex);
            }
        }

        private void TickSimultaneousRunners(float dt)
        {
            for (int i = 0; i < _tray.Slots.Count; i++)
            {
                TraySlot slot = _tray.Slots[i];
                if (!slot.IsOccupied)
                {
                    _inFlight[i] = 0;
                    _waveCooldown[i] = 0f;
                    continue;
                }

                if (slot.Remaining <= 0)
                {
                    if (slot.Shown <= 0 && _inFlight[i] <= 0)
                    {
                        _tray.Clear(i);
                        WormReturned?.Invoke(i);
                    }

                    continue;
                }

                _waveCooldown[i] -= dt;
                int guard = 0;
                while (_waveCooldown[i] <= 0f && slot.Remaining > 0 && guard++ < 4)
                {
                    if (!TryFindNearestRunnerPath(i, slot.Color, out Cell targetCell, _runnerPathScratch))
                    {
                        _waveCooldown[i] = 0f;
                        break;
                    }

                    if (_picture.EatPixel(targetCell.R, targetCell.C))
                    {
                        _tray.ConsumeRemaining(i, 1);
                        _inFlight[i]++;
                        WormAte?.Invoke(i, targetCell);
                        RunnerLaunched?.Invoke(i, targetCell, _runnerPathScratch);
                        _waveCooldown[i] += RunnerReleaseInterval;
                    }
                    else
                    {
                        break;
                    }
                }
            }
        }

        /// <summary>
        /// Chạy BFS ngược từ cửa ô khay qua các ô trống và hành lang quanh tranh (tuyệt đối không đi qua khối tĩnh),
        /// tìm pixel khớp màu gần cửa khay nhất và xuất đường đi <paramref name="outPath"/> từ ô pixel ra cửa khay.
        /// </summary>
        private bool TryFindNearestRunnerPath(int slotIndex, int color, out Cell bestPixel, List<Cell> outPath)
        {
            bestPixel = default;
            outPath.Clear();

            int h = _picture.Height;
            int w = _picture.Width;
            if (h <= 0 || w <= 0)
            {
                return false;
            }

            // Lưới mở rộng gồm 1 vòng hành lang trống xung quanh tranh: r in [-1..h], c in [-1..w].
            int rows = h + 2;
            int cols = w + 2;
            int total = rows * cols;
            if (_bfsDist == null || _bfsDist.Length < total)
            {
                _bfsDist = new int[total];
                _bfsParent = new int[total];
                _bfsQueue = new int[total];
            }

            _bfsRows = rows;
            _bfsCols = cols;
            for (int k = 0; k < total; k++)
            {
                _bfsDist[k] = -1;
                _bfsParent[k] = -1;
            }

            // Cửa ô khay nằm trên hành lang dưới tranh (r = h, c = doorCol).
            int doorR = h;
            int doorC = Math.Max(0, Math.Min(w - 1, _doors[slotIndex].C));
            int startIdx = ToBfsIndex(doorR, doorC);
            _bfsDist[startIdx] = 0;
            int qHead = 0;
            int qTail = 0;
            _bfsQueue[qTail++] = startIdx;

            while (qHead < qTail)
            {
                int cur = _bfsQueue[qHead++];
                int cr = (cur / cols) - 1;
                int cc = (cur % cols) - 1;
                int nextDist = _bfsDist[cur] + 1;

                for (int d = 0; d < 4; d++)
                {
                    int nr = cr + Cell.Dirs4[d].R;
                    int nc = cc + Cell.Dirs4[d].C;
                    if (nr < -1 || nr > h || nc < -1 || nc > w)
                    {
                        continue;
                    }

                    int nIdx = ToBfsIndex(nr, nc);
                    if (_bfsDist[nIdx] >= 0)
                    {
                        continue;
                    }

                    // Chỉ đi qua hành lang ngoài biên tranh hoặc ô đã trống (không bao giờ đi lên khối tĩnh).
                    bool inPicture = nr >= 0 && nr < h && nc >= 0 && nc < w;
                    if (inPicture && _picture.ColorAt(nr, nc) != PictureModel.Empty)
                    {
                        continue;
                    }

                    _bfsDist[nIdx] = nextDist;
                    _bfsParent[nIdx] = cur;
                    _bfsQueue[qTail++] = nIdx;
                }
            }

            // Chọn pixel khớp màu tiếp giáp với ô đi qua được có khoảng cách ngắn nhất tới cửa khay
            // (hòa khoảng cách thì ưu tiên hàng dưới cùng và cột gần cửa khay hơn).
            int bestScore = int.MaxValue;
            int bestEntryIdx = -1;

            for (int r = h - 1; r >= 0; r--)
            {
                for (int c = 0; c < w; c++)
                {
                    if (_picture.ColorAt(r, c) != color)
                    {
                        continue;
                    }

                    int minNeighborDist = int.MaxValue;
                    int neighborIdx = -1;
                    for (int d = 0; d < 4; d++)
                    {
                        int nr = r + Cell.Dirs4[d].R;
                        int nc = c + Cell.Dirs4[d].C;
                        int nIdx = ToBfsIndex(nr, nc);
                        int nd = _bfsDist[nIdx];
                        if (nd >= 0 && nd < minNeighborDist)
                        {
                            minNeighborDist = nd;
                            neighborIdx = nIdx;
                        }
                    }

                    if (neighborIdx < 0)
                    {
                        continue;
                    }

                    // Ưu tiên hàng gần mép dưới trước nhẹ rồi đến đường BFS ngắn nhất.
                    int score = (minNeighborDist * 100) + ((h - 1 - r) * 8) + Math.Abs(c - doorC);
                    if (score < bestScore)
                    {
                        bestScore = score;
                        bestPixel = new Cell(r, c);
                        bestEntryIdx = neighborIdx;
                    }
                }
            }

            if (bestEntryIdx < 0)
            {
                return false;
            }

            // Dựng đường đi từ ô pixel -> ô trống kề -> ... -> cửa ô khay (không chứa khối tĩnh).
            outPath.Add(bestPixel);
            int walk = bestEntryIdx;
            int stepGuard = 0;
            while (walk >= 0 && stepGuard++ <= total)
            {
                int wr = (walk / cols) - 1;
                int wc = (walk % cols) - 1;
                outPath.Add(new Cell(wr, wc));
                walk = _bfsParent[walk];
            }

            return true;
        }

        private int ToBfsIndex(int r, int c)
        {
            return ((r + 1) * _bfsCols) + (c + 1);
        }

        /// <summary>Khớp với điều kiện thật để chui ra, kể cả khi pixel đã lộ nhưng không có đường về.</summary>
        public bool CanAnyHomeWormEat()
        {
            if (SimultaneousRunnerMode)
            {
                int h = _picture.Height;
                int w = _picture.Width;
                for (int i = 0; i < _tray.Slots.Count; i++)
                {
                    TraySlot slot = _tray.Slots[i];
                    if (!slot.IsOccupied || slot.Remaining <= 0)
                    {
                        continue;
                    }

                    for (int r = 0; r < h; r++)
                    {
                        for (int c = 0; c < w; c++)
                        {
                            if (IsEdible(new Cell(r, c), slot.Color))
                            {
                                return true;
                            }
                        }
                    }
                }

                return false;
            }

            ReplanIfTrayChanged();
            for (int i = 0; i < _worms.Length; i++)
            {
                Worm worm = _worms[i];
                TraySlot slot = _tray.Slots[i];
                // Kiểm thắng / thua: pixel đã giao cho con khác đang nằm khay vẫn tính là ăn được.
                if (worm.State == WormState.Home && slot.IsOccupied && slot.Remaining > 0
                    && FindHomeTrip(worm, slot, allowSteal: true))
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

                _launchDelay[worm.SlotIndex] = 0f;
                worm.FailedAtPixels = -1;
                worm.TimeAtHome = 0f;
                worm.YieldToSlot = -1;
                return;
            }

            if (worm.State == WormState.Home)
            {
                if (_launchDelay[worm.SlotIndex] > 0f)
                {
                    _launchDelay[worm.SlotIndex] = Math.Max(0f, _launchDelay[worm.SlotIndex] - dt);
                    return;
                }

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
                    // Xuất phát trong lòng lỗ, nhảy HopSteps + 1 bước lên ô cửa rồi mới đi đường (ProcessMoveSteps).
                    Cell door = _doors[worm.SlotIndex];
                    Cell inHole = new Cell(door.R + HopSteps + 1, door.C);
                    worm.BodyList.Add(inHole);
                    worm.PrevBodyList.Add(inHole);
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

        private bool FindHomeTrip(Worm worm, TraySlot slot, bool allowSteal = false)
        {
            // Chờ quá lâu mà vùng mình chưa mở thì được lấy phần của con đang nằm khay.
            allowSteal |= worm.TimeAtHome >= YieldAfterSeconds;
            if (worm.FailedAtPixels == _picture.PixelsLeft && worm.FailedAtTraffic == _trafficRevision
                && worm.FailedGeckoId == slot.GeckoId && worm.FailedColor == slot.Color && worm.FailedSteal == allowSteal)
            {
                return false;
            }

            if (FindTrip(worm, slot.Color, _doors[worm.SlotIndex], 0, allowSteal: allowSteal))
            {
                return true;
            }

            worm.FailedAtPixels = _picture.PixelsLeft;
            worm.FailedAtTraffic = _trafficRevision;
            worm.FailedGeckoId = slot.GeckoId;
            worm.FailedColor = slot.Color;
            worm.FailedSteal = allowSteal;
            return false;
        }

        private bool FindTrip(Worm worm, int color, Cell start, int heading, Worm ignored = null, int yieldSlot = -1, bool allowSteal = false)
        {
            _pathfinder.SetTraffic(_worms, worm, ignored);
            if (yieldSlot >= 0)
            {
                _pathfinder.ReserveForWaitingWorm(_doors[yieldSlot], _yieldTarget, _yieldOutbound, _yieldInbound, start);
            }

            return _pathfinder.FindTrip(start, heading, _doors[worm.SlotIndex], color, _tray.Slots[worm.SlotIndex].Remaining, worm.BodyList,
                _outbound, _inbound, allowSteal, out _plannedTarget);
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
                    // Đầu đã tới ô cửa: cả thân nhảy xuống lỗ theo từng bước (ProcessInSteps).
                    worm.State = WormState.In;
                    worm.ClearPath();
                    worm.HeadEnteringHole = true;
                    worm.InStartCount = worm.BodyList.Count;
                    _trafficRevision++;
                    ProcessInSteps(worm, slot);
                    return;
                }

                Cell hopHead = worm.BodyList[0];
                if (worm.State == WormState.Seek && hopHead.R > _doors[worm.SlotIndex].R)
                {
                    // Đang nhảy từ lòng lỗ lên ô cửa: chưa đi đường, chưa ăn.
                    worm.StepAccumulator -= 1f;
                    AdvanceBody(worm, new WormStep(new Cell(hopHead.R - 1, hopHead.C)), false);
                    _trafficRevision++;
                    continue;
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
            worm.YieldToSlot = -1;
            int heading = Array.IndexOf(Cell.Dirs4, worm.Direction);
            if (heading < 0)
            {
                heading = 0;
            }

            Cell head = worm.BodyList[0];
            bool canContinue = slot.Remaining > 0 && FindTrip(worm, slot.Color, head, heading);
            if (canContinue)
            {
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

            int holeRow = _doors[slotIndex].R + HopSteps + 1;

            while (worm.StepAccumulator >= 1f && worm.BodyList.Count > 0)
            {
                worm.StepAccumulator -= 1f;

                // Cả thân trượt một ô theo đường nhảy: đốt dẫn xuống sâu thêm, mỗi đốt vào chỗ đốt trước.
                Cell lead = worm.BodyList[0];
                AdvanceBody(worm, new WormStep(new Cell(lead.R + 1, lead.C)), false);
                _trafficRevision++;
                if (worm.BodyList[0].R <= holeRow)
                {
                    continue;
                }

                // Đốt dẫn đã chìm hẳn trong lỗ: bỏ khỏi thân.
                int remainingSegments = worm.BodyList.Count;
                if (worm.Eaten > 0)
                {
                    int share = (worm.Eaten + remainingSegments - 1) / remainingSegments;
                    worm.Eaten -= share;
                    _tray.ReturnShown(slotIndex, share);
                }

                WormSegmentEnteringTray?.Invoke(slotIndex, worm.InStartCount - remainingSegments);
                worm.BodyList.RemoveAt(0);
                worm.PrevBodyList.RemoveAt(0);
                worm.TurnSides.RemoveAt(0);
                worm.HeadEnteringHole = false;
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
                _planDirty = true;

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
