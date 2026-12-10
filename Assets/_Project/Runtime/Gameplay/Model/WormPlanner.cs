using System;
using System.Collections.Generic;

namespace SnackyGo.Features.Gameplay
{
    /// <summary>
    /// Chia trước pixel cho các tắc kè đang có trên khay. Mỗi con nhận đủ số còn phải ăn, bắt đầu từ 1 pixel
    /// đang lộ ở lớp ngoài gần nó rồi loang dọc theo lớp đó (<see cref="Depth"/> thấp trước), hết lớp mới vào lớp trong.
    /// Các con cùng màu chọn điểm bắt đầu xa nhau để tỏa ra các hướng khác nhau.
    /// <see cref="WormSim"/> gọi lại <see cref="Plan"/> mỗi khi khay đổi.
    /// </summary>
    internal sealed class WormPlanner
    {
        internal struct Request
        {
            public int Slot;
            public int Color;
            public int Quota;
            public Cell Start;
            public bool HasTarget;
            public Cell Target;
        }

        // Chọn điểm bắt đầu: mỗi vòng sâu vào trong tính bằng 6 ô đường đi; mỗi ô xa con cùng màu được trừ 3.
        private const int RingWeight = 6;
        private const int SpreadWeight = 3;
        private const int NoOwner = -1;

        private readonly PictureModel _picture;
        private readonly int _width;
        private readonly int _cells;
        private readonly long _depthWeight;
        private readonly bool[] _reach;
        private readonly int[] _queue;
        private readonly int[] _dist;
        private readonly bool[] _done;
        private readonly int[] _quota = new int[TrayModel.MaxSlots];
        private readonly int[] _speed = new int[TrayModel.MaxSlots];
        private readonly int[] _seed = new int[TrayModel.MaxSlots];
        private readonly List<long> _heap = new List<long>();
        private readonly List<int> _group = new List<int>(TrayModel.MaxSlots);

        /// <summary>Chủ của từng pixel (chỉ số r * Width + c): ô khay được giao, hoặc -1 nếu chưa giao cho ai.</summary>
        public readonly int[] Owner;

        /// <summary>
        /// Lớp của từng pixel tính từ khung tranh (0 = mép khung, tăng dần về tâm): xa tâm ăn trước.
        /// Cố định theo vị trí, không đổi khi ăn, nên lỗ khoét giữa tranh không biến pixel trong thành "viền".
        /// </summary>
        public readonly int[] Depth;

        private readonly int[] _original;

        public WormPlanner(PictureModel picture)
        {
            _picture = picture;
            _width = picture.Width;
            _cells = picture.Width * picture.Height;
            // Quãng đường lớn nhất < 2 × số ô + rộng + cao (đi liền khối sau khi vào qua hành lang), nên vòng luôn lấn át.
            _depthWeight = 8L * ((3 * _cells) + picture.Width + picture.Height);
            Owner = new int[_cells];
            _reach = new bool[_cells];
            _queue = new int[_cells];
            _dist = new int[TrayModel.MaxSlots * _cells];
            _done = new bool[TrayModel.MaxSlots * _cells];
            Array.Fill(Owner, NoOwner);
            Depth = new int[_cells];
            _original = new int[_cells];
            for (int i = 0; i < _cells; i++)
            {
                _original[i] = picture.ColorAt(i / _width, i % _width);
                Depth[i] = picture.EdgeDist(i / _width, i % _width);
            }
        }

        public void Plan(IReadOnlyList<Request> requests)
        {
            Array.Fill(Owner, NoOwner);
            for (int i = 0; i < requests.Count; i++)
            {
                int color = requests[i].Color;
                bool seen = false;
                for (int j = 0; j < i && !seen; j++)
                {
                    seen = requests[j].Color == color;
                }

                if (seen)
                {
                    continue;
                }

                _group.Clear();
                // Con đang ở ngoài có mục tiêu chọn trước để giữ đúng mục tiêu đang bò tới.
                for (int pass = 0; pass < 2; pass++)
                {
                    for (int j = i; j < requests.Count; j++)
                    {
                        if (requests[j].Color == color && requests[j].HasTarget == (pass == 0))
                        {
                            _group.Add(j);
                        }
                    }
                }

                PlanColor(requests, color);
            }
        }

