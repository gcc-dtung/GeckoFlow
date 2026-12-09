using System;
using System.Collections.Generic;

namespace SnackyGo.Features.Gameplay
{
    /// <summary>
    /// Cơ chế lỗ đóng băng (GDD mục 5.2): lỗ phủ băng số lượt N > 0 tạm thời đóng và chặn tắc kè vào lỗ (<see cref="StepBlock.HoleFrozen"/>).
    /// Mỗi lượt vào lỗ của tắc kè bất kỳ giảm N đi 1; khi N về 0 thì băng vỡ và lỗ mở bình thường.
    /// </summary>
    public sealed class FrozenHoleMechanic : BoardMechanicBase
    {
        private readonly Dictionary<int, int> _counts;

        /// <summary>Phát ra sau mỗi lượt khi số lượt đóng băng của một lỗ thay đổi (holeId, count mới).</summary>
        public event Action<int, int> CountChanged;

        /// <summary>Khởi tạo cơ chế lỗ đóng băng trống.</summary>
        public FrozenHoleMechanic()
        {
            _counts = new Dictionary<int, int>();
        }

        private FrozenHoleMechanic(Dictionary<int, int> counts)
        {
            _counts = counts;
        }

        /// <summary>Đặt số lượt đóng băng <paramref name="n"/> cho lỗ <paramref name="holeId"/> (≤ 0 nghĩa là không đóng băng).</summary>
        public void SetFrozen(int holeId, int n)
        {
            if (n > 0)
            {
                _counts[holeId] = n;
            }
            else
            {
                _counts.Remove(holeId);
            }
        }

        /// <summary>Lấy số lượt đóng băng còn lại của lỗ <paramref name="holeId"/> (0 nếu không bị băng).</summary>
        public int GetCount(int holeId)
        {
            return _counts.TryGetValue(holeId, out int count) ? count : 0;
        }

        /// <inheritdoc />
        public override bool IsHoleOpen(BoardModel board, Hole hole)
        {
            return hole == null || GetCount(hole.Id) <= 0;
        }

        /// <inheritdoc />
        public override StepBlock GetHoleBlock(BoardModel board, Hole hole)
        {
            if (hole != null && GetCount(hole.Id) > 0)
            {
                return StepBlock.HoleFrozen;
            }

            return StepBlock.None;
        }

        /// <inheritdoc />
        public override void OnTurn(BoardModel board)
        {
            if (board == null || _counts.Count == 0)
            {
                return;
            }

            IReadOnlyList<Hole> holes = board.Holes;
            for (int i = 0; i < holes.Count; i++)
            {
                Hole hole = holes[i];
                if (hole.IsGone)
                {
                    continue;
                }

                if (_counts.TryGetValue(hole.Id, out int count) && count > 0)
                {
                    int next = count - 1;
                    if (next > 0)
                    {
                        _counts[hole.Id] = next;
                    }
                    else
                    {
                        _counts.Remove(hole.Id);
                    }

                    CountChanged?.Invoke(hole.Id, next);
                }
            }
        }

        /// <inheritdoc />
        public override bool TryHammer(BoardModel board, Cell cell)
        {
            if (board == null)
            {
                return false;
            }

            int holeId = board.HoleIdAt(cell);
            if (holeId < 0 || GetCount(holeId) <= 0)
            {
                return false;
            }

            _counts.Remove(holeId);
            CountChanged?.Invoke(holeId, 0);
            return true;
        }

        /// <inheritdoc />
        public override IBoardMechanic Clone()
        {
            Dictionary<int, int> copy = new Dictionary<int, int>(_counts.Count);
            foreach (KeyValuePair<int, int> pair in _counts)
            {
                copy.Add(pair.Key, pair.Value);
            }

            return new FrozenHoleMechanic(copy);
        }
    }
}
