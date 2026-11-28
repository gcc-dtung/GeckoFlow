using System.Collections.Generic;

namespace GeckoGo.Features.Gameplay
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

    /// <summary>Tìm đường theo (ô, hướng đầu) và kiểm đường về trước khi chọn pixel.</summary>
    internal sealed class WormPathfinder
    {
        private const int StepCost = 8;
        private const int TurnCost = 2;
        private readonly PictureModel _picture;
        private readonly int _columns;
        private readonly bool[] _blocked;
        private readonly bool[] _sweepOpen;
        private readonly Search _outbound;
        private readonly Search _inbound;
        private readonly List<int> _candidates = new List<int>();
        private readonly List<Cell> _arrivalBody = new List<Cell>();
        private readonly List<WormStep> _sweep = new List<WormStep>();
        private readonly int _edgeWeight;
        private readonly int _maxSegments;

        private sealed class Search
        {
            public readonly int[] Queue;
            public readonly int[] Parent;
            public readonly int[] Distance;
            public readonly int[] Turns;
            public readonly WormStep[] Steps;

            public Search(int capacity)
            {
                Queue = new int[capacity];
                Parent = new int[capacity];
                Distance = new int[capacity];
                Turns = new int[capacity];
                Steps = new WormStep[capacity];
            }
        }

        public WormPathfinder(PictureModel picture, WormConfig config)
        {
            _picture = picture;
            _edgeWeight = config.EdgeWeight;
            _maxSegments = System.Math.Max(1, config.MaxVisibleSegments);
            _columns = picture.Width + 2 * PictureModel.SideCorridorWidth;
            _blocked = new bool[(picture.Height + PictureModel.BottomCorridorRows - PictureModel.TopCorridorRow) * _columns];
            _sweepOpen = new bool[_blocked.Length];
            _outbound = new Search(_blocked.Length * 4);
            _inbound = new Search(_blocked.Length * 4);
        }

        public void SetTraffic(Worm[] worms, Worm self, Worm ignored = null)
        {
            System.Array.Clear(_blocked, 0, _blocked.Length);
            foreach (Worm worm in worms)
            {
                if (worm == self || worm == ignored || worm.State == WormState.Home)
                {
                    continue;
                }

                // Khi chui vào khay, khớp đầu đã xuống dưới mặt lưới.
                int firstOnGrid = worm.State == WormState.In ? 1 : 0;
                for (int i = firstOnGrid; i < worm.BodyList.Count; i++)
                {
                    _blocked[Index(worm.BodyList[i])] = true;
                }

                foreach (Cell cell in worm.PrevBodyList)
                {
                    _blocked[Index(cell)] = true;
                }

                BlockPath(worm.Path, worm.PathIndex);
                BlockPath(worm.ReturnPath, 0);
                if (worm.HasTarget)
                {
                    _blocked[Index(worm.Target)] = true;
                }
            }
        }

        private void BlockPath(List<WormStep> path, int start)
        {
            for (int i = start; i < path.Count; i++)
            {
                WormStep step = path[i];
                _blocked[Index(step.Destination)] = true;
                if (step.TurnSide != default)
                {
                    _blocked[Index(step.Clearance)] = true;
                }
            }
        }

        public void ReserveForWaitingWorm(Cell door, Cell target, List<WormStep> outbound, List<WormStep> inbound, Cell activeHead)
        {
            bool headAlreadyBlocked = _blocked[Index(activeHead)];
            _blocked[Index(door)] = true;
            _blocked[Index(target)] = true;
            BlockPath(outbound, 0);
            BlockPath(inbound, 0);
            // Con đang bò được rời ô đầu hiện tại. Con chờ vẫn cần đợi thân ô đó đi qua hết.
            _blocked[Index(activeHead)] = headAlreadyBlocked;
        }

        public bool FindTrip(Cell start, int heading, Cell door, int color, int remaining,
            IReadOnlyList<Cell> body, List<WormStep> outbound, List<WormStep> inbound, out Cell target)
        {
            target = default;
            if (_blocked[Index(start)] || _blocked[Index(door)] || _picture.CountExposed(color) == 0)
            {
                return false;
            }

            bool found = TryFindTrip(start, heading, door, color, remaining, body, outbound, inbound, false, out target)
                || (body.Count > 0 && TryFindTrip(start, heading, door, color, remaining, body, outbound, inbound, true, out target));
            bool straightBite = found && outbound.Count == 1
                && outbound[0].Destination == start.Offset(Cell.Dirs4[heading]);
            if (body.Count > 0 && remaining >= 2 && (!found || outbound.Count > 2 || straightBite)
                && TrySweep(start, heading, door, color, remaining, body, outbound, inbound, straightBite, out Cell sweepTarget))
            {
                target = sweepTarget;
                return true;
            }

            return found;
        }

        private bool TrySweep(Cell start, int heading, Cell door, int color, int remaining, IReadOnlyList<Cell> body,
            List<WormStep> outbound, List<WormStep> inbound, bool straightOnly, out Cell target)
        {
            // Nếu đổi sang hàng kề, đường ra có thể chỉ mở sau khi đã ăn vài pixel và đuôi dời đi.
            int turns = straightOnly ? 0 : 1;
            for (int approach = -turns; approach <= turns; approach++)
            {
                int firstDirection = (heading + approach + 4) % 4;
                Cell first = start.Offset(Cell.Dirs4[firstDirection]);
                if (!IsTarget(first, color) || !CanSweepInto(first, body))
                {
                    continue;
                }

                for (int bend = -turns; bend <= turns; bend++)
                {
                    int direction = (firstDirection + bend + 4) % 4;
                    _arrivalBody.Clear();
                    _arrivalBody.AddRange(body);
                    _sweep.Clear();
                    AddSweepStep(first);
                    int arrival = ExtendSweep(first, direction, door, color, remaining, out Cell end);
                    if (arrival >= 0)
                    {
                        outbound.Clear();
                        outbound.AddRange(_sweep);
                        BuildPath(_inbound, arrival, inbound);
                        ClearSweep();
                        target = end;
                        return true;
                    }

                    ClearSweep();
                }
            }

            target = default;
            return false;
        }

        private int ExtendSweep(Cell first, int direction, Cell door, int color, int remaining, out Cell end)
        {
            Cell next = first.Offset(Cell.Dirs4[direction]);
            while (_sweep.Count < remaining && _picture.InBounds(next.R, next.C)
                && _picture.ColorAt(next.R, next.C) == color && CanSweepInto(next, _arrivalBody))
            {
                AddSweepStep(next);
                int arrival = FindReturn(State(next, direction), door, next, false);
                if (arrival >= 0)
                {
                    end = next;
                    return arrival;
                }

                next = next.Offset(Cell.Dirs4[direction]);
            }

            end = default;
            return -1;
        }

        private bool CanSweepInto(Cell next, IReadOnlyList<Cell> body)
        {
            if (_blocked[Index(next)])
            {
                return false;
            }

            for (int i = 0; i < body.Count; i++)
            {
                if (body[i] == next)
                {
                    return false;
                }
            }

            return true;
        }

        private void AddSweepStep(Cell cell)
        {
            if (_arrivalBody.Count == _maxSegments)
            {
                _arrivalBody.RemoveAt(_arrivalBody.Count - 1);
            }

            _arrivalBody.Insert(0, cell);
            _sweep.Add(new WormStep(cell, eatsPixel: true));
            _sweepOpen[Index(cell)] = true;
        }

        private void ClearSweep()
        {
            foreach (WormStep step in _sweep)
            {
                _sweepOpen[Index(step.Destination)] = false;
            }
        }

        private bool TryFindTrip(Cell start, int heading, Cell door, int color, int remaining, IReadOnlyList<Cell> body,
            List<WormStep> outbound, List<WormStep> inbound, bool alternateOrder, out Cell target)
        {
            target = default;
            _candidates.Clear();
            int startState = State(start, heading);
            Explore(_outbound, startState, color, door, default, body, alternateOrder);

            int bestScore = int.MaxValue;
            bool found = false;
            foreach (int candidate in _candidates)
            {
                Cell pixel = CellAt(candidate);
                int score = Score(candidate, pixel, body.Count == 0);
                if (score >= bestScore)
                {
                    continue;
                }

                // Mô phỏng pixel mục tiêu đã được ăn để kiểm tra đường về từ chính hướng tiếp cận.
                BuildArrivalBody(candidate, body);
                int arrival = FindReturn(candidate, door, pixel, alternateOrder);
                if (arrival >= 0)
                {
                    bestScore = score;
                    found = true;
                    target = pixel;
                    BuildPath(_outbound, candidate, outbound);
                    BuildPath(_inbound, arrival, inbound);
                }
            }

            if (found || remaining < 2)
            {
                return found;
            }

            foreach (int candidate in _candidates)
            {
                int score = Score(candidate, CellAt(candidate), body.Count == 0);
                if (score < bestScore && TryExtendTrip(candidate, door, color, remaining, body, outbound, inbound, out Cell end))
                {
                    bestScore = score;
                    found = true;
                    target = end;
                }
            }

            return found;
        }

        private bool TryExtendTrip(int candidate, Cell door, int color, int remaining, IReadOnlyList<Cell> body,
            List<WormStep> outbound, List<WormStep> inbound, out Cell target)
        {
            Cell pixel = CellAt(candidate);
            for (int turn = -1; turn <= 1; turn++)
            {
                int direction = (candidate % 4 + turn + 4) % 4;
                BuildArrivalBody(candidate, body);
                _sweep.Clear();
                WormStep first = _outbound.Steps[candidate];
                _sweep.Add(new WormStep(pixel, first.TurnSide, first.Clearance, eatsPixel: true));
                _sweepOpen[Index(pixel)] = true;
                int arrival = ExtendSweep(pixel, direction, door, color, remaining, out target);
                ClearSweep();
                if (arrival >= 0)
                {
                    BuildPath(_outbound, candidate, outbound);
                    outbound.RemoveAt(outbound.Count - 1);
                    outbound.AddRange(_sweep);
                    BuildPath(_inbound, arrival, inbound);
                    return true;
                }
            }

            target = default;
            return false;
        }

        private int Score(int state, Cell pixel, bool leavingTray)
        {
            int edgeCost = leavingTray ? System.Math.Max(0, _edgeWeight) * StepCost : 1;
            return _outbound.Distance[state] * StepCost + _outbound.Turns[state] * TurnCost
                + _picture.EdgeDist(pixel.R, pixel.C) * edgeCost;
        }

        private int FindReturn(int approach, Cell door, Cell pixel, bool alternateOrder)
        {
            int arrival = Explore(_inbound, approach, -1, door, pixel, _arrivalBody, alternateOrder);
            return arrival >= 0 ? arrival : Explore(_inbound, approach, -1, door, pixel, _arrivalBody, !alternateOrder);
        }

        private int Explore(Search search, int start, int color, Cell door, Cell eaten, IReadOnlyList<Cell> body, bool alternateOrder)
        {
            System.Array.Fill(search.Parent, -2);
            search.Parent[start] = -1;
            search.Distance[start] = 0;
            search.Turns[start] = 0;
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
                    // Xét hướng thẳng trước và thử đổi nhánh ưu tiên nếu vết thân chặn tuyến đầu.
                    int direction = (heading + (alternateOrder ? 4 - option : option)) % 4;
                    Cell next = cell.Offset(Cell.Dirs4[direction]);
                    if (!Inside(next) || _blocked[Index(next)])
                    {
                        continue;
                    }

                    int state = State(next, direction);
                    if (search.Parent[state] != -2)
                    {
                        continue;
                    }

                    bool target = !returning && IsTarget(next, color);
                    if ((!target && !IsOpen(next, returning, eaten)) || OccupiesOwnBody(search, current, next, body))
                    {
                        continue;
                    }

                    WormStep step = new WormStep(next);
                    if (direction == (heading + 2) % 4
                        && !TryCornerTurn(cell, next, heading, returning, eaten, out step))
                    {
                        continue;
                    }

                    search.Parent[state] = current;
                    search.Distance[state] = search.Distance[current] + 1;
                    search.Turns[state] = search.Turns[current] + (direction == heading ? 0 : 1);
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

        private bool IsTarget(Cell cell, int color) => _picture.InBounds(cell.R, cell.C)
            && _picture.ColorAt(cell.R, cell.C) == color && _picture.IsExposed(cell.R, cell.C);

        private bool OccupiesOwnBody(Search search, int state, Cell cell, IReadOnlyList<Cell> body)
        {
            // Các ô mới nhất trên đường hợp thành thân hiện tại. Phần còn thiếu vẫn nằm trên thân lúc xuất phát.
            int remaining = System.Math.Max(1, body.Count);
            for (; state >= 0 && remaining > 0; state = search.Parent[state], remaining--)
            {
                if (CellAt(state) == cell)
                {
                    return true;
                }
            }

            for (int i = 1; i <= remaining; i++)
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
            // Tuyến về bắt đầu sau bước ăn nên dùng thân đã dài thêm một đốt.
            int length = System.Math.Min(_maxSegments, System.Math.Max(1, body.Count) + 1);
            _arrivalBody.Clear();
            for (int state = arrival; state >= 0 && _arrivalBody.Count < length; state = _outbound.Parent[state])
            {
                _arrivalBody.Add(CellAt(state));
            }

            for (int i = 1; _arrivalBody.Count < length; i++)
            {
                _arrivalBody.Add(body[i]);
            }
        }

        private bool TryCornerTurn(Cell pocket, Cell mouth, int heading, bool returning, Cell eaten, out WormStep step)
        {
            // Ô lõm như hình: đường thẳng kết thúc, miệng ô có lối ngang cho đầu lượn ra.
            // Một ngõ cụt thẳng không có lối ngang không tạo được cú quay.
            if (!IsOpen(pocket.Offset(Cell.Dirs4[heading]), returning, eaten))
            {
                for (int offset = 1; offset <= 3; offset += 2)
                {
                    Cell side = Cell.Dirs4[(heading + offset) % 4];
                    Cell clearance = mouth.Offset(side);
                    if (Walkable(clearance, returning, eaten))
                    {
                        step = new WormStep(mouth, side, clearance);
                        return true;
                    }
                }
            }

            step = default;
            return false;
        }

        private bool Walkable(Cell cell, bool returning, Cell eaten)
        {
            return IsOpen(cell, returning, eaten) && !_blocked[Index(cell)];
        }

        private bool IsOpen(Cell cell, bool returning, Cell eaten) => Inside(cell)
            && (cell.R < 0 || cell.R >= _picture.Height || cell.C < 0 || cell.C >= _picture.Width
                || (returning && (cell == eaten || _sweepOpen[Index(cell)]))
                || _picture.ColorAt(cell.R, cell.C) == PictureModel.Empty);

        private bool Inside(Cell cell) => cell.R >= PictureModel.TopCorridorRow
            && cell.R < _picture.Height + PictureModel.BottomCorridorRows
            && cell.C >= PictureModel.LeftCorridorColumn && cell.C < _picture.Width + PictureModel.SideCorridorWidth;

        private int Index(Cell cell) => (cell.R - PictureModel.TopCorridorRow) * _columns
            + cell.C - PictureModel.LeftCorridorColumn;
        private int State(Cell cell, int heading) => Index(cell) * 4 + heading;
        private Cell CellAt(int state) => new Cell(state / 4 / _columns + PictureModel.TopCorridorRow,
            state / 4 % _columns + PictureModel.LeftCorridorColumn);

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
