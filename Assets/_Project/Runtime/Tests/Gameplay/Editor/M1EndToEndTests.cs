using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using NUnit.Framework;
using UnityEngine;

namespace SnackyGo.Features.Gameplay.Tests
{
    /// <summary>
    /// EditMode: kiểm thử đầu-cuối (M1) cho toàn bộ vòng lặp logic Giai đoạn 1
    /// (đọc JSON, kiểm tra bất biến/cấu trúc, dựng model, tìm đường vào lỗ, mô phỏng ăn pixel và đánh giá thắng/thua).
    /// Chạy: Window → General → Test Runner → EditMode (lọc assembly SnackyGo.Tests).
    /// </summary>
    public class M1EndToEndTests
    {
        private const string Sample01LevelPath = "_Project/Data/Levels/sample_01.json";
        private const string Sample02LevelPath = "_Project/Data/Levels/sample_02.json";
        private const string Picture01Path = "_Project/Data/Pictures/placeholder_1_21x14.json";
        private const string Picture02Path = "_Project/Data/Pictures/placeholder_2_21x14.json";

        private const int MaxIterations = 2000;
        private const float FixedDeltaTime = 1f / 60f;
        private const int TicksPerStep = 15; // 15 * (1 / 60) = 0.25 giây mô phỏng.
        private const int MaxSimulatedTicks = 900 * 60; // Tối đa 900 giây mô phỏng.

        private enum PlaythroughMode
        {
            /// <summary>Chế độ A: chạy mô phỏng thật bằng <see cref="WormSim"/> theo từng bước dt = 1/60s.</summary>
            RealSim,

            /// <summary>Chế độ B: ăn pixel tức thời kiểu solver bằng <see cref="TrayResolver.ResolveInstant"/>.</summary>
            Instant,
        }

        [Test]
        public void Sample01_RealSim_Wins()
        {
            Playthrough(Sample01LevelPath, Picture01Path, PlaythroughMode.RealSim);
        }

        [Test]
        public void Sample02_RealSim_Wins()
        {
            Playthrough(Sample02LevelPath, Picture02Path, PlaythroughMode.RealSim);
        }

        [Test]
        public void Sample01_Instant_Wins()
        {
            Playthrough(Sample01LevelPath, Picture01Path, PlaythroughMode.Instant);
        }

        [Test]
        public void Sample02_Instant_Wins()
        {
            Playthrough(Sample02LevelPath, Picture02Path, PlaythroughMode.Instant);
        }

        [Test]
        public void WormSim_ShownKhongAmVaKhongVuotValue()
        {
            AssertShownBoundsDuringRealSim(Sample01LevelPath, Picture01Path);
            AssertShownBoundsDuringRealSim(Sample02LevelPath, Picture02Path);
        }

