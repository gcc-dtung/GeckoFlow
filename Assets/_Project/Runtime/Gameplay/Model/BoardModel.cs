using System;
using System.Collections.Generic;

namespace SnackyGo.Features.Gameplay
{
    /// <summary>
    /// Model C# thuần của bảng tắc kè: quản lý lưới tường, tắc kè (đơn hoặc nhiều đoạn),
    /// lỗ (thường và vĩnh viễn), bộ đếm lượt, kiểm tra/thực thi bước đi và hệ thống hook cơ chế (GDD mục 3.3, 10.1).
    /// </summary>
    public sealed class BoardModel
    {
        private static readonly Func<bool> DefaultHasTraySpace = () => true;

        private readonly bool[] _walls;
        private readonly int[] _occupancy;
        private readonly int[] _holeAt;
        private readonly List<Gecko> _geckos;
        private readonly List<Hole> _holes;
        private readonly List<IBoardMechanic> _mechanics;
        private Func<bool> _hasTraySpace;

        /// <summary>Số hàng của bảng (hàng 0 ở trên cùng).</summary>
        public int Rows { get; }

        /// <summary>Số cột của bảng (cột 0 ở bên trái cùng).</summary>
        public int Cols { get; }

        /// <summary>Danh sách toàn bộ tắc kè đã thêm vào bảng (bao gồm cả tắc kè đã rời bảng).</summary>
        public IReadOnlyList<Gecko> Geckos => _geckos;

        /// <summary>True khi mọi tắc kè đã rời bảng (hoặc bảng không có tắc kè nào).</summary>
        public bool AllGeckosGone
        {
            get
            {
                for (int i = 0; i < _geckos.Count; i++)
                {
                    if (!_geckos[i].IsGone)
                    {
                        return false;
                    }
                }

                return true;
            }
        }

        /// <summary>Danh sách toàn bộ lỗ đã thêm vào bảng (bao gồm cả lỗ đã biến mất).</summary>
        public IReadOnlyList<Hole> Holes => _holes;

        /// <summary>Danh sách các cơ chế đang gắn trên bảng.</summary>
        public IReadOnlyList<IBoardMechanic> Mechanics => _mechanics;

        /// <summary>Số lượt đã trôi qua (tăng thêm 1 sau mỗi lần có đoạn tắc kè vào lỗ).</summary>
        public int Turns { get; private set; }

        /// <summary>
        /// Hàm hỏi bên ngoài xem khay còn ô trống nhận tắc kè hay không (mặc định luôn trả về <c>true</c>).
        /// </summary>
        public Func<bool> HasTraySpace
        {
            get => _hasTraySpace;
            set => _hasTraySpace = value ?? DefaultHasTraySpace;
        }

        /// <summary>Phát ra sau khi một tắc kè mới được thêm vào bảng (kể cả lúc dựng màn hoặc do cơ chế nhả giữa ván).</summary>
        public event Action<Gecko> GeckoAdded;

        /// <summary>Phát ra sau khi một tắc kè di chuyển thường 1 ô thành công.</summary>
        public event Action<Gecko, GeckoEnd> GeckoMoved;

        /// <summary>Phát ra sau khi một đoạn tắc kè vào lỗ và rời khỏi bảng.</summary>
        public event Action<ExitInfo> GeckoExited;

        /// <summary>Phát ra sau khi một tắc kè bị loại bỏ trực tiếp khỏi bảng (ví dụ booster Xóa màu, không tính lượt).</summary>
        public event Action<Gecko> GeckoRemoved;

        /// <summary>
        /// Phát ra khi một tắc kè trên bảng được thay thế / đổi trạng thái tại chỗ sau khi vào lỗ
        /// (ví dụ lớp bên trong của tắc kè lồng nhau lộ ra tại đúng các ô cũ để view vẽ lại màu).
        /// </summary>
        public event Action<Gecko> GeckoChanged;

        /// <summary>Phát ra sau khi bộ đếm lượt tăng và các cơ chế đã xử lý lượt mới.</summary>
        public event Action<int> TurnAdvanced;

