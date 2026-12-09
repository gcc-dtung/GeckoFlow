using System;
using System.Collections.Generic;

namespace SnackyGo.Features.Gameplay
{
    /// <summary>
    /// Bộ tìm kiếm nước đi vào lỗ cho các tắc kè trên <see cref="BoardModel"/> bằng BFS trên không gian trạng thái thân
    /// (tham khảo <c>geckoActions</c> / <c>applyAct</c> trong prototype <c>30-gen.js</c>).
    /// Dùng cho kiểm tra hết đường đi (<see cref="GameRules"/>) và solver.
    /// </summary>
    public static class MoveFinder
    {
        private const int MaxPathLength = 26;
        private const int MaxVisitedStates = 1200;

        [ThreadStatic]
        private static BfsWorkspace _workspace;

        /// <summary>
        /// Tìm đường vào lỗ ngắn nhất cho từng tắc kè có thể di chuyển trên <paramref name="board"/>.
        /// Xóa <paramref name="result"/> trước khi điền; trả về số nước đi vào lỗ tìm được.
        /// </summary>
        public static int FindExits(BoardModel board, List<ExitMove> result, bool ignoreTraySpace)
        {
            if (board == null)
            {
                throw new ArgumentNullException(nameof(board));
            }

            if (result == null)
            {
                throw new ArgumentNullException(nameof(result));
            }

            result.Clear();
            BfsWorkspace ws = GetWorkspace();
            IReadOnlyList<Gecko> geckos = board.Geckos;

            for (int i = 0; i < geckos.Count; i++)
            {
                Gecko gecko = geckos[i];
                if (!board.CanMove(gecko) || gecko.Cells.Count == 0 ||
                    (!board.CanExit(gecko, GeckoEnd.Head) && !board.CanExit(gecko, GeckoEnd.Tail)))
                {
                    continue;
                }

                if (TryFindShortestExit(board, gecko, ignoreTraySpace, true, ws, out ExitMove move))
                {
                    result.Add(move);
                }
            }

            return result.Count;
        }