        private void PlanColor(IReadOnlyList<Request> requests, int color)
        {
            MarkReach(color);
            for (int k = 0; k < _group.Count; k++)
            {
                Request request = requests[_group[k]];
                _quota[k] = request.Quota;
                _speed[k] = Math.Max(1, request.Quota);
                _seed[k] = PickSeed(request, color, k);
            }

            Grow(requests, color, allowThrough: false);
            // Con còn thiếu (bị vùng con khác chắn) được đi xuyên vùng đó để lấy pixel chưa ai nhận.
            Grow(requests, color, allowThrough: true);
        }

        /// <summary>Đánh dấu pixel màu <paramref name="color"/> ăn được về sau: nối với pixel đang lộ qua ô cùng màu hoặc ô trống.</summary>
        private void MarkReach(int color)
        {
            Array.Clear(_reach, 0, _cells);
            int count = 0;
            for (int i = 0; i < _cells; i++)
            {
                int r = i / _width;
                int c = i % _width;
                if (_picture.ColorAt(r, c) == color && _picture.IsExposed(r, c))
                {
                    _reach[i] = true;
                    _queue[count++] = i;
                }
            }

            for (int read = 0; read < count; read++)
            {
                int r = _queue[read] / _width;
                int c = _queue[read] % _width;
                for (int d = 0; d < 4; d++)
                {
                    int nr = r + Cell.Dirs4[d].R;
                    int nc = c + Cell.Dirs4[d].C;
                    if (!_picture.InBounds(nr, nc))
                    {
                        continue;
                    }

                    int n = (nr * _width) + nc;
                    int value = _picture.ColorAt(nr, nc);
                    if (!_reach[n] && (value == color || value == PictureModel.Empty))
                    {
                        _reach[n] = true;
                        _queue[count++] = n;
                    }
                }
            }
        }

        private int PickSeed(Request request, int color, int k)
        {
            if (request.HasTarget && _picture.InBounds(request.Target.R, request.Target.C)
                && _picture.ColorAt(request.Target.R, request.Target.C) == color)
            {
                int target = (request.Target.R * _width) + request.Target.C;
                if (!IsSeed(target, k))
                {
                    return target;
                }
            }

            int best = -1;
            int bestScore = int.MaxValue;
            for (int i = 0; i < _cells; i++)
            {
                int r = i / _width;
                int c = i % _width;
                if (_picture.ColorAt(r, c) != color || !_picture.IsExposed(r, c) || IsSeed(i, k))
                {
                    continue;
                }

                int score = (_picture.EdgeDist(r, c) * RingWeight)
                    + Math.Abs(r - request.Start.R) + Math.Abs(c - request.Start.C);
                int spread = int.MaxValue;
                for (int j = 0; j < k; j++)
                {
                    if (_seed[j] >= 0)
                    {
                        spread = Math.Min(spread, Math.Abs(r - (_seed[j] / _width)) + Math.Abs(c - (_seed[j] % _width)));
                    }
                }

                if (spread != int.MaxValue)
                {
                    // Càng xa điểm bắt đầu của con cùng màu càng tốt: 2 con tỏa ra 2 hướng.
                    score -= spread * SpreadWeight;
                }

                if (score < bestScore)
                {
                    bestScore = score;
                    best = i;
                }
            }

            return best;
        }