        /// <summary>Khởi tạo bảng trống kích thước <paramref name="rows"/> × <paramref name="cols"/>.</summary>
        /// <exception cref="ArgumentException">Ném ra khi kích thước bảng nhỏ hơn hoặc bằng 0.</exception>
        public BoardModel(int rows, int cols)
        {
            if (rows <= 0 || cols <= 0)
            {
                throw new ArgumentException("Kích thước bảng phải lớn hơn 0.");
            }

            Rows = rows;
            Cols = cols;

            int count = rows * cols;
            _walls = new bool[count];
            _occupancy = new int[count];
            _holeAt = new int[count];
            for (int i = 0; i < count; i++)
            {
                _occupancy[i] = -1;
                _holeAt[i] = -1;
            }

            _geckos = new List<Gecko>();
            _holes = new List<Hole>();
            _mechanics = new List<IBoardMechanic>();
            _hasTraySpace = DefaultHasTraySpace;
            Turns = 0;
        }

        private BoardModel(
            int rows,
            int cols,
            bool[] walls,
            int[] occupancy,
            int[] holeAt,
            List<Gecko> geckos,
            List<Hole> holes,
            List<IBoardMechanic> mechanics,
            Func<bool> hasTraySpace,
            int turns)
        {
            Rows = rows;
            Cols = cols;
            _walls = walls;
            _occupancy = occupancy;
            _holeAt = holeAt;
            _geckos = geckos;
            _holes = holes;
            _mechanics = mechanics;
            _hasTraySpace = hasTraySpace;
            Turns = turns;
        }

        /// <summary>Kiểm tra ô <paramref name="cell"/> có nằm trong biên bảng hay không.</summary>
        public bool InBounds(Cell cell)
        {
            return cell.R >= 0 && cell.R < Rows && cell.C >= 0 && cell.C < Cols;
        }

        /// <summary>Đặt hoặc gỡ tường tại ô <paramref name="cell"/>.</summary>
        /// <exception cref="ArgumentException">Ném ra khi <paramref name="cell"/> nằm ngoài biên bảng.</exception>
        public void SetWall(Cell cell, bool isWall)
        {
            if (!InBounds(cell))
            {
                throw new ArgumentException($"Ô {cell} nằm ngoài biên bảng.", nameof(cell));
            }

            _walls[Index(cell)] = isWall;
        }

        /// <summary>Kiểm tra ô <paramref name="cell"/> có phải là tường hay không (ngoài biên trả về <c>false</c>).</summary>
        public bool IsWall(Cell cell)
        {
            if (!InBounds(cell))
            {
                return false;
            }

            return _walls[Index(cell)];
        }

        /// <summary>Thêm một tắc kè một đoạn màu vào bảng và kiểm tra hợp lệ toàn bộ ô thân.</summary>
        /// <exception cref="ArgumentException">Ném ra khi chuỗi ô rỗng, ngoài biên, không liên tiếp 4 hướng, trùng ô hoặc chồng lên tường / tắc kè / lỗ.</exception>
        public Gecko AddGecko(int color, int value, IList<Cell> cells)
        {
            if (cells == null || cells.Count == 0)
            {
                throw new ArgumentException("Tắc kè phải có ít nhất 1 ô.", nameof(cells));
            }

            GeckoSegment[] singleSegment = { new GeckoSegment(color, value, cells.Count) };
            return AddGecko(cells, singleSegment);
        }