        /// <summary>
        /// Chạy một lượt chơi tự động từ đầu tới cuối bằng chế độ mô phỏng thật hoặc ăn tức thời,
        /// đồng thời kiểm tra hợp lệ dữ liệu và toàn bộ hậu điều kiện khi thắng.
        /// </summary>
        private static void Playthrough(
            string levelRelativePath,
            string pictureRelativePath,
            PlaythroughMode mode,
            Action<TrayModel> onTrayCreated = null)
        {
            string levelPath = Path.Combine(Application.dataPath, levelRelativePath);
            string picturePath = Path.Combine(Application.dataPath, pictureRelativePath);

            Assert.IsTrue(File.Exists(levelPath), $"Không tìm thấy file màn chơi: {levelPath}");
            Assert.IsTrue(File.Exists(picturePath), $"Không tìm thấy file tranh: {picturePath}");

            LevelData level = LevelData.FromJson(File.ReadAllText(levelPath));
            PictureData pictureData = PictureData.FromJson(File.ReadAllText(picturePath));

            Assert.AreEqual(
                pictureData.id,
                level.pictureId,
                $"Màn '{level.id}' tham chiếu pictureId='{level.pictureId}' không khớp với tranh '{pictureData.id}'.");

            List<string> validationErrors = new List<string>();
            bool structureValid = LevelValidator.CheckStructure(level, pictureData, validationErrors);
            Assert.IsTrue(
                structureValid,
                $"LevelValidator.CheckStructure thất bại cho '{level.id}':\n{string.Join("\n", validationErrors)}");

            validationErrors.Clear();
            bool colorInvariantValid = LevelValidator.CheckColorInvariant(level, pictureData, validationErrors);
            Assert.IsTrue(
                colorInvariantValid,
                $"LevelValidator.CheckColorInvariant thất bại cho '{level.id}':\n{string.Join("\n", validationErrors)}");

            BoardModel board = LevelBuilder.BuildBoard(level, pictureData);
            PictureModel picture = LevelBuilder.BuildPicture(pictureData);
            TrayModel tray = new TrayModel(level.traySlots);

            onTrayCreated?.Invoke(tray);

            board.HasTraySpace = () => tray.HasSpace;
            board.GeckoExited += info =>
            {
                Assert.IsTrue(
                    tray.TryPush(info.Color, info.Value, info.GeckoId, out _),
                    $"Không thể đưa tắc kè #{info.GeckoId} (màu {info.Color}, số {info.Value}) lên khay ở màn '{level.id}'.");
            };

            List<ExitMove> exits = new List<ExitMove>();
            GameOutcome finalOutcome = GameOutcome.None;

            if (mode == PlaythroughMode.RealSim)
            {
                WormSim sim = new WormSim(picture, tray);
                int totalTicks = 0;

                for (int iteration = 0; iteration < MaxIterations && totalTicks < MaxSimulatedTicks; iteration++)
                {
                    GameOutcome outcome = GameRules.Evaluate(board, picture, tray, sim.IsBusy, sim);
                    if (outcome == GameOutcome.Won)
                    {
                        finalOutcome = outcome;
                        break;
                    }

                    if (outcome == GameOutcome.TrayFull || outcome == GameOutcome.NoMoves)
                    {
                        Assert.Fail(BuildStateDump(
                            $"Màn '{level.id}' (Mode A) kết thúc thua ({outcome}) ở vòng {iteration}, t={totalTicks * FixedDeltaTime:F2}s.",
                            board,
                            picture,
                            pictureData,
                            tray));
                    }

                    int exitCount = MoveFinder.FindExits(board, exits, false);
                    if (exitCount > 0)
                    {
                        ExitMove bestMove = PickBestExit(exits, picture);
                        Assert.IsTrue(
                            MoveFinder.Apply(board, bestMove),
                            $"MoveFinder.Apply thất bại cho tắc kè #{bestMove.GeckoId} ở vòng {iteration} (màn '{level.id}', Mode A).");

                        for (int t = 0; t < TicksPerStep && totalTicks < MaxSimulatedTicks; t++)
                        {
                            sim.Tick(FixedDeltaTime);
                            totalTicks++;
                        }
                    }
                    else
                    {
                        // Khi không có nước ra mà mô phỏng tạm nhàn rỗi (ví dụ worm vừa về khay đang chờ DoorRetry),
                        // tiến thêm tối đa 0.25s để đánh thức worm còn pixel lộ rồi mới chờ chạy xong hẳn.
                        if (!sim.IsBusy)
                        {
                            for (int t = 0; t < TicksPerStep && totalTicks < MaxSimulatedTicks; t++)
                            {
                                sim.Tick(FixedDeltaTime);
                                totalTicks++;
                                if (sim.IsBusy)
                                {
                                    break;
                                }
                            }
                        }

                        while (sim.IsBusy && totalTicks < MaxSimulatedTicks)
                        {
                            sim.Tick(FixedDeltaTime);
                            totalTicks++;
                        }
                    }
                }

                if (finalOutcome == GameOutcome.None)
                {
                    finalOutcome = GameRules.Evaluate(board, picture, tray, sim.IsBusy, sim);
                }

                Assert.AreEqual(
                    GameOutcome.Won,
                    finalOutcome,
                    BuildStateDump(
                        $"Màn '{level.id}' (Mode A) không đạt Won sau t={totalTicks * FixedDeltaTime:F2}s (outcome={finalOutcome}, simBusy={sim.IsBusy}).",
                        board,
                        picture,
                        pictureData,
                        tray));
            }
            else
            {
                for (int iteration = 0; iteration < MaxIterations; iteration++)
                {
                    GameOutcome outcome = GameRules.Evaluate(board, picture, tray, false);
                    if (outcome == GameOutcome.Won)
                    {
                        finalOutcome = outcome;
                        break;
                    }

                    if (outcome == GameOutcome.TrayFull || outcome == GameOutcome.NoMoves)
                    {
                        Assert.Fail(BuildStateDump(
                            $"Màn '{level.id}' (Mode B) kết thúc thua ({outcome}) ở vòng {iteration}.",
                            board,
                            picture,
                            pictureData,
                            tray));
                    }

                    int exitCount = MoveFinder.FindExits(board, exits, false);
                    if (exitCount > 0)
                    {
                        ExitMove bestMove = PickBestExit(exits, picture);
                        Assert.IsTrue(
                            MoveFinder.Apply(board, bestMove),
                            $"MoveFinder.Apply thất bại cho tắc kè #{bestMove.GeckoId} ở vòng {iteration} (màn '{level.id}', Mode B).");

                        TrayResolver.ResolveInstant(picture, tray);
                    }
                    else
                    {
                        int eaten = TrayResolver.ResolveInstant(picture, tray);
                        if (eaten == 0)
                        {
                            Assert.Fail(BuildStateDump(
                                $"Màn '{level.id}' (Mode B) bị đứng ở vòng {iteration}: không có nước ra và khay không ăn thêm được pixel nào.",
                                board,
                                picture,
                                pictureData,
                                tray));
                        }
                    }
                }

                if (finalOutcome == GameOutcome.None)
                {
                    finalOutcome = GameRules.Evaluate(board, picture, tray, false);
                }

                Assert.AreEqual(
                    GameOutcome.Won,
                    finalOutcome,
                    BuildStateDump(
                        $"Màn '{level.id}' (Mode B) không đạt Won (outcome={finalOutcome}).",
                        board,
                        picture,
                        pictureData,
                        tray));
            }

            Assert.AreEqual(0, picture.PixelsLeft, $"Tranh của màn '{level.id}' vẫn còn {picture.PixelsLeft} pixel chưa ăn.");
            Assert.IsTrue(tray.IsEmpty, $"Khay của màn '{level.id}' phải trống sau khi thắng.");

            IReadOnlyList<Gecko> geckos = board.Geckos;
            for (int i = 0; i < geckos.Count; i++)
            {
                Assert.IsTrue(
                    geckos[i].IsGone,
                    $"Tắc kè #{geckos[i].Id} ở màn '{level.id}' chưa rời khỏi bảng sau khi thắng.");
            }
        }

