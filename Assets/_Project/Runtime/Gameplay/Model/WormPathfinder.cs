using System.Collections.Generic;

namespace SnackyGo.Features.Gameplay
{
    internal readonly struct WormStep
    {
        public readonly Cell Destination;
        public readonly Cell TurnSide;
        public readonly Cell Clearance;
        public readonly bool EatsPixel;

        public WormStep(Cell destination, Cell turnSide = default, Cell clearance = default, bool eatsPixel = false)
        {
            Destination = destination;
            TurnSide = turnSide;
            Clearance = clearance;
            EatsPixel = eatsPixel;
        }
    }

    /// <summary>
    /// Tìm đường ăn pixel tối ưu:
    /// - Rắn ra từ hành lang đáy, bò vòng hành lang trái / trên / phải quanh khung và xuyên qua các ô trống đã thông ra khung;
    ///   ăn được pixel ở cả 4 mép, lớp xa tâm (<see cref="PictureModel.EdgeDist(int, int)"/> nhỏ) trước, cùng lớp thì đường ngắn.
    /// - Nhiều rắn có thể ăn đồng thời và cắt ngang nhau theo lớp độ cao 3D; chỉ giữ chỗ ô mục tiêu đang nhắm để không tranh cùng 1 pixel.
    /// - Ưu tiên đường lượn mượt không quay 180° / không chồng thân ở vùng rộng; tự động mở fallback quay đầu trong ngách hẹp 1 ô
    ///   để không bao giờ bỏ sót khối có đường vào.
    /// </summary>
    internal sealed class WormPathfinder
    {
        private const int StepCost = 8;
        private const int TurnCost = 2;
        private const int ReverseCost = 10;
        private const int DeadEndCost = 5;
        // Mỗi vòng sâu hơn đắt hơn mọi quãng đường: trong các ô đã giao, ăn hết vòng ngoài rồi mới vào trong.
        private const int DepthCost = 1 << 20;
        private readonly PictureModel _picture;
        private readonly int _columns;
        private readonly bool[] _reservedTargets;
        private readonly Search _outbound;
        private readonly Search _inbound;
        private readonly List<int> _candidates = new List<int>();
        private readonly List<Cell> _arrivalBody = new List<Cell>();
        private readonly int _edgeWeight;
        private readonly int _maxSegments;
        private int[] _owner;
        private int[] _depth;
        private Worm[] _worms;
        private int _self = -1;
        private TargetMode _mode;

        /// <summary>Lần lượt: pixel được giao cho mình → pixel chưa giao cho ai → (khi cho phép) pixel của con đang nằm trong khay.</summary>
        private enum TargetMode
        {
            Own,
            Unowned,
            Steal,
        }

        private sealed class Search
        {
            public readonly int[] Queue;
            public readonly int[] Parent;
            public readonly int[] Distance;
            public readonly int[] Turns;
            public readonly int[] Reverses;
            public readonly WormStep[] Steps;

            public Search(int capacity)
            {
                Queue = new int[capacity];
                Parent = new int[capacity];
                Distance = new int[capacity];
                Turns = new int[capacity];
                Reverses = new int[capacity];
                Steps = new WormStep[capacity];
            }
        }

        public WormPathfinder(PictureModel picture, WormConfig config)
        {
            _picture = picture;
            _edgeWeight = config.EdgeWeight;
            _maxSegments = System.Math.Max(1, config.MaxVisibleSegments);
            _columns = picture.Width + (2 * PictureModel.SideCorridorWidth);
            int totalCells = (picture.Height + PictureModel.BottomCorridorRows - PictureModel.TopCorridorRow) * _columns;
            _reservedTargets = new bool[totalCells];
            _outbound = new Search(totalCells * 4);
            _inbound = new Search(totalCells * 4);
        }

        /// <summary>Gắn bảng chủ pixel và vòng của <see cref="WormPlanner"/> (null: không chia vùng / không xếp vòng).</summary>
        public void SetPlan(int[] owner, int[] depth = null)
        {
            _owner = owner;
            _depth = depth;
        }

        public void SetTraffic(Worm[] worms, Worm self, Worm ignored = null)
        {
            _worms = worms;
            _self = self.SlotIndex;
            System.Array.Clear(_reservedTargets, 0, _reservedTargets.Length);
            foreach (Worm worm in worms)
            {
                if (worm == self || worm == ignored || worm.State == WormState.Home)
                {
                    continue;
                }

                // Chỉ giữ chỗ ô pixel đích đang được con khác nhắm tới; cho phép các rắn cắt ngang nhau trên khoảng trống (3D crossing).
                if (worm.HasTarget && Inside(worm.Target))
                {
                    _reservedTargets[Index(worm.Target)] = true;
                }

                for (int i = worm.PathIndex; i < worm.Path.Count; i++)
                {
                    WormStep step = worm.Path[i];
                    if (step.EatsPixel && Inside(step.Destination))
                    {
                        _reservedTargets[Index(step.Destination)] = true;
                    }
                }
            }
        }