        /// <summary>Thêm một tắc kè nhiều đoạn màu vào bảng; tổng độ dài các đoạn phải bằng số ô thân.</summary>
        /// <exception cref="ArgumentException">Ném ra khi dữ liệu ô hoặc đoạn màu không hợp lệ.</exception>
        public Gecko AddGecko(IList<Cell> cells, IList<GeckoSegment> segments)
        {
            if (cells == null || cells.Count == 0)
            {
                throw new ArgumentException("Tắc kè phải có ít nhất 1 ô.", nameof(cells));
            }

            if (segments == null || segments.Count == 0)
            {
                throw new ArgumentException("Tắc kè phải có ít nhất 1 đoạn màu.", nameof(segments));
            }

            int totalLength = 0;
            for (int i = 0; i < segments.Count; i++)
            {
                if (segments[i].Length <= 0)
                {
                    throw new ArgumentException("Độ dài mỗi đoạn tắc kè phải lớn hơn 0.", nameof(segments));
                }

                totalLength += segments[i].Length;
            }

            if (totalLength != cells.Count)
            {
                throw new ArgumentException("Tổng độ dài các đoạn phải bằng số ô thân của tắc kè.", nameof(segments));
            }

            for (int i = 0; i < cells.Count; i++)
            {
                Cell cell = cells[i];
                if (!InBounds(cell))
                {
                    throw new ArgumentException($"Ô {cell} nằm ngoài biên bảng.", nameof(cells));
                }

                if (i > 0 && DirectionOf(cells[i - 1], cell) < 0)
                {
                    throw new ArgumentException($"Hai ô liên tiếp {cells[i - 1]} và {cell} không kề 4 hướng.", nameof(cells));
                }

                for (int j = 0; j < i; j++)
                {
                    if (cells[j] == cell)
                    {
                        throw new ArgumentException($"Ô {cell} bị lặp lại trong thân tắc kè.", nameof(cells));
                    }
                }

                int idx = Index(cell);
                if (_walls[idx])
                {
                    throw new ArgumentException($"Ô {cell} đang là tường.", nameof(cells));
                }

                if (_occupancy[idx] >= 0)
                {
                    throw new ArgumentException($"Ô {cell} đã có tắc kè khác chiếm giữ.", nameof(cells));
                }

                if (_holeAt[idx] >= 0)
                {
                    throw new ArgumentException($"Ô {cell} đã có lỗ.", nameof(cells));
                }
            }

            int geckoId = _geckos.Count;
            Gecko gecko = new Gecko(geckoId, cells, segments);
            _geckos.Add(gecko);

            for (int i = 0; i < cells.Count; i++)
            {
                _occupancy[Index(cells[i])] = geckoId;
            }

            GeckoAdded?.Invoke(gecko);
            return gecko;
        }

        /// <summary>Thêm một lỗ đơn màu tại ô <paramref name="cell"/>.</summary>
        /// <exception cref="ArgumentException">Ném ra khi ô ngoài biên hoặc đang bị tường / tắc kè / lỗ khác chiếm.</exception>
        public Hole AddHole(Cell cell, int color, HoleKind kind = HoleKind.Normal)
        {
            int[] singleColor = { color };
            return AddHole(cell, singleColor, kind);
        }

        /// <summary>Thêm một lỗ có hàng đợi nhiều màu tại ô <paramref name="cell"/>.</summary>
        /// <exception cref="ArgumentException">Ném ra khi ô không hợp lệ hoặc hàng đợi màu rỗng.</exception>
        public Hole AddHole(Cell cell, IList<int> colors, HoleKind kind)
        {
            if (!InBounds(cell))
            {
                throw new ArgumentException($"Ô {cell} nằm ngoài biên bảng.", nameof(cell));
            }

            if (colors == null || colors.Count == 0)
            {
                throw new ArgumentException("Lỗ phải có ít nhất 1 màu.", nameof(colors));
            }

            int idx = Index(cell);
            if (_walls[idx])
            {
                throw new ArgumentException($"Không thể đặt lỗ lên tường tại {cell}.", nameof(cell));
            }

            if (_occupancy[idx] >= 0)
            {
                throw new ArgumentException($"Không thể đặt lỗ lên tắc kè tại {cell}.", nameof(cell));
            }

            if (_holeAt[idx] >= 0)
            {
                throw new ArgumentException($"Ô {cell} đã có lỗ khác.", nameof(cell));
            }

            int holeId = _holes.Count;
            Hole hole = new Hole(holeId, cell, colors, kind);
            _holes.Add(hole);
            _holeAt[idx] = holeId;
            return hole;
        }

        /// <summary>Gắn một cơ chế bảng vào model.</summary>
        /// <exception cref="ArgumentNullException">Ném ra khi <paramref name="mechanic"/> là <c>null</c>.</exception>
        public void AddMechanic(IBoardMechanic mechanic)
        {
            if (mechanic == null)
            {
                throw new ArgumentNullException(nameof(mechanic));
            }

            _mechanics.Add(mechanic);
        }

        /// <summary>Tìm cơ chế đầu tiên thuộc kiểu <typeparamref name="T"/> đang gắn trên bảng.</summary>
        public bool TryGetMechanic<T>(out T mechanic) where T : class, IBoardMechanic
        {
            for (int i = 0; i < _mechanics.Count; i++)
            {
                if (_mechanics[i] is T found)
                {
                    mechanic = found;
                    return true;
                }
            }

            mechanic = null;
            return false;
        }

