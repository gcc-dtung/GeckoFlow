using System;

namespace SnackyGo.Features.Gameplay
{
    /// <summary>
    /// Section "booster" trong save: số lượt dự trữ và cờ đã tặng quà mở khóa của 3 booster
    /// theo chỉ số <see cref="BoosterType"/> (0 = Chui lỗ, 1 = Xóa màu, 2 = +1 lỗ).
    /// </summary>
    [Serializable]
    public class BoosterSave
    {
        public const string Key = "booster";

        /// <summary>Số lượt dự trữ hiện có của từng booster.</summary>
        public int[] counts = new int[BoosterRules.Count];

        /// <summary>Đúng nếu đã tặng quà mở khóa (<see cref="BoosterRules.UnlockGift"/> lượt) cho booster tương ứng.</summary>
        public bool[] gifted = new bool[BoosterRules.Count];

        /// <summary>Đúng nếu đã hoàn thành (hoặc hủy ở bước chọn) tutorial mở khóa cho booster tương ứng.</summary>
        public bool[] tutorialDone = new bool[BoosterRules.Count];

        /// <summary>Đảm bảo các mảng đủ <see cref="BoosterRules.Count"/> phần tử sau khi đọc JSON.</summary>
        public void EnsureArrays()
        {
            if (counts == null || counts.Length < BoosterRules.Count)
            {
                int[] next = new int[BoosterRules.Count];
                if (counts != null)
                {
                    int copyLen = counts.Length < next.Length ? counts.Length : next.Length;
                    Array.Copy(counts, next, copyLen);
                }

                counts = next;
            }

            if (gifted == null || gifted.Length < BoosterRules.Count)
            {
                bool[] next = new bool[BoosterRules.Count];
                if (gifted != null)
                {
                    int copyLen = gifted.Length < next.Length ? gifted.Length : next.Length;
                    Array.Copy(gifted, next, copyLen);
                }

                gifted = next;
            }

            if (tutorialDone == null || tutorialDone.Length < BoosterRules.Count)
            {
                bool[] next = new bool[BoosterRules.Count];
                if (tutorialDone != null)
                {
                    int copyLen = tutorialDone.Length < next.Length ? tutorialDone.Length : next.Length;
                    Array.Copy(tutorialDone, next, copyLen);
                }

                tutorialDone = next;
            }
        }

        /// <summary>Lấy số lượt dự trữ hiện có của booster <paramref name="type"/> (≥ 0).</summary>
        public int GetCount(BoosterType type)
        {
            EnsureArrays();
            int index = (int)type;
            if (index < 0 || index >= counts.Length)
            {
                return 0;
            }

            return counts[index] > 0 ? counts[index] : 0;
        }

        /// <summary>Cộng hoặc trừ số lượt của booster <paramref name="type"/> (kẹp tối thiểu 0).</summary>
        public void AddCount(BoosterType type, int delta)
        {
            EnsureArrays();
            int index = (int)type;
            if (index < 0 || index >= counts.Length)
            {
                return;
            }

            int next = counts[index] + delta;
            counts[index] = next > 0 ? next : 0;
        }

        /// <summary>Kiểm tra booster <paramref name="type"/> đã được tặng quà mở khóa hay chưa.</summary>
        public bool IsGifted(BoosterType type)
        {
            EnsureArrays();
            int index = (int)type;
            return index >= 0 && index < gifted.Length && gifted[index];
        }

        /// <summary>Đánh dấu booster <paramref name="type"/> đã nhận quà mở khóa.</summary>
        public void MarkGifted(BoosterType type)
        {
            EnsureArrays();
            int index = (int)type;
            if (index >= 0 && index < gifted.Length)
            {
                gifted[index] = true;
            }
        }

        /// <summary>Kiểm tra tutorial mở khóa của booster <paramref name="type"/> đã chạy xong hay chưa.</summary>
        public bool IsTutorialDone(BoosterType type)
        {
            EnsureArrays();
            int index = (int)type;
            return index >= 0 && index < tutorialDone.Length && tutorialDone[index];
        }

        /// <summary>Đánh dấu tutorial mở khóa của booster <paramref name="type"/> đã xong.</summary>
        public void MarkTutorialDone(BoosterType type)
        {
            EnsureArrays();
            int index = (int)type;
            if (index >= 0 && index < tutorialDone.Length)
            {
                tutorialDone[index] = true;
            }
        }

        /// <summary>Đặt lại trạng thái tutorial của mọi booster về chưa xong (dùng cho Cheat / kiểm thử).</summary>
        public void ResetTutorials()
        {
            EnsureArrays();
            for (int i = 0; i < tutorialDone.Length; i++)
            {
                tutorialDone[i] = false;
            }
        }
    }
}