        private static void AssertShownBoundsDuringRealSim(string levelRelativePath, string pictureRelativePath)
        {
            int changeEvents = 0;

            Playthrough(
                levelRelativePath,
                pictureRelativePath,
                PlaythroughMode.RealSim,
                tray =>
                {
                    tray.SlotChanged += slotIndex =>
                    {
                        changeEvents++;
                        TraySlot slot = tray.Slots[slotIndex];

                        Assert.GreaterOrEqual(
                            slot.Shown,
                            0,
                            $"Ô khay #{slotIndex} (gecko #{slot.GeckoId}) có Shown={slot.Shown} < 0 ở '{levelRelativePath}'.");
                        Assert.LessOrEqual(
                            slot.Shown,
                            slot.Value,
                            $"Ô khay #{slotIndex} (gecko #{slot.GeckoId}) có Shown={slot.Shown} > Value={slot.Value} ở '{levelRelativePath}'.");
                    };
                });

            Assert.Greater(
                changeEvents,
                0,
                $"Sự kiện TrayModel.SlotChanged phải được phát trong lượt mô phỏng '{levelRelativePath}'.");
        }

        /// <summary>
        /// Chọn nước đi vào lỗ tốt nhất theo công thức điểm GDD 6.3:
        /// <c>100 + 10 * min(picture.CountExposed(color), value) - value</c>; bằng điểm chọn <see cref="ExitMove.GeckoId"/> nhỏ hơn.
        /// </summary>
        private static ExitMove PickBestExit(List<ExitMove> exits, PictureModel picture)
        {
            ExitMove best = exits[0];
            int bestScore = ScoreExit(best, picture);

            for (int i = 1; i < exits.Count; i++)
            {
                ExitMove candidate = exits[i];
                int score = ScoreExit(candidate, picture);
                if (score > bestScore || (score == bestScore && candidate.GeckoId < best.GeckoId))
                {
                    best = candidate;
                    bestScore = score;
                }
            }

            return best;
        }