        private bool IsSeed(int cell, int count)
        {
            for (int j = 0; j < count; j++)
            {
                if (_seed[j] == cell)
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>
        /// Các con cùng loang ra từ điểm bắt đầu theo khoảng cách đường đi (hòa thì ô gần mép trước), mỗi pixel
        /// chưa ai nhận thì thuộc con tới trước, tới khi đủ số. Không đi xuyên vùng con khác trừ khi <paramref name="allowThrough"/>.
        /// </summary>
        private void Grow(IReadOnlyList<Request> requests, int color, bool allowThrough)
        {
            _heap.Clear();
            for (int k = 0; k < _group.Count; k++)
            {
                int offset = k * _cells;
                Array.Fill(_dist, int.MaxValue, offset, _cells);
                Array.Clear(_done, offset, _cells);
                if (_quota[k] <= 0 || _seed[k] < 0)
                {
                    continue;
                }

                // Mọi pixel đang lộ nối nhau qua hành lang quanh khung: loang từ tất cả (quãng = Manhattan tới điểm bắt đầu),
                // không chỉ mảng liền với điểm bắt đầu, để mảng mép khung bị màu khác chắn vẫn được giao trước lớp trong.
                // Thêm quãng phạt cho mảng khác (thử rộng + cao, số ô) làm màn 30 thua theo lời giải manifest nên không dùng.
                int seedR = _seed[k] / _width;
                int seedC = _seed[k] % _width;
                for (int i = 0; i < _cells; i++)
                {
                    int r = i / _width;
                    int c = i % _width;
                    if (i == _seed[k] || _picture.ColorAt(r, c) != color || !_picture.IsExposed(r, c))
                    {
                        continue;
                    }

                    int dist = Math.Abs(r - seedR) + Math.Abs(c - seedC);
                    _dist[offset + i] = dist;
                    Push(Key(k, i, color, dist), k, i);
                }

                // Mục tiêu đang bò tới giữ nguyên (đã là ô ngoài nhất lúc chọn); điểm bắt đầu mới vẫn xếp theo vòng.
                _dist[offset + _seed[k]] = 0;
                Push(requests[_group[k]].HasTarget ? 0 : Key(k, _seed[k], color, 0), k, _seed[k]);
            }

            while (_heap.Count > 0)
            {
                long item = Pop();
                int k = (int)((item >> 16) & 0xF);
                int cell = (int)(item & 0xFFFF);
                int offset = k * _cells;
                if (_quota[k] <= 0 || _done[offset + cell])
                {
                    continue;
                }

                _done[offset + cell] = true;
                int r = cell / _width;
                int c = cell % _width;
                if (_picture.ColorAt(r, c) == color)
                {
                    int slot = requests[_group[k]].Slot;
                    if (Owner[cell] == NoOwner)
                    {
                        Owner[cell] = slot;
                        _quota[k]--;
                        if (_quota[k] == 0)
                        {
                            continue;
                        }
                    }
                    else if (Owner[cell] != slot && !allowThrough)
                    {
                        continue;
                    }
                }

                int nextDist = _dist[offset + cell] + 1;
                for (int d = 0; d < 4; d++)
                {
                    int nr = r + Cell.Dirs4[d].R;
                    int nc = c + Cell.Dirs4[d].C;
                    if (!_picture.InBounds(nr, nc))
                    {
                        continue;
                    }

                    int n = (nr * _width) + nc;
                    if (!_reach[n] || _dist[offset + n] <= nextDist)
                    {
                        continue;
                    }

                    _dist[offset + n] = nextDist;
                    Push(Key(k, n, color, nextDist), k, n);
                }
            }
        }

        /// <summary>
        /// Luôn giao hết vòng ngoài rồi mới vào trong (Depth lấn át mọi quãng đường); cùng vòng thì gần trước.
        /// Con còn phải ăn nhiều loang nhanh hơn: vùng chia theo tỉ lệ phần ăn, con phần nhỏ gom phía gần nó.
        /// </summary>
        private long Key(int k, int cell, int color, int dist)
        {
            long ring = _original[cell] == color ? Depth[cell] : 0;
            long key = (ring * _depthWeight) + (dist * 8L) + _picture.EdgeDist(cell / _width, cell % _width);
            return (key * 1024) / _speed[k];
        }

        private void Push(long key, int k, int cell)
        {
            _heap.Add((key << 20) | ((long)k << 16) | (long)cell);
            int i = _heap.Count - 1;
            while (i > 0)
            {
                int parent = (i - 1) / 2;
                if (_heap[parent] <= _heap[i])
                {
                    break;
                }

                (_heap[parent], _heap[i]) = (_heap[i], _heap[parent]);
                i = parent;
            }
        }

        private long Pop()
        {
            long top = _heap[0];
            int last = _heap.Count - 1;
            _heap[0] = _heap[last];
            _heap.RemoveAt(last);
            int i = 0;
            while (true)
            {
                int left = (2 * i) + 1;
                int right = left + 1;
                int smallest = i;
                if (left < _heap.Count && _heap[left] < _heap[smallest])
                {
                    smallest = left;
                }

                if (right < _heap.Count && _heap[right] < _heap[smallest])
                {
                    smallest = right;
                }

                if (smallest == i)
                {
                    return top;
                }

                (_heap[smallest], _heap[i]) = (_heap[i], _heap[smallest]);
                i = smallest;
            }
        }
    }
}
