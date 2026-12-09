using System;
using System.Collections.Generic;

namespace SnackyGo.Features.Gameplay
{
    /// <summary>Section "progress" trong save: tiến trình màn chơi và kỷ lục sao của người chơi (chỉ số 0-based).</summary>
    [Serializable]
    public class ProgressSave
    {
        public const string Key = "progress";

        /// <summary>Chỉ số màn (0-based) người chơi sẽ vào khi bấm Chơi.</summary>
        public int currentLevel;

        /// <summary>Chỉ số màn cao nhất đã thắng (-1 khi chưa thắng màn nào).</summary>
        public int highestCompleted = -1;

        /// <summary>Số sao cao nhất đạt được theo chỉ số màn 0-based (0..3).</summary>
        public List<int> stars = new List<int>();

        /// <summary>Tổng số sao người chơi đã đạt trên tất cả các màn.</summary>
        public int TotalStars
        {
            get
            {
                if (stars == null)
                {
                    return 0;
                }

                int total = 0;
                for (int i = 0; i < stars.Count; i++)
                {
                    if (stars[i] > 0)
                    {
                        total += stars[i];
                    }
                }

                return total;
            }
        }

        /// <summary>Lấy số sao cao nhất của màn <paramref name="levelIndex"/> (0 nếu chưa có hoặc ngoài phạm vi).</summary>
        public int GetStars(int levelIndex)
        {
            if (stars == null || levelIndex < 0 || levelIndex >= stars.Count)
            {
                return 0;
            }

            int value = stars[levelIndex];
            return value > 0 ? value : 0;
        }

        /// <summary>
        /// Ghi nhận số sao mới của màn <paramref name="levelIndex"/>, chỉ cập nhật khi cao hơn kỷ lục đã lưu.
        /// Trả về <c>true</c> nếu giá trị sao tăng lên.
        /// </summary>
        public bool RecordStars(int levelIndex, int earnedStars)
        {
            if (levelIndex < 0)
            {
                return false;
            }

            int clamped = earnedStars < 0
                ? 0
                : (earnedStars > StarRules.MaxStars ? StarRules.MaxStars : earnedStars);

            if (stars == null)
            {
                stars = new List<int>();
            }

            while (stars.Count <= levelIndex)
            {
                stars.Add(0);
            }

            if (clamped <= stars[levelIndex])
            {
                return false;
            }

            stars[levelIndex] = clamped;
            return true;
        }

        /// <summary>Xóa toàn bộ kỷ lục sao đã lưu.</summary>
        public void ClearStars()
        {
            stars?.Clear();
        }
    }
}
