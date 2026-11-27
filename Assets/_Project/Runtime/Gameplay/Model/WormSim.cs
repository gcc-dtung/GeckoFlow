using System;
using System.Collections.Generic;

namespace GeckoGo.Features.Gameplay
{
    /// <summary>
    /// Mô phỏng C# thuần cho tắc kè trên khay bò lên bức tranh ăn pixel và quay về khay (GDD mục 4.1–4.3).
    /// Dùng lưới tranh (0..H-1) cộng 1 hàng hành lang r = H bên dưới, Dijkstra bucket queue mảng phẳng tái dùng buffer.
    /// </summary>
    public sealed class WormSim
    {
        private const int MaxStepsPerTick = 64;
        private const int InitialBucketCapacity = 256;

        // 4 hướng di chuyển theo thứ tự ưu tiên lên -> trái -> phải -> xuống (giống WDIRS prototype).
        private static readonly Cell[] Dirs =
        {
            new Cell(-1, 0),
            new Cell(0, -1),
            new Cell(0, 1),
            new Cell(1, 0),
        };

        private readonly PictureModel _picture;
        private readonly TrayModel _tray;
        private readonly WormConfig _config;
        private readonly int _width;
        private readonly int _height;
        private readonly int _gridSize;
        private readonly Worm[] _worms;
        private readonly Cell[] _doors;

        // Các buffer mảng phẳng tái dùng cho Dijkstra và giữ chỗ, không cấp phát mỗi tick.
        private readonly int[] _reservedBy;
        private readonly int[] _load;
        private readonly int[] _dist;
        private readonly int[] _prev;
        private readonly int[] _visitStamp;
        private readonly int[] _inQueueStamp;
        private readonly int[] _nodePrev;
        private readonly int[] _nodeNext;
        private readonly int[] _pathScratch;
        private int[] _bucketHead;
        private int _currentStamp;
        private int _inQueueCount;
        private int _orderCounter;
        private int _lastPixelsLeft;

        /// <summary>Danh sách tắc kè ứng với từng ô khay (luôn có đúng <see cref="TrayModel.MaxSlots"/> phần tử).</summary>
        public IReadOnlyList<Worm> Worms => _worms;

        /// <summary>
        /// Trả về <c>true</c> khi có ít nhất một tắc kè chưa về trạng thái <see cref="WormState.Home"/>.
        /// </summary>
        public bool IsBusy
        {
            get
            {
                for (int i = 0; i < _worms.Length; i++)
                {
                    if (_worms[i].State != WormState.Home)
                    {
                        return true;
                    }
                }

                return false;
            }
        }

        /// <summary>Phát ra ngay khi tắc kè của một ô khay ăn xong một pixel: (chỉ số ô khay, tọa độ pixel).</summary>
        public event Action<int, Cell> WormAte;

        /// <summary>Phát ra khi toàn bộ thân tắc kè của một ô khay đã chui hết vào khay và về trạng thái Home.</summary>
        public event Action<int> WormReturned;