        /// <summary>Lấy mã tắc kè đang sống đứng tại ô <paramref name="cell"/>, hoặc -1 nếu trống / ngoài biên.</summary>
        public int GeckoIdAt(Cell cell)
        {
            if (!InBounds(cell))
            {
                return -1;
            }

            return _occupancy[Index(cell)];
        }

        /// <summary>Lấy mã lỗ chưa biến mất tại ô <paramref name="cell"/>, hoặc -1 nếu không có / đã biến mất / ngoài biên.</summary>
        public int HoleIdAt(Cell cell)
        {
            if (!InBounds(cell))
            {
                return -1;
            }

            return _holeAt[Index(cell)];
        }

        /// <summary>Lấy lý do đầu tiên chặn <paramref name="gecko"/> di chuyển (<see cref="StepBlock.None"/> nếu kéo được).</summary>
        public StepBlock GetMoveBlock(Gecko gecko)
        {
            if (gecko == null || gecko.IsGone)
            {
                return StepBlock.GeckoCannotMove;
            }

            for (int i = 0; i < _mechanics.Count; i++)
            {
                StepBlock block = _mechanics[i].GetMoveBlock(this, gecko);
                if (block != StepBlock.None)
                {
                    return block;
                }
            }

            return StepBlock.None;
        }

        /// <summary>Kiểm tra tắc kè <paramref name="gecko"/> còn trên bảng và được mọi cơ chế cho phép di chuyển.</summary>
        public bool CanMove(Gecko gecko)
        {
            return GetMoveBlock(gecko) == StepBlock.None;
        }

        /// <summary>Lấy lý do đầu tiên chặn tắc kè <paramref name="gecko"/> vào lỗ bằng đầu mút <paramref name="end"/> (<see cref="StepBlock.None"/> nếu được vào lỗ).</summary>
        public StepBlock GetExitBlock(Gecko gecko, GeckoEnd end)
        {
            StepBlock moveBlock = GetMoveBlock(gecko);
            if (moveBlock != StepBlock.None)
            {
                return moveBlock;
            }

            for (int i = 0; i < _mechanics.Count; i++)
            {
                StepBlock block = _mechanics[i].GetExitBlock(this, gecko, end);
                if (block != StepBlock.None)
                {
                    return block;
                }
            }

            return StepBlock.None;
        }

        /// <summary>Kiểm tra tắc kè <paramref name="gecko"/> có thể vào lỗ bằng đầu mút <paramref name="end"/>.</summary>
        public bool CanExit(Gecko gecko, GeckoEnd end)
        {
            return GetExitBlock(gecko, end) == StepBlock.None;
        }

        /// <summary>Lấy lý do đầu tiên chặn vào lỗ <paramref name="hole"/> (<see cref="StepBlock.None"/> nếu lỗ đang mở).</summary>
        public StepBlock GetHoleBlock(Hole hole)
        {
            if (hole == null || hole.IsGone)
            {
                return StepBlock.HoleClosed;
            }

            if (hole.Kind == HoleKind.Permanent && hole.IsUsed)
            {
                return StepBlock.HoleClosed;
            }

            for (int i = 0; i < _mechanics.Count; i++)
            {
                StepBlock block = _mechanics[i].GetHoleBlock(this, hole);
                if (block != StepBlock.None)
                {
                    return block;
                }
            }

            return StepBlock.None;
        }

        /// <summary>Kiểm tra lỗ <paramref name="hole"/> đang mở (chưa biến mất, không phải lỗ vĩnh viễn đã dùng và được mọi cơ chế cho phép).</summary>
        public bool IsHoleOpen(Hole hole)
        {
            return GetHoleBlock(hole) == StepBlock.None;
        }

        /// <summary>
        /// Kiểm tra một bước kéo đầu mút <paramref name="end"/> của <paramref name="gecko"/> sang <paramref name="target"/>
        /// mà không thay đổi trạng thái và không cấp phát bộ nhớ trên heap.
        /// </summary>
        public StepResult CheckStep(Gecko gecko, GeckoEnd end, Cell target)
        {
            if (gecko == null)
            {
                return StepResult.Blocked(StepBlock.GeckoCannotMove);
            }

            return CheckStepFrom(gecko, gecko.Cells, end, target, false);
        }

