using System;
using System.Collections.Generic;

namespace SnackyGo.Features.Gameplay
{
    /// <summary>
    /// Luật thuần C# cho 3 booster (GDD mục 7.1): màn mở khóa, giá coin khi hết lượt, quà mở khóa
    /// và hàm tìm lỗ đích gần nhất cho booster Chui lỗ.
    /// </summary>
    public static class BoosterRules
    {
        /// <summary>Tổng số loại booster trên dải booster.</summary>
        public const int Count = 3;

        /// <summary>Số lượt tặng miễn phí trong lần đầu mở khóa mỗi booster.</summary>
        public const int UnlockGift = 2;

        private const int PullUnlockLevel = 0;       // Màn 1 (0-based)
        private const int ClearColorUnlockLevel = 6; // Màn 7 (0-based)
        private const int TraySlotUnlockLevel = 8;     // Màn 9 (0-based)

        private const int PullCoinPrice = 100;
        private const int ClearColorCoinPrice = 200;
        private const int TraySlotCoinPrice = 120;

        /// <summary>Chỉ số màn chơi (0-based) bắt đầu mở khóa booster <paramref name="type"/>.</summary>
        public static int UnlockLevelIndex(BoosterType type)
        {
            switch (type)
            {
                case BoosterType.Pull:
                    return PullUnlockLevel;
                case BoosterType.ClearColor:
                    return ClearColorUnlockLevel;
                case BoosterType.TraySlot:
                    return TraySlotUnlockLevel;
                default:
                    return int.MaxValue;
            }
        }

        /// <summary>Giá coin để mua 1 lượt dùng booster <paramref name="type"/> khi số lượt dự trữ bằng 0.</summary>
        public static int CoinPrice(BoosterType type)
        {
            switch (type)
            {
                case BoosterType.Pull:
                    return PullCoinPrice;
                case BoosterType.ClearColor:
                    return ClearColorCoinPrice;
                case BoosterType.TraySlot:
                    return TraySlotCoinPrice;
                default:
                    return 0;
            }
        }

        /// <summary>Kiểm tra booster <paramref name="type"/> đã mở khóa ở màn <paramref name="currentLevelIndex"/> (0-based) hay chưa.</summary>
        public static bool IsUnlocked(BoosterType type, int currentLevelIndex)
        {
            return currentLevelIndex >= UnlockLevelIndex(type);
        }

        /// <summary>
        /// Kiểm tra <paramref name="gecko"/> có phải tắc kè một màu hay không: mọi đoạn đều cùng 1 màu thật
        /// và không còn lớp lồng bên trong (<see cref="NestedMechanic"/>).
        /// </summary>
        public static bool IsSingleColorGecko(BoardModel board, Gecko gecko, out int color)
        {
            color = -1;
            if (gecko == null || gecko.IsGone || gecko.Segments.Count == 0)
            {
                return false;
            }

            if (board != null && board.TryGetMechanic(out NestedMechanic nested) && nested.HasInner(gecko.Id))
            {
                return false;
            }

            int firstColor = gecko.Segments[0].Color;
            for (int i = 1; i < gecko.Segments.Count; i++)
            {
                if (gecko.Segments[i].Color != firstColor)
                {
                    return false;
                }
            }

            color = firstColor;
            return true;
        }

