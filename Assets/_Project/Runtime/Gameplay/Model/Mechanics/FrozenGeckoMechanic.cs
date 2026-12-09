using System;
using System.Collections.Generic;

namespace SnackyGo.Features.Gameplay
{
    /// <summary>
    /// Cơ chế tắc kè đóng băng (GDD mục 5.2): tắc kè bọc băng số lượt N > 0 không thể kéo và không thể vào lỗ.
    /// Mỗi lượt vào lỗ của con khác sẽ giảm N đi 1; khi N về 0 thì băng vỡ và tắc kè hoạt động bình thường.
    /// </summary>
    public sealed class FrozenGeckoMechanic : BoardMechanicBase
    {
        private readonly Dictionary<int, int> _counts;

        /// <summary>Phát ra sau mỗi lượt khi số lượt đóng băng của một tắc kè thay đổi (geckoId, count mới).</summary>
        public event Action<int, int> CountChanged;

        /// <summary>Khởi tạo cơ chế tắc kè đóng băng trống.</summary>
        public FrozenGeckoMechanic()
        {
            _counts = new Dictionary<int, int>();
        }

        private FrozenGeckoMechanic(Dictionary<int, int> counts)
        {
            _counts = counts;
        }

        /// <summary>Đặt số lượt đóng băng <paramref name="n"/> cho tắc kè <paramref name="geckoId"/> (≤ 0 nghĩa là không đóng băng).</summary>
        public void SetFrozen(int geckoId, int n)
        {
            if (n > 0)
            {
                _counts[geckoId] = n;
            }
            else
            {
                _counts.Remove(geckoId);
            }
        }

        /// <summary>Lấy số lượt đóng băng còn lại của tắc kè <paramref name="geckoId"/> (0 nếu không bị băng).</summary>
        public int GetCount(int geckoId)
        {
            return _counts.TryGetValue(geckoId, out int count) ? count : 0;
        }

        /// <inheritdoc />
        public override bool CanMove(BoardModel board, Gecko gecko)
        {
            return gecko == null || GetCount(gecko.Id) <= 0;
        }

        /// <inheritdoc />
        public override StepBlock GetMoveBlock(BoardModel board, Gecko gecko)
        {
            if (gecko != null && GetCount(gecko.Id) > 0)
            {
                return StepBlock.GeckoFrozen;
            }

            return StepBlock.None;
        }

        /// <inheritdoc />
        public override bool CanExit(BoardModel board, Gecko gecko, GeckoEnd end)
        {
            return gecko == null || GetCount(gecko.Id) <= 0;
        }

        /// <inheritdoc />
        public override void OnTurn(BoardModel board)
        {
            if (board == null || _counts.Count == 0)
            {
                return;
            }

            IReadOnlyList<Gecko> geckos = board.Geckos;
            for (int i = 0; i < geckos.Count; i++)
            {
                Gecko gecko = geckos[i];
                if (gecko.IsGone)
                {
                    continue;
                }

                if (_counts.TryGetValue(gecko.Id, out int count) && count > 0)
                {
                    int next = count - 1;
                    if (next > 0)
                    {
                        _counts[gecko.Id] = next;
                    }
                    else
                    {
                        _counts.Remove(gecko.Id);
                    }

                    CountChanged?.Invoke(gecko.Id, next);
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

            int geckoId = board.GeckoIdAt(cell);
            if (geckoId < 0 || GetCount(geckoId) <= 0)
            {
                return false;
            }

            _counts.Remove(geckoId);
            CountChanged?.Invoke(geckoId, 0);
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

            return new FrozenGeckoMechanic(copy);
        }
    }
}