        /// <summary>
        /// Kiểm tra một bước kéo đầu mút <paramref name="end"/> của <paramref name="g"/> từ danh sách ô thân giả định <paramref name="cells"/>
        /// sang <paramref name="target"/> mà không thay đổi trạng thái bảng.
        /// Dùng chung cho <see cref="CheckStep"/> và tìm đường BFS (<see cref="MoveFinder"/>).
        /// </summary>
        public StepResult CheckStepFrom(Gecko g, IReadOnlyList<Cell> cells, GeckoEnd end, Cell target, bool ignoreTraySpace)
        {
            if (g == null || cells == null || cells.Count == 0)
            {
                return StepResult.Blocked(StepBlock.GeckoCannotMove);
            }

            StepBlock moveBlock = GetMoveBlock(g);
            if (moveBlock != StepBlock.None)
            {
                return StepResult.Blocked(moveBlock);
            }

            if (!InBounds(target))
            {
                return StepResult.Blocked(StepBlock.OutOfBounds);
            }

            Cell endCell = end == GeckoEnd.Head ? cells[0] : cells[cells.Count - 1];
            int dir = DirectionOf(endCell, target);
            if (dir < 0)
            {
                return StepResult.Blocked(StepBlock.NotAdjacent);
            }

            int targetIdx = Index(target);
            if (_walls[targetIdx])
            {
                return StepResult.Blocked(StepBlock.Wall, dir);
            }

            for (int i = 0; i < cells.Count; i++)
            {
                if (cells[i] == target)
                {
                    return StepResult.Blocked(StepBlock.Self, dir);
                }
            }

            for (int i = 0; i < _mechanics.Count; i++)
            {
                if (_mechanics[i].IsCellBlocked(this, target))
                {
                    return StepResult.Blocked(StepBlock.Obstacle, dir);
                }
            }

            int holeId = _holeAt[targetIdx];
            if (holeId >= 0)
            {
                Hole hole = _holes[holeId];
                if (!hole.IsGone)
                {
                    if (hole.CurrentColor != g.EndColor(end))
                    {
                        return StepResult.Blocked(StepBlock.HoleWrongColor, dir, holeId);
                    }

                    StepBlock holeBlock = GetHoleBlock(hole);
                    if (holeBlock != StepBlock.None)
                    {
                        return StepResult.Blocked(holeBlock, dir, holeId);
                    }

                    StepBlock exitBlock = GetExitBlock(g, end);
                    if (exitBlock != StepBlock.None)
                    {
                        return StepResult.Blocked(exitBlock, dir, holeId);
                    }

                    if (!ignoreTraySpace && !_hasTraySpace())
                    {
                        return StepResult.Blocked(StepBlock.TrayFull, dir, holeId);
                    }

                    return StepResult.EnterHole(holeId, dir);
                }
            }

            int occupantId = _occupancy[targetIdx];
            if (occupantId >= 0 && occupantId != g.Id)
            {
                return StepResult.Blocked(StepBlock.Occupied, dir);
            }

            for (int i = 0; i < _mechanics.Count; i++)
            {
                StepBlock block = _mechanics[i].CheckEnterCell(this, g, end, target, dir);
                if (block != StepBlock.None)
                {
                    return StepResult.Blocked(block, dir);
                }
            }

            return StepResult.Allowed(dir);
        }

        /// <summary>
        /// Thực thi một bước di chuyển của <paramref name="gecko"/> nếu hợp lệ.
        /// Nếu bị chặn thì giữ nguyên trạng thái bảng và trả về lý do chặn.
        /// </summary>
        public StepResult TryStep(Gecko gecko, GeckoEnd end, Cell target)
        {
            StepResult result = CheckStep(gecko, end, target);
            if (!result.Ok)
            {
                return result;
            }

            if (!result.EntersHole)
            {
                ApplyNormalStep(gecko, end, target);
                return result;
            }

            ApplyHoleExit(gecko, end, result.HoleId);
            return result;
        }