        /// <summary>
        /// Tìm đầu mút và lỗ cùng màu đang mở gần nhất (theo khoảng cách Manhattan tới ô đầu mút, ưu tiên đầu khi hòa)
        /// cho booster Chui lỗ, bỏ qua đường đi và vật cản trên đường (không xét khay đầy).
        /// Trả về <c>false</c> kèm <paramref name="reason"/> nếu tắc kè bị giữ lại hoặc không có lỗ phù hợp.
        /// </summary>
        public static bool TryFindPullTarget(
            BoardModel board,
            Gecko gecko,
            out GeckoEnd end,
            out int holeId,
            out StepBlock reason)
        {
            end = GeckoEnd.Head;
            holeId = -1;
            reason = StepBlock.None;

            if (board == null || gecko == null || gecko.IsGone || gecko.Cells.Count == 0 || gecko.Segments.Count == 0)
            {
                reason = StepBlock.GeckoCannotMove;
                return false;
            }

            StepBlock moveBlock = board.GetMoveBlock(gecko);
            if (moveBlock != StepBlock.None)
            {
                reason = moveBlock;
                return false;
            }

            bool anyEndCanExit = false;
            StepBlock firstExitBlock = StepBlock.None;
            StepBlock blockedHoleReason = StepBlock.None;

            bool found = false;
            int bestDist = int.MaxValue;
            GeckoEnd bestEnd = GeckoEnd.Head;
            int bestHoleId = -1;

            IReadOnlyList<Hole> holes = board.Holes;
            int endCount = gecko.Cells.Count > 1 ? 2 : 1;

            // Duyệt Head trước, Tail sau; chỉ thay thế khi khoảng cách nhỏ hơn hẳn để ưu tiên đầu khi hòa.
            for (int e = 0; e < endCount; e++)
            {
                GeckoEnd candidateEnd = e == 0 ? GeckoEnd.Head : GeckoEnd.Tail;
                StepBlock exitBlock = board.GetExitBlock(gecko, candidateEnd);
                if (exitBlock != StepBlock.None)
                {
                    if (firstExitBlock == StepBlock.None)
                    {
                        firstExitBlock = exitBlock;
                    }

                    continue;
                }

                anyEndCanExit = true;
                int endColor = gecko.EndColor(candidateEnd);
                Cell endCell = gecko.EndCell(candidateEnd);

                for (int i = 0; i < holes.Count; i++)
                {
                    Hole hole = holes[i];
                    if (hole == null || hole.IsGone || hole.CurrentColor != endColor)
                    {
                        continue;
                    }

                    StepBlock holeBlock = board.GetHoleBlock(hole);
                    if (holeBlock != StepBlock.None)
                    {
                        if (blockedHoleReason == StepBlock.None || holeBlock == StepBlock.HoleFrozen)
                        {
                            blockedHoleReason = holeBlock;
                        }

                        continue;
                    }

                    int dist = Math.Abs(hole.Cell.R - endCell.R) + Math.Abs(hole.Cell.C - endCell.C);
                    if (!found || dist < bestDist)
                    {
                        found = true;
                        bestDist = dist;
                        bestEnd = candidateEnd;
                        bestHoleId = hole.Id;
                    }
                }
            }

            if (found)
            {
                end = bestEnd;
                holeId = bestHoleId;
                reason = StepBlock.None;
                return true;
            }

            if (!anyEndCanExit)
            {
                reason = firstExitBlock != StepBlock.None ? firstExitBlock : StepBlock.GeckoCannotExit;
                return false;
            }

            reason = blockedHoleReason != StepBlock.None ? blockedHoleReason : StepBlock.HoleClosed;
            return false;
        }

        /// <summary>
        /// Sắp xếp danh sách ô <paramref name="cells"/> tăng dần theo khoảng cách Euclid tới <paramref name="origin"/>
        /// (gần trước; hòa thì ưu tiên hàng nhỏ rồi cột nhỏ để kết quả tất định).
        /// </summary>
        public static void SortByDistance(List<Cell> cells, Cell origin)
        {
            if (cells == null || cells.Count <= 1)
            {
                return;
            }

            cells.Sort((a, b) =>
            {
                int distA = DistanceSquared(a, origin);
                int distB = DistanceSquared(b, origin);
                int cmp = distA.CompareTo(distB);
                if (cmp != 0)
                {
                    return cmp;
                }

                cmp = a.R.CompareTo(b.R);
                return cmp != 0 ? cmp : a.C.CompareTo(b.C);
            });
        }

        /// <summary>Bình phương khoảng cách Euclid giữa hai ô lưới.</summary>
        public static int DistanceSquared(Cell a, Cell b)
        {
            int dr = a.R - b.R;
            int dc = a.C - b.C;
            return (dr * dr) + (dc * dc);
        }
    }
}
