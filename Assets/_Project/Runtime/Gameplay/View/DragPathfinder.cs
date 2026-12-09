using System.Collections.Generic;
using UnityEngine;

namespace SnackyGo.Features.Gameplay
{
    /// <summary>
    /// Tìm đường cho đầu đang kéo tới ô ngón tay chỉ (giống Gecko Out: chỉ vào ô nào đi tới được thì tắc kè tự vòng tới đó).
    /// BFS trên lưới; ô đi qua được = trong bảng, không tường, không lỗ (trừ ô đích), không tắc kè khác. Ô thân của chính nó
    /// được coi là trống từ lúc đuôi đã rút qua: ô thứ <c>k</c> tính từ đầu đang kéo (0 = đầu) đi vào được từ bước <c>n - k + 1</c>.
    /// Chỉ trả về bước đầu tiên; từng bước vẫn phải qua <see cref="BoardModel.TryStep"/> (cơ chế, khay đầy…).
    /// Không cấp phát mỗi lần gọi (bộ đệm tái sử dụng).
    /// </summary>
    public sealed class DragPathfinder
    {
        private static readonly int[] DirR = { -1, 0, 1, 0 };
        private static readonly int[] DirC = { 0, 1, 0, -1 };

        private int[] _dist = new int[0];
        private int[] _parent = new int[0];
        private int[] _bodyIndex = new int[0];
        private int[] _queue = new int[0];

        /// <summary>
        /// Tìm ô kế tiếp mà đầu <paramref name="end"/> của <paramref name="gecko"/> nên bước để tới <paramref name="target"/>
        /// theo đường ngắn nhất. Trả về <c>false</c> nếu đích là chính thân nó, không tới được, hoặc đầu đã ở đích.
        /// </summary>
        /// <param name="maxLength">Độ dài đường tối đa (ô) – tránh vòng quá xa khiến người chơi bất ngờ.</param>
        public bool TryFirstStep(BoardModel board, Gecko gecko, GeckoEnd end, Cell target, int maxLength, out Cell next)
        {
            return TryFirstStep(board, gecko, end, target, maxLength, target.R, target.C, out next);
        }

        /// <summary>
        /// Như trên, nhưng trong các đường ngắn nhất bằng nhau chọn đường bám sát đoạn thẳng từ ô xuất phát tới điểm ngắm
        /// (<paramref name="aimR"/>, <paramref name="aimC"/>: tọa độ ô dạng số thực, thường là vị trí ngón tay) → đi chéo kiểu bậc thang
        /// thay vì chữ L.
        /// </summary>
        public bool TryFirstStep(
            BoardModel board,
            Gecko gecko,
            GeckoEnd end,
            Cell target,
            int maxLength,
            float aimR,
            float aimC,
            out Cell next)
        {
            next = default;
            if (!RunBfs(board, gecko, end, target, maxLength, out int startIdx, out int targetIdx, out int cols))
            {
                return false;
            }

            int rows = board.Rows;
            int n = gecko.Cells.Count;
            float startR = startIdx / cols;
            float startC = startIdx % cols;

            // Lần ngược từ đích: mỗi bước chọn ô liền trước (khoảng cách BFS nhỏ hơn 1, bước sang hợp lệ) gần đoạn thẳng ngắm nhất.
            int cur = targetIdx;
            while (_dist[cur] > 1)
            {
                int d = _dist[cur];
                int r = cur / cols;
                int c = cur % cols;
                int best = _parent[cur];
                float bestScore = float.MaxValue;
                for (int dir = 0; dir < 4; dir++)
                {
                    // Ô trước = cur lùi ngược hướng dir; bước từ ô trước sang cur theo hướng dir.
                    int pr = r - DirR[dir];
                    int pc = c - DirC[dir];
                    if (pr < 0 || pr >= rows || pc < 0 || pc >= cols)
                    {
                        continue;
                    }

                    int pi = (pr * cols) + pc;
                    if (_dist[pi] != d - 1
                        || !IsPassable(board, gecko, end, new Cell(r, c), cur, cur == targetIdx, d, n, dir))
                    {
                        continue;
                    }

                    float score = SegmentDistanceSqr(pr, pc, startR, startC, aimR, aimC);
                    if (score < bestScore)
                    {
                        bestScore = score;
                        best = pi;
                    }
                }

                cur = best;
            }

            next = new Cell(cur / cols, cur % cols);
            return true;
        }

        private static float SegmentDistanceSqr(float pr, float pc, float ar, float ac, float br, float bc)
        {
            float dr = br - ar;
            float dc = bc - ac;
            float lenSqr = (dr * dr) + (dc * dc);
            float t = lenSqr > 1e-6f ? Mathf.Clamp01((((pr - ar) * dr) + ((pc - ac) * dc)) / lenSqr) : 0f;
            float er = pr - (ar + (t * dr));
            float ec = pc - (ac + (t * dc));
            return (er * er) + (ec * ec);
        }

        /// <summary>
        /// Tìm độ dài đường đi ngắn nhất (số bước) cho đầu <paramref name="end"/> của <paramref name="gecko"/>
        /// tới <paramref name="target"/> mà không cấp phát bộ nhớ.
        /// </summary>
        public bool TryGetPathLength(BoardModel board, Gecko gecko, GeckoEnd end, Cell target, int maxLength, out int length)
        {
            length = 0;
            if (!RunBfs(board, gecko, end, target, maxLength, out _, out int targetIdx, out _))
            {
                return false;
            }

            length = _dist[targetIdx];
            return length > 0;
        }