        public void ReserveForWaitingWorm(Cell door, Cell target, List<WormStep> outbound, List<WormStep> inbound, Cell activeHead)
        {
            if (Inside(target))
            {
                _reservedTargets[Index(target)] = true;
            }
        }

        public bool FindTrip(Cell start, int heading, Cell door, int color, int remaining,
            IReadOnlyList<Cell> body, List<WormStep> outbound, List<WormStep> inbound, bool allowSteal, out Cell target)
        {
            target = default;
            if (remaining <= 0 || _picture.CountExposed(color) == 0)
            {
                return false;
            }

            for (_mode = TargetMode.Own; _mode <= TargetMode.Steal; _mode++)
            {
                if ((_mode == TargetMode.Steal && !allowSteal) || !HasModeTarget(color))
                {
                    continue;
                }

                // Vòng 1: ưu tiên đường lượn mượt không đè thân / không quay 180° đột ngột.
                // Vòng 2: cho phép quay đầu trong ngách hẹp 1 ô để đảm bảo mọi khối có đường vào đều ăn được.
                if (TryFindTrip(start, heading, door, color, body, outbound, inbound, allowRelaxed: false, out target))
                {
                    // Thân tự chặn lối tới ô viền (vd. vừa chui vào khe mép khung): cho quay đầu nếu nhờ đó ăn được vòng ngoài hơn.
                    int depth = DepthAt(target);
                    if (depth > 0)
                    {
                        if (TryFindTrip(start, heading, door, color, body, outbound, inbound, allowRelaxed: true, out Cell outer)
                            && DepthAt(outer) < depth)
                        {
                            target = outer;
                            return true;
                        }

                        TryFindTrip(start, heading, door, color, body, outbound, inbound, allowRelaxed: false, out target);
                    }

                    return true;
                }

                if (TryFindTrip(start, heading, door, color, body, outbound, inbound, allowRelaxed: true, out target))
                {
                    return true;
                }
            }

            return false;
        }

        private bool HasModeTarget(int color)
        {
            for (int r = 0; r < _picture.Height; r++)
            {
                for (int c = 0; c < _picture.Width; c++)
                {
                    if (_picture.ColorAt(r, c) == color && OwnerAllows(r, c))
                    {
                        return true;
                    }
                }
            }

            return false;
        }

        private bool OwnerAllows(int r, int c)
        {
            int owner = _owner == null ? -1 : _owner[(r * _picture.Width) + c];
            switch (_mode)
            {
                case TargetMode.Own:
                    return owner == _self;
                case TargetMode.Unowned:
                    return owner < 0;
                default:
                    return owner >= 0 && owner != _self && _worms[owner].State == WormState.Home;
            }
        }

        private bool TryFindTrip(Cell start, int heading, Cell door, int color, IReadOnlyList<Cell> body,
            List<WormStep> outbound, List<WormStep> inbound, bool allowRelaxed, out Cell target)
        {
            target = default;
            _candidates.Clear();
            int startState = State(start, heading);
            Explore(_outbound, startState, color, door, default, body, allowRelaxed);

            if (_candidates.Count == 0)
            {
                return false;
            }

            bool leavingTray = body.Count == 0;
            int bestScore = int.MaxValue;
            int bestCandidate = -1;

            // Chọn ứng viên tốt nhất theo điểm đường đi ngắn + ít rẽ (+ ưu tiên gần mép nhẹ khi mới ra khay).
            // Ô nào được ăn đã do WormPlanner chọn; ở đây vẫn ăn theo vòng (ngoài trước) để nhìn thấy bóc từng lớp, cùng vòng thì đường ngắn.
            for (int i = 0; i < _candidates.Count; i++)
            {
                int candidate = _candidates[i];
                Cell pixel = CellAt(candidate);
                int score = Score(candidate, pixel, leavingTray);
                if (score < bestScore)
                {
                    bestScore = score;
                    bestCandidate = candidate;
                }
            }

            if (bestCandidate < 0)
            {
                return false;
            }

            Cell bestPixel = CellAt(bestCandidate);
            BuildArrivalBody(bestCandidate, body);
            int arrival = FindReturn(bestCandidate, door, bestPixel);
            if (arrival >= 0)
            {
                target = bestPixel;
                BuildPath(_outbound, bestCandidate, outbound);
                BuildPath(_inbound, arrival, inbound);
                return true;
            }

            // Nếu ứng viên gần nhất vì lý do hiếm nào đó chưa có đường về, thử các ứng viên còn lại theo thứ tự điểm tăng dần.
            int fallbackScore = int.MaxValue;
            bool found = false;
            for (int i = 0; i < _candidates.Count; i++)
            {
                int candidate = _candidates[i];
                if (candidate == bestCandidate)
                {
                    continue;
                }

                Cell pixel = CellAt(candidate);
                int score = Score(candidate, pixel, leavingTray);
                if (score >= fallbackScore)
                {
                    continue;
                }

                BuildArrivalBody(candidate, body);
                int ret = FindReturn(candidate, door, pixel);
                if (ret >= 0)
                {
                    fallbackScore = score;
                    found = true;
                    target = pixel;
                    BuildPath(_outbound, candidate, outbound);
                    BuildPath(_inbound, ret, inbound);
                }
            }

            return found;
        }

