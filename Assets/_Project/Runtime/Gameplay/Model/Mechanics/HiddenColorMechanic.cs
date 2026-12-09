using System;
using System.Collections.Generic;

namespace SnackyGo.Features.Gameplay
{
    /// <summary>
    /// Cơ chế giấu màu (GDD mục 5.2): tắc kè bị giấu màu trong N lượt (N &gt; 0) vẫn kéo di chuyển bình thường
    /// nhưng chưa được vào lỗ (<see cref="StepBlock.GeckoHidden"/>).
    /// Mỗi lượt vào lỗ của tắc kè khác giảm N đi 1; khi N về 0 thì màu thật lộ ra và có thể vào lỗ.
    /// Màu thật vẫn được giữ nguyên trong <see cref="Gecko.Segments"/> nên lỗ khác màu vẫn chặn bình thường.
    /// </summary>
    public sealed class HiddenColorMechanic : BoardMechanicBase
    {
        private readonly Dictionary<int, int> _counts;

        /// <summary>Phát ra sau mỗi lượt khi số lượt giấu màu của một tắc kè thay đổi (geckoId, count mới).</summary>
        public event Action<int, int> CountChanged;

        /// <summary>Khởi tạo cơ chế giấu màu trống.</summary>
        public HiddenColorMechanic()
        {
            _counts = new Dictionary<int, int>();
        }

        private HiddenColorMechanic(Dictionary<int, int> counts)
        {
            _counts = counts;
        }

        /// <summary>Đặt số lượt giấu màu <paramref name="n"/> cho tắc kè <paramref name="geckoId"/> (≤ 0 nghĩa là không giấu màu).</summary>
        public void SetHidden(int geckoId, int n)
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

        /// <summary>Lấy số lượt giấu màu còn lại của tắc kè <paramref name="geckoId"/> (0 nếu đã lộ màu).</summary>
        public int GetCount(int geckoId)
        {
            return _counts.TryGetValue(geckoId, out int count) ? count : 0;
        }

        /// <summary>Kiểm tra tắc kè <paramref name="geckoId"/> hiện có đang bị giấu màu hay không.</summary>
        public bool IsHidden(int geckoId)
        {
            return GetCount(geckoId) > 0;
        }

        /// <inheritdoc />
        public override bool CanExit(BoardModel board, Gecko gecko, GeckoEnd end)
        {
            return gecko == null || GetCount(gecko.Id) <= 0;
        }

        /// <inheritdoc />
        public override StepBlock GetExitBlock(BoardModel board, Gecko gecko, GeckoEnd end)
        {
            if (gecko != null && GetCount(gecko.Id) > 0)
            {
                return StepBlock.GeckoHidden;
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
        public override IBoardMechanic Clone()
        {
            Dictionary<int, int> copy = new Dictionary<int, int>(_counts.Count);
            foreach (KeyValuePair<int, int> pair in _counts)
            {
                copy.Add(pair.Key, pair.Value);
            }

            return new HiddenColorMechanic(copy);
        }
    }
}
