using System;

namespace SnackyGo.Core.Contracts
{
    /// <summary>
    /// Hợp đồng ví coin dùng chung giữa các feature (Economy cài đặt, Shop và các mảng khác dùng mà không tham chiếu thẳng Economy).
    /// </summary>
    public interface ICoinWallet
    {
        /// <summary>Số coin hiện có.</summary>
        int Coins { get; }

        /// <summary>Phát ra mỗi khi số coin thay đổi (tham số: số coin mới).</summary>
        event Action<int> Changed;

        /// <summary>Cộng thêm <paramref name="amount"/> coin (bỏ qua nếu ≤ 0).</summary>
        void Add(int amount);

        /// <summary>Trừ <paramref name="amount"/> coin nếu đủ số dư; trả về <c>true</c> khi trừ thành công.</summary>
        bool TrySpend(int amount);
    }
}
