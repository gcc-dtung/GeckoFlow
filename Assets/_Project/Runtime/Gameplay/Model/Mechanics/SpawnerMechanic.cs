using System;
using System.Collections.Generic;

namespace SnackyGo.Features.Gameplay
{
    /// <summary>Trạng thái chỉ đọc của một lỗ nhả tắc kè trên bảng.</summary>
    public readonly struct SpawnerState
    {
        /// <summary>Tọa độ ô đặt lỗ nhả tắc kè.</summary>
        public readonly Cell Cell;

        /// <summary>Số lượt còn lại trước khi lỗ bắt đầu thử nhả tắc kè (0 nghĩa là đã sẵn sàng nhả).</summary>
        public readonly int Count;

        /// <summary>Chỉ số màu (theo bảng màu tranh) của tắc kè sẽ nhả ra.</summary>
        public readonly int Color;

        /// <summary>Số pixel tắc kè mới sẽ ăn trên tranh.</summary>
        public readonly int Value;

        /// <summary>Số ô thân của tắc kè mới khi bò ra bảng.</summary>
        public readonly int Len;

        /// <summary>Đúng nếu lỗ nhả đã nhả tắc kè xong và ô không còn chặn đường.</summary>
        public readonly bool IsSpawned;

        /// <summary>Bí danh của <see cref="Count"/> tương ứng trường <c>n</c> trong dữ liệu.</summary>
        public int N => Count;

        /// <summary>Khởi tạo trạng thái của một lỗ nhả tắc kè.</summary>
        public SpawnerState(Cell cell, int count, int color, int value, int len, bool isSpawned)
        {
            Cell = cell;
            Count = count > 0 ? count : 0;
            Color = color;
            Value = value;
            Len = len;
            IsSpawned = isSpawned;
        }
    }

    /// <summary>
    /// Cơ chế lỗ nhả tắc kè (GDD mục 5.2): ô nhả 1×1 chặn đường cho tới khi nhả xong.
    /// Mỗi lượt giảm số đếm N đi 1; khi N ≤ 0, sau mỗi lượt và sau mỗi bước kéo sẽ thử tìm đường tham lam đủ <see cref="SpawnerState.Len"/> ô trống để nhả tắc kè mới với đầu ở ô xa lỗ nhả nhất.
    /// </summary>
    public sealed class SpawnerMechanic : BoardMechanicBase
    {
        private readonly List<SpawnerState> _spawners;
        private readonly List<Cell> _pathBuffer;

        /// <summary>Danh sách toàn bộ lỗ nhả tắc kè trên bảng theo thứ tự đã thêm.</summary>
        public IReadOnlyList<SpawnerState> Spawners => _spawners;

        /// <summary>Phát ra sau mỗi lượt khi số đếm lượt của một lỗ nhả giảm (spawnerIndex, count mới).</summary>
        public event Action<int, int> CountChanged;

        /// <summary>Phát ra ngay sau khi một lỗ nhả sinh thành công tắc kè mới vào bảng (spawnerIndex, gecko).</summary>
        public event Action<int, Gecko> Spawned;

        /// <summary>Khởi tạo cơ chế lỗ nhả tắc kè trống.</summary>
        public SpawnerMechanic()
        {
            _spawners = new List<SpawnerState>();
            _pathBuffer = new List<Cell>(9);
        }

        private SpawnerMechanic(List<SpawnerState> spawners)
        {
            _spawners = spawners;
            _pathBuffer = new List<Cell>(9);
        }

        /// <summary>Thêm một lỗ nhả tắc kè tại <paramref name="cell"/> với số lượt <paramref name="n"/> và thông số tắc kè sẽ sinh.</summary>
        public void AddSpawner(Cell cell, int n, int color, int value, int len)
        {
            _spawners.Add(new SpawnerState(cell, n, color, value, len, false));
        }

        /// <inheritdoc />
        public override bool IsCellBlocked(BoardModel board, Cell cell)
        {
            for (int i = 0; i < _spawners.Count; i++)
            {
                SpawnerState spawner = _spawners[i];
                if (!spawner.IsSpawned && spawner.Cell == cell)
                {
                    return true;
                }
            }

            return false;
        }

        /// <inheritdoc />
        public override void OnStep(BoardModel board, Gecko gecko, GeckoEnd end)
        {
            TrySpawnAll(board);
        }