        private int Score(int state, Cell pixel, bool leavingTray)
        {
            int edgeCost = leavingTray ? System.Math.Max(0, _edgeWeight) : 1;
            return (DepthAt(pixel) * DepthCost)
                + (_outbound.Distance[state] * StepCost)
                + (_outbound.Turns[state] * TurnCost)
                + (_outbound.Reverses[state] * ReverseCost)
                + (_picture.EdgeDist(pixel.R, pixel.C) * edgeCost)
                + (SameColorNeighbors(pixel) * DeadEndCost);
        }

        private int DepthAt(Cell pixel) => _depth == null || !_picture.InBounds(pixel.R, pixel.C)
            ? 0
            : _depth[(pixel.R * _picture.Width) + pixel.C];

        // Ăn ô cụt (ít ô cùng màu kề) trước để không bỏ sót pixel lẻ rồi phải quay lại.
        private int SameColorNeighbors(Cell pixel)
        {
            int color = _picture.ColorAt(pixel.R, pixel.C);
            int count = 0;
            for (int d = 0; d < 4; d++)
            {
                Cell n = pixel.Offset(Cell.Dirs4[d]);
                if (_picture.InBounds(n.R, n.C) && _picture.ColorAt(n.R, n.C) == color)
                {
                    count++;
                }
            }

            return count;
        }

        private int FindReturn(int approach, Cell door, Cell pixel)
        {
            // Thử đường về mượt trước; nếu đang trong ngách hẹp 1 ô thì dùng vòng 2 cho phép quay đầu lùi ra.
            int arrival = Explore(_inbound, approach, -1, door, pixel, _arrivalBody, allowRelaxed: false);
            return arrival >= 0
                ? arrival
                : Explore(_inbound, approach, -1, door, pixel, _arrivalBody, allowRelaxed: true);
        }

        private int Explore(Search search, int start, int color, Cell door, Cell eaten, IReadOnlyList<Cell> body, bool allowRelaxed)
        {
            System.Array.Fill(search.Parent, -2);
            search.Parent[start] = -1;
            search.Distance[start] = 0;
            search.Turns[start] = 0;
            search.Reverses[start] = 0;
            search.Queue[0] = start;
            int count = 1;
            bool returning = color < 0;

            for (int read = 0; read < count; read++)
            {
                int current = search.Queue[read];
                Cell cell = CellAt(current);
                if (returning && cell == door)
                {
                    return current;
                }

                int heading = current % 4;
                for (int option = 0; option < 4; option++)
                {
                    // Thứ tự ưu tiên: thẳng (0), rẽ phải (1), rẽ trái (3), quay đầu 180° (2).
                    int turnOffset = option == 0 ? 0 : option == 1 ? 1 : option == 2 ? 3 : 2;
                    int direction = (heading + turnOffset) % 4;
                    bool isReverse = turnOffset == 2;
                    Cell next = cell.Offset(Cell.Dirs4[direction]);
                    if (!Inside(next))
                    {
                        continue;
                    }

                    int state = State(next, direction);
                    if (search.Parent[state] != -2)
                    {
                        continue;
                    }

                    bool target = !returning && IsTarget(next, color);
                    if (!target && !IsOpen(next, returning, eaten))
                    {
                        continue;
                    }

                    WormStep step = new WormStep(next, eatsPixel: target);
                    if (!allowRelaxed)
                    {
                        if (OccupiesOwnBody(search, current, next, body))
                        {
                            continue;
                        }

                        if (isReverse && !TryCornerTurn(cell, next, heading, returning, eaten, out step))
                        {
                            continue;
                        }
                    }
                    else if (isReverse)
                    {
                        // Nếu miệng ngách có lối ngang thì vẫn vẽ cung bo góc mượt; ngược lại quay đầu trực tiếp trong ngách 1 ô.
                        if (TryCornerTurn(cell, next, heading, returning, eaten, out WormStep cornerStep))
                        {
                            step = cornerStep;
                        }
                    }

                    search.Parent[state] = current;
                    search.Distance[state] = search.Distance[current] + 1;
                    search.Turns[state] = search.Turns[current] + (direction == heading ? 0 : 1);
                    search.Reverses[state] = search.Reverses[current] + (isReverse ? 1 : 0);
                    search.Steps[state] = step;
                    if (target)
                    {
                        _candidates.Add(state);
                    }
                    else
                    {
                        search.Queue[count++] = state;
                    }
                }
            }

            return -1;
        }

