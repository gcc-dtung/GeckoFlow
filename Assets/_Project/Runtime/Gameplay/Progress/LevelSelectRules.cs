using System.Collections.Generic;

namespace SnackyGo.Features.Gameplay
{
    /// <summary>
    /// Luật thuần kiểm tra trạng thái mở khóa và nhận diện màn có cơ chế mới trong popup Chọn màn (GDD mục 8.3).
    /// </summary>
    public static class LevelSelectRules
    {
        private const string FrozenGeckoKey = "frozen_gecko";
        private const string FrozenHoleKey = "frozen_hole";
        private const string LockKeyKey = "lock_key";

        /// <summary>
        /// Kiểm tra màn tại chỉ số <paramref name="index"/> (0-based) đã mở khóa hay chưa
        /// dựa trên chỉ số màn cao nhất đã thắng <paramref name="highestCompleted"/> (-1 khi chưa thắng màn nào).
        /// Màn mở khi <c>index &lt;= highestCompleted + 1</c> (màn 0 luôn mở).
        /// </summary>
        public static bool IsUnlocked(int index, int highestCompleted)
        {
            if (index < 0)
            {
                return false;
            }

            int normalizedHighest = highestCompleted < -1 ? -1 : highestCompleted;
            return index - 1 <= normalizedHighest;
        }

        /// <summary>
        /// Thu thập toàn bộ mã cơ chế xuất hiện trong <paramref name="level"/> (cả khai báo trong <c>introMechanics</c>
        /// lẫn cơ chế thực tế trên mọi phase của bảng).
        /// </summary>
        public static void CollectLevelMechanics(LevelData level, HashSet<string> destination)
        {
            if (destination == null)
            {
                return;
            }

            destination.Clear();
            if (level == null)
            {
                return;
            }

            if (level.introMechanics != null)
            {
                for (int i = 0; i < level.introMechanics.Count; i++)
                {
                    string id = level.introMechanics[i];
                    if (!string.IsNullOrWhiteSpace(id))
                    {
                        destination.Add(id.Trim().ToLowerInvariant());
                    }
                }
            }

            for (int p = 0; p < level.PhaseCount; p++)
            {
                BoardData board = level.GetPhaseBoard(p);
                if (board == null)
                {
                    continue;
                }

                if (board.floors != null && board.floors.Count > 0)
                {
                    destination.Add(MechanicKeys.ColorFloor);
                }

                if (board.holes != null)
                {
                    for (int i = 0; i < board.holes.Count; i++)
                    {
                        HoleData hole = board.holes[i];
                        if (hole == null)
                        {
                            continue;
                        }

                        if (hole.frozen > 0)
                        {
                            destination.Add(FrozenHoleKey);
                        }
                    }
                }

                if (board.geckos != null)
                {
                    for (int i = 0; i < board.geckos.Count; i++)
                    {
                        GeckoData gecko = board.geckos[i];
                        if (gecko == null)
                        {
                            continue;
                        }

                        if (gecko.frozen > 0)
                        {
                            destination.Add(FrozenGeckoKey);
                        }

                        if (!string.IsNullOrEmpty(gecko.lockColor) || !string.IsNullOrEmpty(gecko.keyColor))
                        {
                            destination.Add(LockKeyKey);
                        }

                        if (gecko.hidden > 0)
                        {
                            destination.Add(MechanicKeys.HiddenColor);
                        }

                        if (gecko.inner != null && gecko.inner.Count > 0)
                        {
                            destination.Add(MechanicKeys.Nested);
                        }

                        if (gecko.segs != null && gecko.segs.Count > 1)
                        {
                            destination.Add(MechanicKeys.Linked);
                        }
                    }
                }

                if (board.objects != null)
                {
                    for (int i = 0; i < board.objects.Count; i++)
                    {
                        ObjectData obj = board.objects[i];
                        if (obj != null && !string.IsNullOrWhiteSpace(obj.type))
                        {
                            destination.Add(obj.type.Trim().ToLowerInvariant());
                        }
                    }
                }
            }
        }

        /// <summary>
        /// Đánh dấu các màn giới thiệu cơ chế mới theo thứ tự từ màn 0 trở đi:
        /// màn có <c>introMechanics</c> không rỗng HOẶC là màn đầu tiên xuất hiện một cơ chế bất kỳ trên bảng.
        /// </summary>
        public static bool[] ComputeNewMechanicFlags(IReadOnlyList<LevelData> levels)
        {
            if (levels == null || levels.Count == 0)
            {
                return System.Array.Empty<bool>();
            }

            bool[] flags = new bool[levels.Count];
            HashSet<string> seen = new HashSet<string>();
            HashSet<string> current = new HashSet<string>();

            for (int i = 0; i < levels.Count; i++)
            {
                LevelData level = levels[i];
                bool hasExplicitIntro = false;
                if (level != null && level.introMechanics != null)
                {
                    for (int k = 0; k < level.introMechanics.Count; k++)
                    {
                        if (!string.IsNullOrWhiteSpace(level.introMechanics[k]))
                        {
                            hasExplicitIntro = true;
                            break;
                        }
                    }
                }

                CollectLevelMechanics(level, current);
                bool hasFirstAppearance = false;
                foreach (string mech in current)
                {
                    if (seen.Add(mech))
                    {
                        hasFirstAppearance = true;
                    }
                }

                flags[i] = hasExplicitIntro || hasFirstAppearance;
            }

            return flags;
        }
    }
}