        /// <inheritdoc />
        public override void OnTurn(BoardModel board)
        {
            for (int i = 0; i < _spawners.Count; i++)
            {
                SpawnerState spawner = _spawners[i];
                if (spawner.IsSpawned || spawner.Count <= 0)
                {
                    continue;
                }

                int next = spawner.Count - 1;
                _spawners[i] = new SpawnerState(spawner.Cell, next, spawner.Color, spawner.Value, spawner.Len, false);
                CountChanged?.Invoke(i, next);
            }

            TrySpawnAll(board);
        }

        /// <inheritdoc />
        public override IBoardMechanic Clone()
        {
            List<SpawnerState> copy = new List<SpawnerState>(_spawners.Count);
            for (int i = 0; i < _spawners.Count; i++)
            {
                copy.Add(_spawners[i]);
            }

            return new SpawnerMechanic(copy);
        }

        private void TrySpawnAll(BoardModel board)
        {
            if (board == null)
            {
                return;
            }

            for (int i = 0; i < _spawners.Count; i++)
            {
                SpawnerState spawner = _spawners[i];
                if (spawner.IsSpawned || spawner.Count > 0)
                {
                    continue;
                }

                if (!TryFindSpawnPath(board, i, spawner.Cell, spawner.Len, _pathBuffer))
                {
                    continue;
                }

                // Đảo đường để đầu tắc kè (phần tử 0) là ô xa lỗ nhả nhất.
                _pathBuffer.Reverse();

                // Đánh dấu đã nhả trước khi gọi AddGecko để trạng thái nhất quán khi GeckoAdded phát.
                _spawners[i] = new SpawnerState(spawner.Cell, 0, spawner.Color, spawner.Value, spawner.Len, true);
                Gecko spawned = board.AddGecko(spawner.Color, spawner.Value, _pathBuffer);
                _pathBuffer.Clear();

                Spawned?.Invoke(i, spawned);
            }
        }

        private bool TryFindSpawnPath(BoardModel board, int spawnerIndex, Cell origin, int len, List<Cell> path)
        {
            if (len <= 0)
            {
                return false;
            }

            // Thử lần lượt 4 ô kề theo thứ tự Cell.Dirs4; mỗi ô bắt đầu đi tham lam sang ô trống kề chưa đi.
            for (int d = 0; d < Cell.Dirs4.Length; d++)
            {
                Cell start = origin.Offset(Cell.Dirs4[d]);
                if (!IsCellFreeForSpawn(board, start, spawnerIndex))
                {
                    continue;
                }

                path.Clear();
                path.Add(start);

                while (path.Count < len)
                {
                    Cell last = path[path.Count - 1];
                    bool moved = false;

                    for (int nd = 0; nd < Cell.Dirs4.Length; nd++)
                    {
                        Cell next = last.Offset(Cell.Dirs4[nd]);
                        if (!IsCellFreeForSpawn(board, next, spawnerIndex) || ContainsCell(path, next))
                        {
                            continue;
                        }

                        path.Add(next);
                        moved = true;
                        break;
                    }

                    if (!moved)
                    {
                        break;
                    }
                }

                // Khác prototype: bắt buộc tìm đủ đúng Len ô theo dữ liệu màn.
                if (path.Count == len)
                {
                    return true;
                }
            }

            path.Clear();
            return false;
        }

        private bool IsCellFreeForSpawn(BoardModel board, Cell cell, int ignoreSpawnerIndex)
        {
            if (!board.InBounds(cell) || board.IsWall(cell))
            {
                return false;
            }

            if (board.HoleIdAt(cell) >= 0 || board.GeckoIdAt(cell) >= 0)
            {
                return false;
            }

            // Tạm coi ô của chính spawner đang thử nhả là trống; các spawner chưa nhả khác vẫn chặn.
            for (int i = 0; i < _spawners.Count; i++)
            {
                if (i == ignoreSpawnerIndex)
                {
                    continue;
                }

                SpawnerState other = _spawners[i];
                if (!other.IsSpawned && other.Cell == cell)
                {
                    return false;
                }
            }

            IReadOnlyList<IBoardMechanic> mechanics = board.Mechanics;
            for (int i = 0; i < mechanics.Count; i++)
            {
                IBoardMechanic mechanic = mechanics[i];
                if (ReferenceEquals(mechanic, this))
                {
                    continue;
                }

                if (mechanic.IsCellBlocked(board, cell))
                {
                    return false;
                }
            }

            return true;
        }

        private static bool ContainsCell(List<Cell> list, Cell target)
        {
            for (int i = 0; i < list.Count; i++)
            {
                if (list[i] == target)
                {
                    return true;
                }
            }

            return false;
        }
    }
}