        private static int ScoreExit(ExitMove move, PictureModel picture)
        {
            int exposed = picture.CountExposed(move.Color);
            int useful = exposed < move.Value ? exposed : move.Value;
            return 100 + (10 * useful) - move.Value;
        }

        private static string BuildStateDump(
            string header,
            BoardModel board,
            PictureModel picture,
            PictureData pictureData,
            TrayModel tray)
        {
            StringBuilder sb = new StringBuilder();
            sb.AppendLine(header);

            // Thống kê số pixel còn lại và đang lộ theo từng màu.
            int paletteCount = pictureData.palette != null ? pictureData.palette.Count : 0;
            int[] leftByColor = new int[paletteCount];
            for (int r = 0; r < picture.Height; r++)
            {
                for (int c = 0; c < picture.Width; c++)
                {
                    int color = picture.ColorAt(r, c);
                    if (color >= 0 && color < paletteCount)
                    {
                        leftByColor[color]++;
                    }
                }
            }

            sb.Append("PixelsLeft=").Append(picture.PixelsLeft).Append(" [");
            for (int i = 0; i < paletteCount; i++)
            {
                if (i > 0)
                {
                    sb.Append(", ");
                }

                string key = ColorKeyOf(pictureData, i);
                sb.Append(key)
                    .Append('=')
                    .Append(leftByColor[i])
                    .Append("(lo:")
                    .Append(picture.CountExposed(i))
                    .Append(')');
            }

            sb.AppendLine("]");

            // Trạng thái các ô trên khay.
            sb.Append("Tray (unlocked ").Append(tray.UnlockedCount).Append('/').Append(tray.Slots.Count).AppendLine("):");
            for (int i = 0; i < tray.Slots.Count; i++)
            {
                TraySlot slot = tray.Slots[i];
                sb.Append("  [").Append(i).Append("] ");
                if (i >= tray.UnlockedCount)
                {
                    sb.AppendLine("LOCKED");
                }
                else if (!slot.IsOccupied)
                {
                    sb.AppendLine("EMPTY");
                }
                else
                {
                    sb.Append("color=").Append(ColorKeyOf(pictureData, slot.Color))
                        .Append(" gecko=#").Append(slot.GeckoId)
                        .Append(" val=").Append(slot.Value)
                        .Append(" rem=").Append(slot.Remaining)
                        .Append(" shown=").Append(slot.Shown)
                        .AppendLine();
                }
            }

            // Danh sách tắc kè còn trên bảng.
            sb.AppendLine("Remaining Geckos:");
            bool anyRemaining = false;
            for (int i = 0; i < board.Geckos.Count; i++)
            {
                Gecko gecko = board.Geckos[i];
                if (gecko.IsGone)
                {
                    continue;
                }

                anyRemaining = true;
                sb.Append("  gecko=#").Append(gecko.Id)
                    .Append(" cells=").Append(gecko.Cells.Count)
                    .Append(" totalVal=").Append(gecko.TotalValue)
                    .Append(" segs=[");
                for (int s = 0; s < gecko.Segments.Count; s++)
                {
                    if (s > 0)
                    {
                        sb.Append(", ");
                    }

                    GeckoSegment seg = gecko.Segments[s];
                    sb.Append(ColorKeyOf(pictureData, seg.Color))
                        .Append(':')
                        .Append(seg.Value)
                        .Append("(len=")
                        .Append(seg.Length)
                        .Append(')');
                }

                sb.AppendLine("]");
            }

            if (!anyRemaining)
            {
                sb.AppendLine("  (none)");
            }

            return sb.ToString();
        }

        private static string ColorKeyOf(PictureData pictureData, int colorIndex)
        {
            if (pictureData != null
                && pictureData.palette != null
                && colorIndex >= 0
                && colorIndex < pictureData.palette.Count
                && pictureData.palette[colorIndex] != null
                && !string.IsNullOrEmpty(pictureData.palette[colorIndex].key))
            {
                return pictureData.palette[colorIndex].key;
            }

            return colorIndex.ToString();
        }
    }
}