        /// <summary>
        /// Khởi tạo bộ mô phỏng tắc kè ăn pixel gắn với bức tranh và khay.
        /// </summary>
        /// <param name="picture">Model bức tranh pixel.</param>
        /// <param name="tray">Model khay tắc kè.</param>
        /// <param name="config">Cấu hình mô phỏng; truyền <c>null</c> để dùng mặc định.</param>
        public WormSim(PictureModel picture, TrayModel tray, WormConfig config = null)
        {
            if (picture == null)
            {
                throw new ArgumentNullException(nameof(picture));
            }

            if (tray == null)
            {
                throw new ArgumentNullException(nameof(tray));
            }

            _picture = picture;
            _tray = tray;
            _config = config ?? new WormConfig();
            _width = picture.Width;
            _height = picture.Height;
            _gridSize = (_height + 1) * _width;
            _lastPixelsLeft = picture.PixelsLeft;

            int segCapacity = _config.MaxVisibleSegments > 0 ? _config.MaxVisibleSegments + 1 : 2;
            _worms = new Worm[TrayModel.MaxSlots];
            _doors = new Cell[TrayModel.MaxSlots];
            for (int i = 0; i < TrayModel.MaxSlots; i++)
            {
                _worms[i] = new Worm(i, segCapacity, _gridSize);
                _doors[i] = new Cell(_height, DoorColumn(i, _width));
            }

            _reservedBy = new int[_gridSize];
            for (int i = 0; i < _gridSize; i++)
            {
                _reservedBy[i] = -1;
            }

            _load = new int[_gridSize];
            _dist = new int[_gridSize];
            _prev = new int[_gridSize];
            _visitStamp = new int[_gridSize];
            _inQueueStamp = new int[_gridSize];
            _nodePrev = new int[_gridSize];
            _nodeNext = new int[_gridSize];
            _pathScratch = new int[_gridSize];
            _bucketHead = new int[InitialBucketCapacity];
            _currentStamp = 0;
            _inQueueCount = 0;
            _orderCounter = 0;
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

        /// <summary>
        /// Tiến hành một bước mô phỏng tất định với khoảng thời gian <paramref name="dt"/> (giây).
        /// </summary>
        public void Tick(float dt)
        {
            if (dt <= 0f)
            {
                return;
            }

            // Nếu tranh vừa thay đổi (có pixel mới bị ăn, kể cả từ bên ngoài),
            // đánh thức ngay các con đang nằm chờ pixel ở nhà (trừ con đang chờ cửa theo luật 12).
            if (_picture.PixelsLeft != _lastPixelsLeft)
            {
                _lastPixelsLeft = _picture.PixelsLeft;
                for (int i = 0; i < _worms.Length; i++)
                {
                    if (_worms[i].State == WormState.Home && !_worms[i].WaitingForDoor)
                    {
                        _worms[i].CooldownTimer = 0f;
                    }
                }
            }

            for (int i = 0; i < _worms.Length; i++)
            {
                StepWorm(_worms[i], _tray.Slots[i], dt);
            }
        }

        private void StepWorm(Worm worm, TraySlot slot, float dt)
        {
            // Phòng thủ: nếu ô bị xóa từ bên ngoài khi tắc kè đang ở ngoài thì thu hồi sạch.
            if (!slot.IsOccupied)
            {
                if (worm.State != WormState.Home || worm.BodyList.Count > 0 || worm.HasTarget)
                {
                    ResetToHome(worm, 0f, false);
                }
                else
                {
                    worm.CooldownTimer = 0f;
                    worm.WaitingForDoor = false;
                    worm.StepProgress = 1f;
                }

                return;
            }

            if (worm.State == WormState.Home)
            {
                StepHome(worm, slot, dt);
                return;
            }

            float speed = _config.Speed > 0f ? _config.Speed : 16f;
            float returnMul = _config.ReturnSpeedMultiplier > 0f ? _config.ReturnSpeedMultiplier : 1f;

            if (worm.State == WormState.In)
            {
                worm.StepAccumulator += dt * speed * returnMul;
                ProcessInSteps(worm, slot);
                return;
            }

            float effectiveSpeed = worm.State == WormState.Back ? speed * returnMul : speed;
            worm.StepAccumulator += dt * effectiveSpeed;
            ProcessMoveSteps(worm, slot, effectiveSpeed);
        }

        private void StepHome(Worm worm, TraySlot slot, float dt)
        {
            int slotIndex = worm.SlotIndex;

            if (slot.Remaining <= 0)
            {
                if (slot.Shown <= 0)
                {
                    _tray.Clear(slotIndex);
                }

                return;
            }

            if (worm.CooldownTimer > 0f)
            {
                worm.CooldownTimer -= dt;
                if (worm.CooldownTimer > 0f)
                {
                    return;
                }
            }

            worm.CooldownTimer = 0f;
            worm.WaitingForDoor = false;

            Cell door = _doors[slotIndex];

            // Luật 12: ô cửa phải trống thân con khác, bận thì đợi DoorRetry rồi thử lại.
            if (HasOtherBodyAt(slotIndex, door.R, door.C))
            {
                worm.CooldownTimer = _config.DoorRetry;
                worm.WaitingForDoor = true;
                return;
            }

            // Luật 1: chỉ chui ra khi đã có pixel cùng màu tới được và chưa bị con khác giữ chỗ.
            if (!PlanEatFrom(worm, slot.Color, door))
            {
                worm.CooldownTimer = _config.DoorRetry;
                worm.WaitingForDoor = false;
                return;
            }

            worm.BodyList.Clear();
            worm.BodyList.Add(door);
            worm.PrevBodyList.Clear();
            worm.PrevBodyList.Add(door);
            worm.StepAccumulator = 0f;
            worm.StepProgress = 0f;
            worm.WaitTimer = 0f;
            worm.Eaten = 0;
            worm.Direction = new Cell(-1, 0);
            worm.Order = ++_orderCounter;
        }

        private void ProcessMoveSteps(Worm worm, TraySlot slot, float effectiveSpeed)
        {
            int slotIndex = worm.SlotIndex;
            Cell door = _doors[slotIndex];
            int guard = 0;

            while (worm.StepAccumulator >= 1f && guard++ < MaxStepsPerTick)
            {
                Cell head = worm.BodyList[0];

                // Đã tới ô cửa ở trạng thái Back -> chuyển sang In và bắt đầu trượt thân vào khay.
                if (worm.State == WormState.Back && head == door)
                {
                    worm.State = WormState.In;
                    worm.ClearPath();
                    worm.WaitTimer = 0f;
                    SyncPrevBody(worm);
                    ProcessInSteps(worm, slot);
                    return;
                }

                // Kiểm tra mục tiêu đang giữ có còn hợp lệ không (tránh trường hợp pixel bị ăn từ bên ngoài).
                if (worm.State == WormState.Seek)
                {
                    if (slot.Remaining <= 0)
                    {
                        PlanBack(worm);
                        continue;
                    }

                    if (worm.HasTarget && _picture.ColorAt(worm.Target.R, worm.Target.C) != slot.Color)
                    {
                        ReleaseReservation(worm);
                        worm.ClearPath();
                    }
                }

                // Hết đường đi -> tìm mục tiêu mới hoặc quay về khay.
                if (!worm.HasRemainingPath)
                {
                    if (worm.State == WormState.Seek)
                    {
                        if (!PlanEat(worm, slot))
                        {
                            PlanBack(worm);
                        }
                    }
                    else
                    {
                        PlanBack(worm);
                    }

                    if (worm.State == WormState.Back && worm.BodyList[0] == door)
                    {
                        worm.State = WormState.In;
                        worm.ClearPath();
                        worm.WaitTimer = 0f;
                        SyncPrevBody(worm);
                        ProcessInSteps(worm, slot);
                        return;
                    }

                    if (!worm.HasRemainingPath)
                    {
                        SyncPrevBody(worm);
                        worm.StepAccumulator = 0f;
                        worm.StepProgress = 1f;
                        return;
                    }
                }

                worm.StepAccumulator -= 1f;

                Cell next = worm.PeekNextPathCell();
                bool isEat = IsEatStep(worm, slot, next);

                if (!isEat && !IsWalkable(next.R, next.C))
                {
                    worm.ClearPath();
                    worm.StepAccumulator += 1f;
                    continue;
                }

                // Luật 4: ô kế có thân con khác -> tìm đường vòng; không có thì chờ tới WaitMax rồi mới đè qua.
                if (!isEat && HasOtherBodyAt(slotIndex, next.R, next.C))
                {
                    if (worm.State == WormState.Seek)
                    {
                        if (!PlanEat(worm, slot))
                        {
                            PlanBack(worm);
                        }
                    }
                    else
                    {
                        PlanBack(worm);
                    }

                    if (worm.State == WormState.Back && worm.BodyList[0] == door)
                    {
                        worm.State = WormState.In;
                        worm.ClearPath();
                        worm.WaitTimer = 0f;
                        SyncPrevBody(worm);
                        worm.StepAccumulator += 1f;
                        ProcessInSteps(worm, slot);
                        return;
                    }

                    if (!worm.HasRemainingPath)
                    {
                        worm.WaitTimer += 1f / effectiveSpeed;
                        SyncPrevBody(worm);
                        worm.StepAccumulator = 0f;
                        worm.StepProgress = 1f;
                        return;
                    }

                    Cell alt = worm.PeekNextPathCell();
                    bool altIsEat = IsEatStep(worm, slot, alt);

                    if (altIsEat || !HasOtherBodyAt(slotIndex, alt.R, alt.C))
                    {
                        next = alt;
                        isEat = altIsEat;
                    }
                    else
                    {
                        worm.WaitTimer += 1f / effectiveSpeed;
                        if (worm.WaitTimer < _config.WaitMax)
                        {
                            SyncPrevBody(worm);
                            worm.StepAccumulator = 0f;
                            worm.StepProgress = 1f;
                            return;
                        }

                        next = alt;
                        isEat = altIsEat;
                    }
                }

                // Thực hiện bước tiến đầu vào ô next.
                worm.WaitTimer = 0f;
                worm.AdvancePath();
                worm.Direction = new Cell(next.R - head.R, next.C - head.C);

                AdvanceBody(worm, next, isEat);

                if (isEat)
                {
                    ReleaseReservation(worm);
                    worm.Order = ++_orderCounter;

                    _picture.EatPixel(next.R, next.C);
                    _tray.ConsumeRemaining(slotIndex, 1);
                    worm.Eaten++;

                    WormAte?.Invoke(slotIndex, next);

                    if (slot.Remaining <= 0 || !PlanEat(worm, slot))
                    {
                        PlanBack(worm);
                    }
                }
            }

            worm.StepProgress = Clamp01(worm.StepAccumulator);
        }

        private void ProcessInSteps(Worm worm, TraySlot slot)
        {
            int slotIndex = worm.SlotIndex;

            while (worm.StepAccumulator >= 1f && worm.BodyList.Count > 0)
            {
                worm.StepAccumulator -= 1f;

                int remainingSegments = worm.BodyList.Count;
                int newCount = remainingSegments - 1;

                // Đầu chui vào cửa trước, các đốt phía sau trượt tiến lên 1 vị trí.
                worm.PrevBodyList.Clear();
                for (int k = 1; k < remainingSegments; k++)
                {
                    worm.PrevBodyList.Add(worm.BodyList[k]);
                }

                worm.BodyList.RemoveAt(newCount);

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

                ResetToHome(worm, _config.DoorRetry, false);

                if (slot.IsOccupied && slot.Shown == 0 && slot.Remaining == 0)
                {
                    _tray.Clear(slotIndex);
                }

                WormReturned?.Invoke(slotIndex);
            }
            else
            {
                worm.StepProgress = Clamp01(worm.StepAccumulator);
            }
        }

        private void AdvanceBody(Worm worm, Cell nextHead, bool isEat)
        {
            List<Cell> body = worm.BodyList;
            List<Cell> prev = worm.PrevBodyList;
            int count = body.Count;
            int maxSegs = _config.MaxVisibleSegments > 0 ? _config.MaxVisibleSegments : 1;
            bool grow = isEat && count < maxSegs;

            prev.Clear();
            for (int k = 0; k < count; k++)
            {
                prev.Add(body[k]);
            }

            if (grow)
            {
                // Neo đốt đuôi ở vị trí cũ để PrevBody có cùng độ dài với Body sau khi dài thêm 1 đốt.
                prev.Add(body[count - 1]);
                body.Add(body[count - 1]);
                for (int k = count - 1; k >= 1; k--)
                {
                    body[k] = body[k - 1];
                }

                body[0] = nextHead;
            }
            else
            {
                for (int k = count - 1; k >= 1; k--)
                {
                    body[k] = body[k - 1];
                }

                body[0] = nextHead;
            }
        }

        private static void SyncPrevBody(Worm worm)
        {
            List<Cell> body = worm.BodyList;
            List<Cell> prev = worm.PrevBodyList;
            prev.Clear();
            for (int k = 0; k < body.Count; k++)
            {
                prev.Add(body[k]);
            }
        }

        private void ResetToHome(Worm worm, float cooldown, bool waitingForDoor)
        {
            ReleaseReservation(worm);
            worm.BodyList.Clear();
            worm.PrevBodyList.Clear();
            worm.ClearPath();
            worm.State = WormState.Home;
            worm.StepAccumulator = 0f;
            worm.StepProgress = 1f;
            worm.WaitTimer = 0f;
            worm.CooldownTimer = cooldown;
            worm.WaitingForDoor = waitingForDoor;
            worm.Eaten = 0;
        }

        private bool IsEatStep(Worm worm, TraySlot slot, Cell next)
        {
            return worm.State == WormState.Seek
                && slot.Remaining > 0
                && next.R >= 0
                && next.R < _height
                && next.C >= 0
                && next.C < _width
                && _picture.ColorAt(next.R, next.C) == slot.Color
                && _picture.IsExposed(next.R, next.C);
        }

        private bool IsWalkable(int r, int c)
        {
            if (c < 0 || c >= _width)
            {
                return false;
            }

            if (r == _height)
            {
                return true;
            }

            return r >= 0 && r < _height && _picture.ColorAt(r, c) == PictureModel.Empty;
        }

        private bool HasOtherBodyAt(int selfSlot, int r, int c)
        {
            for (int i = 0; i < _worms.Length; i++)
            {
                if (i == selfSlot)
                {
                    continue;
                }

                Worm other = _worms[i];
                if (other.State == WormState.Home)
                {
                    continue;
                }

                List<Cell> body = other.BodyList;
                for (int k = 0; k < body.Count; k++)
                {
                    if (body[k].R == r && body[k].C == c)
                    {
                        return true;
                    }
                }
            }

            return false;
        }

        private bool PlanEat(Worm worm, TraySlot slot)
        {
            if (slot.Remaining <= 0 || worm.BodyList.Count == 0)
            {
                ReleaseReservation(worm);
                worm.ClearPath();
                return false;
            }

            return PlanEatFrom(worm, slot.Color, worm.BodyList[0]);
        }

        private bool PlanEatFrom(Worm worm, int color, Cell start)
        {
            ReleaseReservation(worm);

            if (!FindEatPath(worm.SlotIndex, color, start, worm.Path, out Cell target))
            {
                worm.ClearPath();
                return false;
            }

            worm.PathIndex = 0;
            worm.Target = target;
            worm.HasTarget = true;
            _reservedBy[target.R * _width + target.C] = worm.SlotIndex;
            worm.State = WormState.Seek;
            return true;
        }

        private bool PlanBack(Worm worm)
        {
            ReleaseReservation(worm);
            worm.State = WormState.Back;

            if (worm.BodyList.Count == 0)
            {
                worm.ClearPath();
                return false;
            }

            Cell start = worm.BodyList[0];
            Cell door = _doors[worm.SlotIndex];
            if (start == door)
            {
                worm.ClearPath();
                return true;
            }

            if (!FindPath(worm.SlotIndex, start, door, worm.Path))
            {
                worm.ClearPath();
                return false;
            }

            worm.PathIndex = 0;
            return worm.Path.Count > 0;
        }

        private void ReleaseReservation(Worm worm)
        {
            if (!worm.HasTarget)
            {
                return;
            }

            int idx = worm.Target.R * _width + worm.Target.C;
            if (idx >= 0 && idx < _gridSize && _reservedBy[idx] == worm.SlotIndex)
            {
                _reservedBy[idx] = -1;
            }

            worm.HasTarget = false;
        }

        private void BuildLoad(int selfSlot, out int maxLoad)
        {
            Array.Clear(_load, 0, _gridSize);
            maxLoad = 0;

            int ownCost = _config.OwnBodyCost > 0 ? _config.OwnBodyCost : 0;
            int otherBodyCost = _config.OtherBodyCost > 0 ? _config.OtherBodyCost : 0;
            int otherPathCost = _config.OtherPathCost > 0 ? _config.OtherPathCost : 0;
            int lookaheadLimit = _config.OtherPathLookahead > 0 ? _config.OtherPathLookahead : 0;

            for (int i = 0; i < _worms.Length; i++)
            {
                Worm other = _worms[i];
                if (other.State == WormState.Home || other.BodyList.Count == 0)
                {
                    continue;
                }

                List<Cell> body = other.BodyList;
                if (i == selfSlot)
                {
                    if (ownCost > 0)
                    {
                        for (int k = 1; k < body.Count; k++)
                        {
                            AddLoad(body[k], ownCost, ref maxLoad);
                        }
                    }

                    continue;
                }

                if (otherBodyCost > 0)
                {
                    for (int k = 0; k < body.Count; k++)
                    {
                        AddLoad(body[k], otherBodyCost, ref maxLoad);
                    }
                }

                if (otherPathCost > 0 && lookaheadLimit > 0 && other.HasRemainingPath)
                {
                    int remaining = other.Path.Count - other.PathIndex;
                    int steps = remaining < lookaheadLimit ? remaining : lookaheadLimit;
                    for (int k = 0; k < steps; k++)
                    {
                        AddLoad(other.Path[other.PathIndex + k], otherPathCost, ref maxLoad);
                    }
                }
            }
        }

        private void AddLoad(Cell cell, int cost, ref int maxLoad)
        {
            if (cell.R < 0 || cell.R > _height || cell.C < 0 || cell.C >= _width)
            {
                return;
            }

            int idx = cell.R * _width + cell.C;
            int updated = _load[idx] + cost;
            _load[idx] = updated;
            if (updated > maxLoad)
            {
                maxLoad = updated;
            }
        }

        private bool FindEatPath(int slotIndex, int color, Cell start, List<Cell> outPath, out Cell target)
        {
            BuildLoad(slotIndex, out int maxLoad);
            int bucketCount = maxLoad + 2;
            PrepareDijkstra(bucketCount);

            int startIdx = start.R * _width + start.C;
            _visitStamp[startIdx] = _currentStamp;
            _dist[startIdx] = 0;
            _prev[startIdx] = -1;
            BucketInsert(startIdx, 0);

            bool bestFound = false;
            int bestScore = int.MaxValue;
            int bestCellIdx = -1;
            int bestFromIdx = -1;
            int currentDist = 0;
            int edgeWeight = _config.EdgeWeight;

            while (_inQueueCount > 0)
            {
                if (bestFound && edgeWeight >= 0 && currentDist + 1 >= bestScore)
                {
                    break;
                }

                int bucket = currentDist % bucketCount;
                while (_bucketHead[bucket] == -1)
                {
                    currentDist++;
                    if (bestFound && edgeWeight >= 0 && currentDist + 1 >= bestScore)
                    {
                        break;
                    }

                    bucket = currentDist % bucketCount;
                }

                if (bestFound && edgeWeight >= 0 && currentDist + 1 >= bestScore)
                {
                    break;
                }

                int cur = _bucketHead[bucket];
                BucketRemove(cur, bucket);

                int cr = cur / _width;
                int cc = cur - cr * _width;

                for (int d = 0; d < 4; d++)
                {
                    int nr = cr + Dirs[d].R;
                    int nc = cc + Dirs[d].C;
                    if (nr < 0 || nr > _height || nc < 0 || nc >= _width)
                    {
                        continue;
                    }

                    int nIdx = nr * _width + nc;
                    if (nIdx == startIdx)
                    {
                        continue;
                    }

                    if (nr < _height
                        && _picture.ColorAt(nr, nc) == color
                        && (_reservedBy[nIdx] == -1 || _reservedBy[nIdx] == slotIndex)
                        && _picture.IsExposed(nr, nc))
                    {
                        int score = _picture.EdgeDist(nr, nc) * edgeWeight + currentDist + 1;
                        if (!bestFound || score < bestScore)
                        {
                            bestFound = true;
                            bestScore = score;
                            bestCellIdx = nIdx;
                            bestFromIdx = cur;
                        }

                        continue;
                    }

                    if (!IsWalkable(nr, nc))
                    {
                        continue;
                    }

                    int nd = currentDist + 1 + _load[nIdx];
                    if (_visitStamp[nIdx] == _currentStamp)
                    {
                        if (_dist[nIdx] <= nd)
                        {
                            continue;
                        }

                        if (_inQueueStamp[nIdx] == _currentStamp)
                        {
                            BucketRemove(nIdx, _dist[nIdx] % bucketCount);
                        }
                    }
                    else
                    {
                        _visitStamp[nIdx] = _currentStamp;
                    }

                    _dist[nIdx] = nd;
                    _prev[nIdx] = cur;
                    BucketInsert(nIdx, nd % bucketCount);
                }
            }

            if (!bestFound)
            {
                target = default;
                return false;
            }

            ReconstructPath(startIdx, bestFromIdx, bestCellIdx, outPath);
            int tr = bestCellIdx / _width;
            target = new Cell(tr, bestCellIdx - tr * _width);
            return true;
        }

        private bool FindPath(int slotIndex, Cell start, Cell goal, List<Cell> outPath)
        {
            if (start == goal)
            {
                outPath.Clear();
                return true;
            }

            BuildLoad(slotIndex, out int maxLoad);
            int bucketCount = maxLoad + 2;
            PrepareDijkstra(bucketCount);

            int startIdx = start.R * _width + start.C;
            int goalIdx = goal.R * _width + goal.C;

            _visitStamp[startIdx] = _currentStamp;
            _dist[startIdx] = 0;
            _prev[startIdx] = -1;
            BucketInsert(startIdx, 0);

            int currentDist = 0;

            while (_inQueueCount > 0)
            {
                int bucket = currentDist % bucketCount;
                while (_bucketHead[bucket] == -1)
                {
                    currentDist++;
                    bucket = currentDist % bucketCount;
                }

                int cur = _bucketHead[bucket];
                BucketRemove(cur, bucket);

                int cr = cur / _width;
                int cc = cur - cr * _width;

                for (int d = 0; d < 4; d++)
                {
                    int nr = cr + Dirs[d].R;
                    int nc = cc + Dirs[d].C;
                    if (nr < 0 || nr > _height || nc < 0 || nc >= _width)
                    {
                        continue;
                    }

                    int nIdx = nr * _width + nc;
                    if (nIdx == startIdx)
                    {
                        continue;
                    }

                    if (nIdx == goalIdx)
                    {
                        ReconstructPath(startIdx, cur, goalIdx, outPath);
                        return true;
                    }

                    if (!IsWalkable(nr, nc))
                    {
                        continue;
                    }

                    int nd = currentDist + 1 + _load[nIdx];
                    if (_visitStamp[nIdx] == _currentStamp)
                    {
                        if (_dist[nIdx] <= nd)
                        {
                            continue;
                        }

                        if (_inQueueStamp[nIdx] == _currentStamp)
                        {
                            BucketRemove(nIdx, _dist[nIdx] % bucketCount);
                        }
                    }
                    else
                    {
                        _visitStamp[nIdx] = _currentStamp;
                    }

                    _dist[nIdx] = nd;
                    _prev[nIdx] = cur;
                    BucketInsert(nIdx, nd % bucketCount);
                }
            }

            return false;
        }

        private void ReconstructPath(int startIdx, int fromIdx, int goalIdx, List<Cell> outPath)
        {
            int count = 0;
            _pathScratch[count++] = goalIdx;

            int p = fromIdx;
            while (p != startIdx && p != -1)
            {
                _pathScratch[count++] = p;
                p = _prev[p];
            }

            outPath.Clear();
            for (int i = count - 1; i >= 0; i--)
            {
                int idx = _pathScratch[i];
                int r = idx / _width;
                outPath.Add(new Cell(r, idx - r * _width));
            }
        }

        private void PrepareDijkstra(int bucketCount)
        {
            if (_bucketHead.Length < bucketCount)
            {
                int newSize = _bucketHead.Length * 2;
                while (newSize < bucketCount)
                {
                    newSize *= 2;
                }

                _bucketHead = new int[newSize];
            }

            if (_currentStamp == int.MaxValue)
            {
                Array.Clear(_visitStamp, 0, _gridSize);
                Array.Clear(_inQueueStamp, 0, _gridSize);
                _currentStamp = 1;
            }
            else
            {
                _currentStamp++;
            }

            for (int i = 0; i < bucketCount; i++)
            {
                _bucketHead[i] = -1;
            }

            _inQueueCount = 0;
        }

        private void BucketInsert(int node, int bucket)
        {
            int head = _bucketHead[bucket];
            _nodePrev[node] = -1;
            _nodeNext[node] = head;
            if (head != -1)
            {
                _nodePrev[head] = node;
            }

            _bucketHead[bucket] = node;
            _inQueueStamp[node] = _currentStamp;
            _inQueueCount++;
        }

        private void BucketRemove(int node, int bucket)
        {
            int prev = _nodePrev[node];
            int next = _nodeNext[node];
            if (prev != -1)
            {
                _nodeNext[prev] = next;
            }
            else
            {
                _bucketHead[bucket] = next;
            }

            if (next != -1)
            {
                _nodePrev[next] = prev;
            }

            _nodePrev[node] = -1;
            _nodeNext[node] = -1;
            _inQueueStamp[node] = 0;
            _inQueueCount--;
        }

        private static float Clamp01(float value)
        {
            if (value <= 0f)
            {
                return 0f;
            }

            return value >= 1f ? 1f : value;
        }
    }
}