        /// <summary>
        /// Kiểm tra nhanh trên <paramref name="board"/> có tồn tại ít nhất một nước đi vào lỗ hay không
        /// (bỏ qua trạng thái đầy của khay và dừng ngay khi thấy nước đi đầu tiên).
        /// </summary>
        public static bool HasAnyExit(BoardModel board)
        {
            if (board == null)
            {
                throw new ArgumentNullException(nameof(board));
            }

            BfsWorkspace ws = GetWorkspace();
            IReadOnlyList<Gecko> geckos = board.Geckos;

            for (int i = 0; i < geckos.Count; i++)
            {
                Gecko gecko = geckos[i];
                if (!board.CanMove(gecko) || gecko.Cells.Count == 0 ||
                    (!board.CanExit(gecko, GeckoEnd.Head) && !board.CanExit(gecko, GeckoEnd.Tail)))
                {
                    continue;
                }

                if (TryFindShortestExit(board, gecko, true, false, ws, out _))
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>
        /// Phát lại toàn bộ chuỗi bước trong <paramref name="move"/> lên <paramref name="board"/> bằng <see cref="BoardModel.TryStep"/>.
        /// Trả về <c>false</c> ngay khi có bước không hợp lệ.
        /// </summary>
        public static bool Apply(BoardModel board, ExitMove move)
        {
            if (board == null || move == null || move.Path == null || move.Path.Count == 0)
            {
                return false;
            }

            Gecko gecko = FindGeckoById(board, move.GeckoId);
            if (gecko == null)
            {
                return false;
            }

            List<MoveStep> path = move.Path;
            for (int i = 0; i < path.Count; i++)
            {
                MoveStep step = path[i];
                StepResult stepResult = board.TryStep(gecko, step.End, step.Target);
                if (!stepResult.Ok)
                {
                    return false;
                }
            }

            return true;
        }

        private static bool TryFindShortestExit(
            BoardModel board,
            Gecko gecko,
            bool ignoreTraySpace,
            bool buildMove,
            BfsWorkspace ws,
            out ExitMove exitMove)
        {
            exitMove = null;

            List<Cell> initialCells = gecko.Cells;
            int bodyLen = initialCells.Count;
            if (bodyLen == 0)
            {
                return false;
            }

            ws.Prepare(bodyLen, MaxVisitedStates);

            // Nạp trạng thái gốc (nút 0) vào vùng nhớ thân phẳng và tập đã thăm.
            for (int i = 0; i < bodyLen; i++)
            {
                ws.BodyPool[i] = initialCells[i];
            }

            ws.Nodes[0] = new BfsNode(-1, default, 0);
            ws.Visited.Add(0);

            int head = 0;
            int nodeCount = 1;
            Cell[] currentBody = ws.CurrentBody;

            while (head < nodeCount)
            {
                int currentIdx = head;
                BfsNode current = ws.Nodes[currentIdx];
                head++;

                if (current.Depth >= MaxPathLength)
                {
                    continue;
                }

                int currentBodyOffset = currentIdx * bodyLen;
                for (int i = 0; i < bodyLen; i++)
                {
                    currentBody[i] = ws.BodyPool[currentBodyOffset + i];
                }

                for (int endIdx = 0; endIdx < 2; endIdx++)
                {
                    GeckoEnd end = endIdx == 0 ? GeckoEnd.Head : GeckoEnd.Tail;
                    Cell endCell = end == GeckoEnd.Head ? currentBody[0] : currentBody[bodyLen - 1];

                    for (int dir = 0; dir < 4; dir++)
                    {
                        Cell target = endCell.Offset(Cell.Dirs4[dir]);
                        StepResult res = board.CheckStepFrom(gecko, currentBody, end, target, ignoreTraySpace);
                        if (!res.Ok)
                        {
                            continue;
                        }

                        if (res.EntersHole)
                        {
                            if (buildMove)
                            {
                                List<MoveStep> path = BuildPath(ws.Nodes, currentIdx, current.Depth, new MoveStep(end, target));
                                int segIdx = end == GeckoEnd.Head ? 0 : gecko.Segments.Count - 1;
                                GeckoSegment seg = gecko.Segments[segIdx];
                                exitMove = new ExitMove(gecko.Id, end, path, res.HoleId, seg.Color, seg.Value);
                            }

                            return true;
                        }

                        // Nếu đã đạt giới hạn trạng thái hoặc bước kế tiếp đã chạm trần độ dài đường đi thì không cần đẩy vào hàng đợi.
                        int nextDepth = current.Depth + 1;
                        if (nextDepth >= MaxPathLength || nodeCount >= MaxVisitedStates)
                        {
                            continue;
                        }

                        int candidateOffset = nodeCount * bodyLen;
                        if (end == GeckoEnd.Head)
                        {
                            ws.BodyPool[candidateOffset] = target;
                            for (int i = 1; i < bodyLen; i++)
                            {
                                ws.BodyPool[candidateOffset + i] = currentBody[i - 1];
                            }
                        }
                        else
                        {
                            for (int i = 0; i < bodyLen - 1; i++)
                            {
                                ws.BodyPool[candidateOffset + i] = currentBody[i + 1];
                            }

                            ws.BodyPool[candidateOffset + bodyLen - 1] = target;
                        }

                        if (ws.Visited.Add(candidateOffset))
                        {
                            ws.Nodes[nodeCount] = new BfsNode(currentIdx, new MoveStep(end, target), nextDepth);
                            nodeCount++;
                        }
                    }
                }
            }

            return false;
        }

        private static List<MoveStep> BuildPath(BfsNode[] nodes, int parentIdx, int parentDepth, MoveStep lastStep)
        {
            int length = parentDepth + 1;
            List<MoveStep> path = new List<MoveStep>(length);
            for (int i = 0; i < length; i++)
            {
                path.Add(default);
            }

            path[length - 1] = lastStep;
            int cursor = parentIdx;
            int writeIdx = length - 2;
            while (cursor > 0 && writeIdx >= 0)
            {
                BfsNode node = nodes[cursor];
                path[writeIdx] = node.Step;
                cursor = node.ParentIndex;
                writeIdx--;
            }

            return path;
        }

        private static Gecko FindGeckoById(BoardModel board, int geckoId)
        {
            IReadOnlyList<Gecko> geckos = board.Geckos;
            if (geckoId >= 0 && geckoId < geckos.Count && geckos[geckoId].Id == geckoId)
            {
                return geckos[geckoId];
            }

            for (int i = 0; i < geckos.Count; i++)
            {
                if (geckos[i].Id == geckoId)
                {
                    return geckos[i];
                }
            }

            return null;
        }

        private static BfsWorkspace GetWorkspace()
        {
            if (_workspace == null)
            {
                _workspace = new BfsWorkspace();
            }

            return _workspace;
        }

        private readonly struct BfsNode
        {
            public readonly int ParentIndex;
            public readonly MoveStep Step;
            public readonly int Depth;

            public BfsNode(int parentIndex, MoveStep step, int depth)
            {
                ParentIndex = parentIndex;
                Step = step;
                Depth = depth;
            }
        }

        /// <summary>
        /// Bộ đệm tái dùng theo từng luồng cho BFS để không cấp phát bộ nhớ theo từng bước tìm kiếm.
        /// </summary>
        private sealed class BfsWorkspace
        {
            public BfsNode[] Nodes;
            public Cell[] BodyPool;
            public Cell[] CurrentBody;
            public readonly HashSet<int> Visited;
            public int BodyLength;

            public BfsWorkspace()
            {
                Nodes = new BfsNode[MaxVisitedStates];
                BodyPool = new Cell[(MaxVisitedStates + 1) * 6];
                CurrentBody = new Cell[6];
                Visited = new HashSet<int>(new BodyOffsetComparer(this));
            }

            public void Prepare(int bodyLength, int maxStates)
            {
                BodyLength = bodyLength;
                Visited.Clear();

                if (Nodes.Length < maxStates)
                {
                    Nodes = new BfsNode[maxStates];
                }

                int requiredPool = (maxStates + 1) * bodyLength;
                if (BodyPool.Length < requiredPool)
                {
                    BodyPool = new Cell[requiredPool];
                }

                if (CurrentBody.Length != bodyLength)
                {
                    CurrentBody = new Cell[bodyLength];
                }
            }
        }

        /// <summary>
        /// Bộ so sánh khóa trạng thái thân theo vị trí bắt đầu trong <see cref="BfsWorkspace.BodyPool"/>.
        /// </summary>
        private sealed class BodyOffsetComparer : IEqualityComparer<int>
        {
            private readonly BfsWorkspace _ws;

            public BodyOffsetComparer(BfsWorkspace ws)
            {
                _ws = ws;
            }

            public bool Equals(int offsetA, int offsetB)
            {
                Cell[] pool = _ws.BodyPool;
                int len = _ws.BodyLength;
                for (int i = 0; i < len; i++)
                {
                    if (pool[offsetA + i] != pool[offsetB + i])
                    {
                        return false;
                    }
                }

                return true;
            }

            public int GetHashCode(int offset)
            {
                Cell[] pool = _ws.BodyPool;
                int len = _ws.BodyLength;
                unchecked
                {
                    int hash = 17;
                    for (int i = 0; i < len; i++)
                    {
                        Cell cell = pool[offset + i];
                        hash = (hash * 31) + cell.R;
                        hash = (hash * 31) + cell.C;
                    }

                    return hash;
                }
            }
        }
    }
}