        /// <summary>
        /// Cho tắc kè <paramref name="gecko"/> chui thẳng vào lỗ <paramref name="holeId"/> bằng đầu mút <paramref name="end"/>
        /// mà không cần đứng kề lỗ (dùng cho booster Chui lỗ). Kiểm tra trạng thái giữ tắc kè, lỗ mở, đúng màu và khay còn chỗ;
        /// khi hợp lệ sẽ chạy đúng luồng <see cref="ApplyHoleExit"/> (tăng lượt, phát <see cref="GeckoExited"/> và chạy cơ chế).
        /// </summary>
        public bool TryForceExit(Gecko gecko, GeckoEnd end, int holeId, out StepBlock reason)
        {
            if (gecko == null || gecko.IsGone || gecko.Cells.Count == 0 || gecko.Segments.Count == 0)
            {
                reason = StepBlock.GeckoCannotMove;
                return false;
            }

            StepBlock moveBlock = GetMoveBlock(gecko);
            if (moveBlock != StepBlock.None)
            {
                reason = moveBlock;
                return false;
            }

            StepBlock exitBlock = GetExitBlock(gecko, end);
            if (exitBlock != StepBlock.None)
            {
                reason = exitBlock;
                return false;
            }

            if (holeId < 0 || holeId >= _holes.Count)
            {
                reason = StepBlock.HoleClosed;
                return false;
            }

            Hole hole = _holes[holeId];
            if (hole == null || hole.IsGone)
            {
                reason = StepBlock.HoleClosed;
                return false;
            }

            if (hole.CurrentColor != gecko.EndColor(end))
            {
                reason = StepBlock.HoleWrongColor;
                return false;
            }

            StepBlock holeBlock = GetHoleBlock(hole);
            if (holeBlock != StepBlock.None)
            {
                reason = holeBlock;
                return false;
            }

            if (!_hasTraySpace())
            {
                reason = StepBlock.TrayFull;
                return false;
            }

            ApplyHoleExit(gecko, end, holeId);
            reason = StepBlock.None;
            return true;
        }

        /// <summary>
        /// Loại bỏ trực tiếp một tắc kè khỏi bảng (dùng cho booster Xóa màu): giải phóng các ô chiếm chỗ,
        /// đặt <see cref="Gecko.IsGone"/> = <c>true</c>, xóa danh sách ô / đoạn và phát <see cref="GeckoRemoved"/>.
        /// Không tăng <see cref="Turns"/>.
        /// </summary>
        public bool RemoveGecko(Gecko gecko)
        {
            if (gecko == null || gecko.IsGone)
            {
                return false;
            }

            List<Cell> cells = gecko.Cells;
            for (int i = 0; i < cells.Count; i++)
            {
                Cell cell = cells[i];
                if (InBounds(cell) && _occupancy[Index(cell)] == gecko.Id)
                {
                    _occupancy[Index(cell)] = -1;
                }
            }

            int color = gecko.HeadColor;
            cells.Clear();
            gecko.Segments.Clear();
            gecko.IsGone = true;

            // Con này không bao giờ vào lỗ nữa: tiêu luôn 1 lượt màu của nó trong lỗ, không thì lỗ chờ mãi.
            ConsumeHoleColorOf(color);

            for (int i = 0; i < _mechanics.Count; i++)
            {
                _mechanics[i].OnGeckoRemoved(this, gecko);
            }

            GeckoRemoved?.Invoke(gecko);
            return true;
        }