        /// <summary>
        /// Tìm toàn bộ đường ngắn nhất (gồm cả ô xuất phát và ô đích) cho đầu <paramref name="end"/> của <paramref name="gecko"/>
        /// tới <paramref name="target"/> và ghi vào <paramref name="result"/> (tái dùng danh sách, không cấp phát mảng phụ).
        /// Dùng cho bàn tay hướng dẫn tutorial vẽ đường kéo từ đầu tắc kè tới lỗ cùng màu.
        /// </summary>
        public bool TryFindPath(
            BoardModel board,
            Gecko gecko,
            GeckoEnd end,
            Cell target,
            int maxLength,
            List<Cell> result)
        {
            if (result == null)
            {
                return false;
            }

            result.Clear();
            if (!RunBfs(board, gecko, end, target, maxLength, out int startIdx, out int targetIdx, out int cols))
            {
                return false;
            }

            int cursor = targetIdx;
            while (cursor >= 0)
            {
                result.Add(new Cell(cursor / cols, cursor % cols));
                if (cursor == startIdx)
                {
                    break;
                }

                cursor = _parent[cursor];
            }

            result.Reverse();
            return result.Count > 1;
        }

        private bool RunBfs(
            BoardModel board,
            Gecko gecko,
            GeckoEnd end,
            Cell target,
            int maxLength,
            out int startIdx,
            out int targetIdx,
            out int cols)
        {
            startIdx = -1;
            targetIdx = -1;
            cols = 0;

            if (board == null || gecko == null || gecko.IsGone || gecko.Cells.Count == 0 || !board.InBounds(target))
            {
                return false;
            }

            int rows = board.Rows;
            cols = board.Cols;
            int size = rows * cols;
            EnsureBuffers(size);

            List<Cell> cells = gecko.Cells;
            int n = cells.Count;
            Cell start = gecko.EndCell(end);
            if (start == target)
            {
                return false;
            }

            for (int i = 0; i < size; i++)
            {
                _dist[i] = -1;
                _parent[i] = -1;
                _bodyIndex[i] = -1;
            }

            for (int k = 0; k < n; k++)
            {
                Cell c = end == GeckoEnd.Head ? cells[k] : cells[n - 1 - k];
                _bodyIndex[(c.R * cols) + c.C] = k;
            }

            targetIdx = (target.R * cols) + target.C;
            if (_bodyIndex[targetIdx] >= 0)
            {
                return false;
            }

            startIdx = (start.R * cols) + start.C;
            int head = 0;
            int tail = 0;
            _queue[tail++] = startIdx;
            _dist[startIdx] = 0;

            while (head < tail)
            {
                int cur = _queue[head++];
                int d = _dist[cur];
                if (cur == targetIdx)
                {
                    break;
                }

                if (d >= maxLength)
                {
                    continue;
                }

                int r = cur / cols;
                int c = cur % cols;
                for (int dir = 0; dir < 4; dir++)
                {
                    int nr = r + DirR[dir];
                    int nc = c + DirC[dir];
                    if (nr < 0 || nr >= rows || nc < 0 || nc >= cols)
                    {
                        continue;
                    }

                    int ni = (nr * cols) + nc;
                    if (_dist[ni] >= 0)
                    {
                        continue;
                    }

                    Cell cell = new Cell(nr, nc);
                    if (!IsPassable(board, gecko, end, cell, ni, ni == targetIdx, d + 1, n, dir))
                    {
                        continue;
                    }

                    _dist[ni] = d + 1;
                    _parent[ni] = cur;
                    _queue[tail++] = ni;
                }
            }

            return _dist[targetIdx] >= 0;
        }

        private bool IsPassable(
            BoardModel board,
            Gecko gecko,
            GeckoEnd end,
            Cell cell,
            int index,
            bool isTarget,
            int stepsToReach,
            int bodyLength,
            int dir)
        {
            if (board.IsWall(cell))
            {
                return false;
            }

            IReadOnlyList<IBoardMechanic> mechanics = board.Mechanics;
            for (int i = 0; i < mechanics.Count; i++)
            {
                if (mechanics[i].IsCellBlocked(board, cell))
                {
                    return false;
                }
            }

            // Lỗ chỉ được làm đích (chui vào), không đi xuyên qua.
            bool isHole = board.HoleIdAt(cell) >= 0;
            if (isHole && !isTarget)
            {
                return false;
            }

            int occupant = board.GeckoIdAt(cell);
            if (occupant >= 0 && occupant != gecko.Id)
            {
                return false;
            }

            if (!isHole)
            {
                for (int i = 0; i < mechanics.Count; i++)
                {
                    if (mechanics[i].CheckEnterCell(board, gecko, end, cell, dir) != StepBlock.None)
                    {
                        return false;
                    }
                }
            }

            int k = _bodyIndex[index];
            if (k >= 0)
            {
                // Ô thân của chính nó: đuôi rút khỏi ô thứ k sau n - k bước; model không cho bước vào ô thân
                // ngay trong bước đuôi đang rút (StepBlock.Self) nên chỉ đi vào được từ bước n - k + 1.
                return stepsToReach >= bodyLength - k + 1;
            }

            return true;
        }

        private void EnsureBuffers(int size)
        {
            if (_dist.Length >= size)
            {
                return;
            }

            _dist = new int[size];
            _parent = new int[size];
            _bodyIndex = new int[size];
            _queue = new int[size];
        }
    }
}
