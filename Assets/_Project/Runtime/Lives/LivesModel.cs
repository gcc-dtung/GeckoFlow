using System;

namespace SnackyGo.Features.Lives
{
    /// <summary>
    /// Logic tim thuần (nhận giờ hiện tại từ ngoài để test được). Lưu số tim + mốc bắt đầu đếm lượt hồi;
    /// mỗi lần đọc cộng bù số lượt đã trôi qua nên tắt game vẫn hồi. Đầy thì ngừng đếm.
    /// Chuyển thể từ <c>EnergyModel</c> của TestProject (bỏ phần vô hạn).
    /// </summary>
    public sealed class LivesModel
    {
        public LivesModel(int max, int refillSeconds, int lives, long refillStart)
        {
            Max = Math.Max(1, max);
            RefillSeconds = Math.Max(1, refillSeconds);
            Lives = Math.Max(0, Math.Min(lives, Max));
            RefillStart = refillStart;
        }

        public int Max { get; }
        public int RefillSeconds { get; }
        public int Lives { get; private set; }

        /// <summary>Unix giây; chỉ có nghĩa khi chưa đầy.</summary>
        public long RefillStart { get; private set; }

        public bool IsFull => Lives >= Max;

        /// <summary>Cộng các lượt hồi đã đủ thời gian. Trả <c>true</c> nếu số tim đổi.</summary>
        public bool Refresh(long now)
        {
            if (IsFull)
            {
                return false;
            }

            // Chưa có mốc, hoặc giờ bị lùi: đếm lại từ bây giờ.
            if (RefillStart <= 0 || RefillStart > now)
            {
                RefillStart = now;
            }

            long gained = (now - RefillStart) / RefillSeconds;
            if (gained <= 0)
            {
                return false;
            }

            Lives = (int)Math.Min(Max, Lives + gained);
            RefillStart = IsFull ? 0 : RefillStart + gained * RefillSeconds;
            return true;
        }

        /// <summary>Số giây tới lượt hồi kế tiếp; 0 khi đầy.</summary>
        public int SecondsToNext(long now)
        {
            if (IsFull)
            {
                return 0;
            }

            long start = RefillStart > 0 && RefillStart <= now ? RefillStart : now;
            return (int)Math.Max(0, RefillSeconds - (now - start));
        }

        /// <summary>Trừ 1 tim; trả <c>false</c> nếu đã hết.</summary>
        public bool TryConsume(long now)
        {
            Refresh(now);
            if (Lives <= 0)
            {
                return false;
            }

            if (IsFull)
            {
                RefillStart = now;
            }

            Lives--;
            return true;
        }

        /// <summary>Cộng tim (quảng cáo, coin), không vượt <see cref="Max"/>; đồng hồ hồi giữ nguyên.</summary>
        public void Add(int amount, long now)
        {
            if (amount <= 0)
            {
                return;
            }

            Refresh(now);
            Lives = Math.Min(Max, Lives + amount);
            if (IsFull)
            {
                RefillStart = 0;
            }
        }

        /// <summary>Cheat: đặt thẳng số tim.</summary>
        public void DebugSet(int lives, long now)
        {
            Lives = Math.Max(0, Math.Min(lives, Max));
            RefillStart = IsFull ? 0 : now;
        }

        /// <summary>Cheat: tua đồng hồ hồi đi <paramref name="seconds"/> giây.</summary>
        public void DebugSkip(int seconds)
        {
            if (RefillStart > 0)
            {
                RefillStart -= seconds;
            }
        }
    }
}