        /// <summary>
        /// Dùng booster Búa đánh vào ô <paramref name="cell"/>: duyệt các cơ chế theo thứ tự,
        /// cơ chế đầu tiên phá thành công sẽ dừng và trả về <c>true</c>. Không tăng <see cref="Turns"/>.
        /// </summary>
        public bool TryHammer(Cell cell)
        {
            if (!InBounds(cell))
            {
                return false;
            }

            for (int i = 0; i < _mechanics.Count; i++)
            {
                if (_mechanics[i].TryHammer(this, cell))
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>
        /// Tạo bản sao sâu độc lập của toàn bộ bảng (tường, lưới chiếm chỗ, tắc kè, lỗ và các cơ chế).
        /// Tham chiếu delegate <see cref="HasTraySpace"/> được giữ nguyên; các sự kiện C# không được sao chép.
        /// </summary>
        public BoardModel Clone()
        {
            int count = Rows * Cols;
            bool[] wallsCopy = new bool[count];
            int[] occupancyCopy = new int[count];
            int[] holeAtCopy = new int[count];
            Array.Copy(_walls, wallsCopy, count);
            Array.Copy(_occupancy, occupancyCopy, count);
            Array.Copy(_holeAt, holeAtCopy, count);

            List<Gecko> geckosCopy = new List<Gecko>(_geckos.Count);
            for (int i = 0; i < _geckos.Count; i++)
            {
                geckosCopy.Add(_geckos[i].Clone());
            }

            List<Hole> holesCopy = new List<Hole>(_holes.Count);
            for (int i = 0; i < _holes.Count; i++)
            {
                holesCopy.Add(_holes[i].Clone());
            }

            List<IBoardMechanic> mechanicsCopy = new List<IBoardMechanic>(_mechanics.Count);
            for (int i = 0; i < _mechanics.Count; i++)
            {
                mechanicsCopy.Add(_mechanics[i].Clone());
            }

            return new BoardModel(
                Rows,
                Cols,
                wallsCopy,
                occupancyCopy,
                holeAtCopy,
                geckosCopy,
                holesCopy,
                mechanicsCopy,
                _hasTraySpace,
                Turns);
        }

        private void ApplyNormalStep(Gecko gecko, GeckoEnd end, Cell target)
        {
            List<Cell> cells = gecko.Cells;
            int lastIdx = cells.Count - 1;
            Cell vacated;

            if (end == GeckoEnd.Head)
            {
                vacated = cells[lastIdx];
                for (int i = lastIdx; i > 0; i--)
                {
                    cells[i] = cells[i - 1];
                }

                cells[0] = target;
            }
            else
            {
                vacated = cells[0];
                for (int i = 0; i < lastIdx; i++)
                {
                    cells[i] = cells[i + 1];
                }

                cells[lastIdx] = target;
            }

            _occupancy[Index(vacated)] = -1;
            _occupancy[Index(target)] = gecko.Id;

            for (int i = 0; i < _mechanics.Count; i++)
            {
                _mechanics[i].OnStep(this, gecko, end);
            }

            GeckoMoved?.Invoke(gecko, end);
        }

        private void ApplyHoleExit(Gecko gecko, GeckoEnd end, int holeId)
        {
            int segIdx = end == GeckoEnd.Head ? 0 : gecko.Segments.Count - 1;
            GeckoSegment seg = gecko.Segments[segIdx];
            gecko.Segments.RemoveAt(segIdx);

            List<Cell> cells = gecko.Cells;
            int n = cells.Count;
            int k = seg.Length < n ? seg.Length : n;
            int remaining = n - k;
            Cell[] exitedCells = new Cell[k];

            // Lưu danh sách ô thân trước bước vào lỗ (đầu → đuôi) khi đoạn cuối sắp rời bảng
            // để cơ chế như lồng nhau có thể hồi lại lớp trong tại đúng các ô cũ.
            Cell[] cellsBefore = null;
            if (gecko.Segments.Count == 0 || remaining == 0)
            {
                cellsBefore = new Cell[n];
                for (int i = 0; i < n; i++)
                {
                    cellsBefore[i] = cells[i];
                }
            }

            if (end == GeckoEnd.Head)
            {
                for (int i = 0; i < k; i++)
                {
                    exitedCells[i] = cells[i];
                }

                // Phần thân còn lại trượt tiến về phía lỗ (giữ n - k ô đầu), giải phóng k ô ở đầu xa.
                for (int i = remaining; i < n; i++)
                {
                    _occupancy[Index(cells[i])] = -1;
                }

                cells.RemoveRange(remaining, k);
            }
            else
            {
                for (int i = 0; i < k; i++)
                {
                    exitedCells[i] = cells[n - 1 - i];
                }

                // Phần thân còn lại trượt về phía lỗ ở đuôi (giữ n - k ô cuối), giải phóng k ô ở đầu xa.
                for (int i = 0; i < k; i++)
                {
                    _occupancy[Index(cells[i])] = -1;
                }

                cells.RemoveRange(0, k);
            }

            Hole hole = _holes[holeId];
            ConsumeHole(hole);

            bool geckoChanged = false;
            if (gecko.Segments.Count == 0 || cells.Count == 0)
            {
                // Đảm bảo giải phóng toàn bộ ô còn sót lại nếu tắc kè đã rời hẳn bảng.
                for (int i = 0; i < cells.Count; i++)
                {
                    _occupancy[Index(cells[i])] = -1;
                }

                cells.Clear();
                gecko.Segments.Clear();
                gecko.IsGone = true;

                // Chỉ hồi lại tắc kè nếu toàn bộ ô trước khi vào lỗ đều hợp lệ và đang trống (an toàn lưới chiếm chỗ).
                if (cellsBefore != null && cellsBefore.Length > 0 && CanRestoreCells(cellsBefore))
                {
                    for (int i = 0; i < _mechanics.Count; i++)
                    {
                        if (_mechanics[i].TryKeepGeckoAfterLastExit(this, gecko, cellsBefore, out GeckoSegment replacement))
                        {
                            RestoreGeckoCells(gecko, cellsBefore, replacement);
                            geckoChanged = true;
                            break;
                        }
                    }
                }
            }

            ExitInfo info = new ExitInfo(
                gecko.Id,
                seg.Color,
                seg.Value,
                end,
                hole.Id,
                hole.Cell,
                exitedCells);

            Turns++;
            GeckoExited?.Invoke(info);

            if (geckoChanged)
            {
                GeckoChanged?.Invoke(gecko);
            }

            for (int i = 0; i < _mechanics.Count; i++)
            {
                _mechanics[i].OnGeckoExited(this, gecko, info);
            }

            for (int i = 0; i < _mechanics.Count; i++)
            {
                _mechanics[i].OnTurn(this);
            }

            TurnAdvanced?.Invoke(Turns);
        }

        private bool CanRestoreCells(Cell[] cellsBefore)
        {
            for (int i = 0; i < cellsBefore.Length; i++)
            {
                Cell cell = cellsBefore[i];
                if (!InBounds(cell))
                {
                    return false;
                }

                int idx = Index(cell);
                if (_walls[idx] || _holeAt[idx] >= 0 || _occupancy[idx] >= 0)
                {
                    return false;
                }
            }

            return true;
        }

        private void RestoreGeckoCells(Gecko gecko, Cell[] cellsBefore, GeckoSegment replacement)
        {
            List<Cell> cells = gecko.Cells;
            cells.Clear();
            for (int i = 0; i < cellsBefore.Length; i++)
            {
                Cell cell = cellsBefore[i];
                cells.Add(cell);
                _occupancy[Index(cell)] = gecko.Id;
            }

            gecko.Segments.Clear();
            gecko.Segments.Add(new GeckoSegment(replacement.Color, replacement.Value, cellsBefore.Length));
            gecko.IsGone = false;
        }

        /// <summary>
        /// Bỏ 1 mục màu <paramref name="color"/> khỏi hàng đợi lỗ (rắn bị Xóa màu): ưu tiên lỗ đang nhận đúng màu đó,
        /// không có thì lỗ còn màu đó ở phía sau hàng đợi. Lỗ vĩnh viễn không đổi. Hết màu thì lỗ biến mất.
        /// </summary>
        private void ConsumeHoleColorOf(int color)
        {
            if (color < 0)
            {
                return;
            }

            Hole fallback = null;
            for (int i = 0; i < _holes.Count; i++)
            {
                Hole hole = _holes[i];
                if (hole == null || hole.IsGone || hole.Kind == HoleKind.Permanent)
                {
                    continue;
                }

                if (hole.CurrentColor == color)
                {
                    ConsumeHole(hole);
                    return;
                }

                if (fallback == null && hole.Colors.Contains(color))
                {
                    fallback = hole;
                }
            }

            if (fallback != null)
            {
                fallback.Colors.Remove(color);
                if (fallback.Colors.Count == 0)
                {
                    fallback.IsGone = true;
                    _holeAt[Index(fallback.Cell)] = -1;
                }
            }
        }

        private void ConsumeHole(Hole hole)
        {
            if (hole.Kind == HoleKind.Permanent)
            {
                hole.IsUsed = true;
                return;
            }

            if (hole.Colors.Count > 0)
            {
                hole.Colors.RemoveAt(0);
            }

            if (hole.Colors.Count == 0)
            {
                hole.IsGone = true;
                _holeAt[Index(hole.Cell)] = -1;
            }
        }

        private int Index(Cell cell)
        {
            return cell.R * Cols + cell.C;
        }

        /// <summary>Trả về chỉ số hướng trong <see cref="Cell.Dirs4"/> từ <paramref name="from"/> tới <paramref name="to"/>, hoặc -1 nếu không kề 4 hướng.</summary>
        private static int DirectionOf(Cell from, Cell to)
        {
            int dr = to.R - from.R;
            int dc = to.C - from.C;

            if (dr == -1 && dc == 0)
            {
                return 0;
            }

            if (dr == 0 && dc == 1)
            {
                return 1;
            }

            if (dr == 1 && dc == 0)
            {
                return 2;
            }

            if (dr == 0 && dc == -1)
            {
                return 3;
            }

            return -1;
        }
    }
}