        private bool IsTarget(Cell cell, int color)
        {
            if (!_picture.InBounds(cell.R, cell.C) || _reservedTargets[Index(cell)])
            {
                return false;
            }

            return _picture.ColorAt(cell.R, cell.C) == color && _picture.IsExposed(cell.R, cell.C)
                && OwnerAllows(cell.R, cell.C);
        }

        private bool OccupiesOwnBody(Search search, int state, Cell cell, IReadOnlyList<Cell> body)
        {
            int remaining = System.Math.Max(1, body.Count);
            for (; state >= 0 && remaining > 0; state = search.Parent[state], remaining--)
            {
                if (CellAt(state) == cell)
                {
                    return true;
                }
            }

            for (int i = 1; i <= remaining && i < body.Count; i++)
            {
                if (body[i] == cell)
                {
                    return true;
                }
            }

            return false;
        }

        private void BuildArrivalBody(int arrival, IReadOnlyList<Cell> body)
        {
            int length = System.Math.Min(_maxSegments, System.Math.Max(1, body.Count) + 1);
            _arrivalBody.Clear();
            for (int state = arrival; state >= 0 && _arrivalBody.Count < length; state = _outbound.Parent[state])
            {
                _arrivalBody.Add(CellAt(state));
            }

            for (int i = 1; _arrivalBody.Count < length && i < body.Count; i++)
            {
                _arrivalBody.Add(body[i]);
            }
        }

        private bool TryCornerTurn(Cell pocket, Cell mouth, int heading, bool returning, Cell eaten, out WormStep step)
        {
            if (!IsOpen(pocket.Offset(Cell.Dirs4[heading]), returning, eaten))
            {
                for (int offset = 1; offset <= 3; offset += 2)
                {
                    Cell side = Cell.Dirs4[(heading + offset) % 4];
                    Cell clearance = mouth.Offset(side);
                    if (IsOpen(clearance, returning, eaten))
                    {
                        step = new WormStep(mouth, side, clearance);
                        return true;
                    }
                }
            }

            step = default;
            return false;
        }

        private bool IsOpen(Cell cell, bool returning, Cell eaten) => Inside(cell)
            && (cell.R < 0 || cell.R >= _picture.Height || cell.C < 0 || cell.C >= _picture.Width
                || (returning && cell == eaten)
                || _picture.ColorAt(cell.R, cell.C) == PictureModel.Empty);

        private bool Inside(Cell cell) => cell.R >= PictureModel.TopCorridorRow
            && cell.R < _picture.Height + PictureModel.BottomCorridorRows
            && cell.C >= PictureModel.LeftCorridorColumn && cell.C < _picture.Width + PictureModel.SideCorridorWidth;

        private int Index(Cell cell) => ((cell.R - PictureModel.TopCorridorRow) * _columns)
            + (cell.C - PictureModel.LeftCorridorColumn);
        private int State(Cell cell, int heading) => (Index(cell) * 4) + heading;
        private Cell CellAt(int state) => new Cell(
            ((state / 4) / _columns) + PictureModel.TopCorridorRow,
            ((state / 4) % _columns) + PictureModel.LeftCorridorColumn);

        private static void BuildPath(Search search, int arrival, List<WormStep> path)
        {
            path.Clear();
            for (int state = arrival; search.Parent[state] >= 0; state = search.Parent[state])
            {
                path.Add(search.Steps[state]);
            }

            path.Reverse();
        }
    }
}
