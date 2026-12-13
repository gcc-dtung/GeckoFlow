using System;
using System.Collections.Generic;
using System.Diagnostics;

namespace SnackyGo.Features.Gameplay
{
    /// <summary>
    /// Bộ kiểm chứng lời giải bằng mô phỏng thật (<see cref="WormSim"/>) và các bot đo độ khó
    /// (<see cref="RandomBot(LevelData, PictureData, int, int)"/>, <see cref="GreedyBot(LevelData, PictureData)"/>)
    /// chạy hoàn toàn trên model C# thuần (GDD mục 6.2, 6.3, T-024).
    /// </summary>
    public static class LevelPlaytester
    {
        private const float FixedDeltaTime = 1f / 60f;
        private const int TicksPerStep = 15; // 0.25s mô phỏng giữa các nước đi (như M1EndToEndTests).
        private const int MaxSimulatedTicks = 900 * 60; // Tối đa 900 giây mô phỏng.
        private const int MaxBotIterations = 1000;

        /// <summary>
        /// Tính điểm ưu tiên nước đi vào lỗ theo GDD mục 6.3:
        /// <c>100 + 10 × min(pixel lộ của màu, số) − số</c>.
        /// </summary>
        public static int ScoreExit(ExitMove move, PictureModel picture)
        {
            if (move == null || picture == null)
            {
                return int.MinValue;
            }

            int exposed = picture.CountExposed(move.Color);
            int useful = exposed < move.Value ? exposed : move.Value;
            return 100 + (10 * useful) - move.Value;
        }

        /// <summary>
        /// Kiểm chứng lời giải <paramref name="order"/> bằng mô phỏng đầy đủ
        /// (<see cref="BoardModel"/> + <see cref="TrayModel"/> + <see cref="WormSim"/>, dt = 1/60s):
        /// mỗi bước dùng <see cref="MoveFinder.FindExits"/> tìm đường ra của đúng con trong <paramref name="order"/>,
        /// chờ khi khay đầy mà còn tắc kè ăn được, và kiểm tra toàn bộ hậu điều kiện thắng.
        /// </summary>
        public static VerifyResult Verify(LevelData level, PictureData pictureData, IReadOnlyList<int> order)
        {
            if (level == null || pictureData == null)
            {
                return new VerifyResult(false, GameOutcome.None, 0f, 0, 0, "LevelData hoặc PictureData bị null.");
            }

            if (order == null || order.Count == 0)
            {
                return new VerifyResult(false, GameOutcome.None, 0f, 0, 0, "Danh sách thứ tự giải (order) bị rỗng.");
            }

            BoardModel board;
            PictureModel picture;
            try
            {
                board = LevelBuilder.BuildBoard(level, pictureData);
                picture = LevelBuilder.BuildPicture(pictureData);
            }
            catch (Exception ex)
            {
                return new VerifyResult(false, GameOutcome.None, 0f, 0, 0, $"Lỗi dựng model: {ex.Message}");
            }

            TrayModel tray = new TrayModel(level.traySlots);
            WormSim sim = new WormSim(picture, tray);

            int peakTray = 0;
            bool pushFailed = false;
            int phase = 0;

            void AttachBoard(BoardModel b)
            {
                b.HasTraySpace = () => tray.HasSpace;
                b.GeckoExited += info =>
                {
                    if (!tray.TryPush(info.Color, info.Value, info.GeckoId, out _))
                    {
                        pushFailed = true;
                        return;
                    }

                    int used = LevelLabUtility.CountOccupiedSlots(tray);
                    if (used > peakTray)
                    {
                        peakTray = used;
                    }
                };
            }

            AttachBoard(board);

            List<ExitMove> exits = new List<ExitMove>();
            int totalTicks = 0;
            int moves = 0;

            for (int step = 0; step < order.Count; step++)
            {
                int targetGeckoId = order[step];

                // Bảng hết tắc kè mà còn phase sau: dựng bảng phase kế (id tắc kè đếm lại từ 0).
                if (board.AllGeckosGone && phase + 1 < level.PhaseCount)
                {
                    try
                    {
                        board = LevelBuilder.BuildBoard(level.ForPhase(++phase), pictureData);
                    }
                    catch (Exception ex)
                    {
                        return new VerifyResult(false, GameOutcome.None, totalTicks * FixedDeltaTime, peakTray, moves, $"Lỗi dựng phase {phase + 1}: {ex.Message}");
                    }

                    AttachBoard(board);
                }

                if (!tray.HasSpace)
                {
                    WaitForTraySpaceOrIdle(sim, tray, ref totalTicks);
                }

                if (!tray.HasSpace)
                {
                    GameOutcome fullOutcome = GameRules.Evaluate(board, picture, tray, sim.IsBusy, sim);
                    return new VerifyResult(
                        false,
                        fullOutcome == GameOutcome.None ? GameOutcome.TrayFull : fullOutcome,
                        totalTicks * FixedDeltaTime,
                        peakTray,
                        moves,
                        $"Khay đầy trước bước {step} (gecko #{targetGeckoId}).");
                }

                MoveFinder.FindExits(board, exits, false);
                ExitMove chosen = null;
                for (int i = 0; i < exits.Count; i++)
                {
                    if (exits[i].GeckoId == targetGeckoId)
                    {
                        chosen = exits[i];
                        break;
                    }
                }

                if (chosen == null)
                {
                    GameOutcome stuckOutcome = GameRules.Evaluate(board, picture, tray, sim.IsBusy, sim);
                    return new VerifyResult(
                        false,
                        stuckOutcome,
                        totalTicks * FixedDeltaTime,
                        peakTray,
                        moves,
                        $"Không tìm thấy nước ra cho tắc kè #{targetGeckoId} ở bước {step}.");
                }

                if (!MoveFinder.Apply(board, chosen) || pushFailed)
                {
                    return new VerifyResult(
                        false,
                        GameOutcome.None,
                        totalTicks * FixedDeltaTime,
                        peakTray,
                        moves,
                        $"MoveFinder.Apply thất bại cho tắc kè #{targetGeckoId} ở bước {step}.");
                }

                moves++;

                for (int t = 0; t < TicksPerStep && totalTicks < MaxSimulatedTicks; t++)
                {
                    sim.Tick(FixedDeltaTime);
                    totalTicks++;
                }
            }

            DrainSim(sim, ref totalTicks);

            GameOutcome finalOutcome = GameRules.Evaluate(board, picture, tray, sim.IsBusy, sim);
            bool allGeckosGone = AreAllGeckosGone(board) && phase + 1 >= level.PhaseCount;
            bool won = finalOutcome == GameOutcome.Won
                && picture.PixelsLeft == 0
                && tray.IsEmpty
                && allGeckosGone;

            string reason = string.Empty;
            if (!won)
            {
                if (!allGeckosGone)
                {
                    reason = $"Sau khi chạy hết order vẫn còn tắc kè trên bảng (outcome={finalOutcome}, pixelsLeft={picture.PixelsLeft}).";
                }
                else
                {
                    reason = $"Không đạt Won sau {totalTicks * FixedDeltaTime:F2}s (outcome={finalOutcome}, pixelsLeft={picture.PixelsLeft}, trayEmpty={tray.IsEmpty}).";
                }
            }

            return new VerifyResult(won, finalOutcome, totalTicks * FixedDeltaTime, peakTray, moves, reason);
        }

        /// <summary>
        /// Chạy bot chọn ngẫu nhiên <paramref name="runs"/> ván (mặc định chế độ ăn tức thì Mode B cho tốc độ cao),
        /// tất định theo <paramref name="seed"/>.
        /// </summary>
        public static BotResult RandomBot(LevelData level, PictureData pictureData, int runs, int seed)
        {
            return RandomBot(level, pictureData, runs, seed, false);
        }

        /// <summary>
        /// Chạy bot chọn ngẫu nhiên <paramref name="runs"/> ván, chọn chế độ ăn tức thì (<c>useRealSim = false</c>)
        /// hoặc mô phỏng <see cref="WormSim"/> đầy đủ (<c>useRealSim = true</c>).
        /// </summary>
        public static BotResult RandomBot(LevelData level, PictureData pictureData, int runs, int seed, bool useRealSim)
        {
            return RunBotInternal(level, pictureData, runs, seed, false, 0f, useRealSim);
        }

        /// <summary>
        /// Chạy bot tham lam 1 ván tất định ưu tiên nước đi có điểm GDD 6.3 cao nhất
        /// (<c>100 + 10 × min(pixel lộ của màu, số) − số</c>).
        /// </summary>
        public static BotResult GreedyBot(LevelData level, PictureData pictureData)
        {
            return RunBotInternal(level, pictureData, 1, 0, true, 0f, false);
        }

        /// <summary>
        /// Chạy bot tham lam nhiều ván (có thể thêm nhiễu điểm <paramref name="noise"/> như solver của prototype).
        /// </summary>
        public static BotResult GreedyBot(
            LevelData level,
            PictureData pictureData,
            int runs,
            int seed,
            float noise = 0f,
            bool useRealSim = false)
        {
            return RunBotInternal(level, pictureData, runs, seed, true, noise, useRealSim);
        }

        private static BotResult RunBotInternal(
            LevelData level,
            PictureData pictureData,
            int runs,
            int seed,
            bool greedy,
            float noise,
            bool useRealSim)
        {
            if (level == null || pictureData == null || runs <= 0)
            {
                return new BotResult(0, 0, 0f, 0, 0f, 0f, 0, 0);
            }

            Stopwatch sw = Stopwatch.StartNew();
            Random rng = new Random(seed);
            List<ExitMove> exits = new List<ExitMove>();

            int wins = 0;
            int totalPeakTray = 0;
            int maxPeakTray = 0;
            int totalMoves = 0;
            int trayFullLosses = 0;
            int noMovesLosses = 0;

            for (int r = 0; r < runs; r++)
            {
                GameOutcome outcome = RunSingleBotGame(
                    level,
                    pictureData,
                    greedy,
                    noise,
                    useRealSim,
                    rng,
                    exits,
                    out int peakTray,
                    out int moves);

                if (outcome == GameOutcome.Won)
                {
                    wins++;
                }
                else if (outcome == GameOutcome.TrayFull)
                {
                    trayFullLosses++;
                }
                else if (outcome == GameOutcome.NoMoves)
                {
                    noMovesLosses++;
                }

                totalPeakTray += peakTray;
                if (peakTray > maxPeakTray)
                {
                    maxPeakTray = peakTray;
                }

                totalMoves += moves;
            }

            sw.Stop();
            float avgPeakTray = (float)totalPeakTray / runs;
            float avgMoves = (float)totalMoves / runs;
            float elapsedMs = (float)sw.Elapsed.TotalMilliseconds;

            return new BotResult(
                runs,
                wins,
                avgPeakTray,
                maxPeakTray,
                avgMoves,
                elapsedMs,
                trayFullLosses,
                noMovesLosses);
        }

        private static GameOutcome RunSingleBotGame(
            LevelData level,
            PictureData pictureData,
            bool greedy,
            float noise,
            bool useRealSim,
            Random rng,
            List<ExitMove> exits,
            out int peakTray,
            out int moves)
        {
            peakTray = 0;
            moves = 0;

            BoardModel board;
            PictureModel picture;
            try
            {
                board = LevelBuilder.BuildBoard(level, pictureData);
                picture = LevelBuilder.BuildPicture(pictureData);
            }
            catch
            {
                return GameOutcome.NoMoves;
            }

            TrayModel tray = new TrayModel(level.traySlots);
            int localPeak = 0;
            int phase = 0;

            void AttachBoard(BoardModel b)
            {
                b.HasTraySpace = () => tray.HasSpace;
                b.GeckoExited += info =>
                {
                    if (tray.TryPush(info.Color, info.Value, info.GeckoId, out _))
                    {
                        int used = LevelLabUtility.CountOccupiedSlots(tray);
                        if (used > localPeak)
                        {
                            localPeak = used;
                        }
                    }
                };
            }

            // Bảng hết tắc kè mà còn phase sau: chuyển sang bảng phase kế; false nếu dựng lỗi.
            bool AdvancePhase()
            {
                if (!board.AllGeckosGone || phase + 1 >= level.PhaseCount)
                {
                    return true;
                }

                try
                {
                    board = LevelBuilder.BuildBoard(level.ForPhase(++phase), pictureData);
                }
                catch
                {
                    return false;
                }

                AttachBoard(board);
                return true;
            }

            AttachBoard(board);

            if (useRealSim)
            {
                WormSim sim = new WormSim(picture, tray);
                int totalTicks = 0;
                GameOutcome finalOutcome = GameOutcome.None;

                for (int iter = 0; iter < MaxBotIterations && totalTicks < MaxSimulatedTicks; iter++)
                {
                    if (!AdvancePhase())
                    {
                        finalOutcome = GameOutcome.NoMoves;
                        break;
                    }

                    GameOutcome outcome = GameRules.Evaluate(board, picture, tray, sim.IsBusy, sim);
                    if (outcome != GameOutcome.None)
                    {
                        finalOutcome = outcome;
                        break;
                    }

                    int exitCount = MoveFinder.FindExits(board, exits, false);
                    if (exitCount > 0)
                    {
                        ExitMove chosen = ChooseMove(exits, picture, greedy, noise, rng);
                        if (!MoveFinder.Apply(board, chosen))
                        {
                            finalOutcome = GameOutcome.NoMoves;
                            break;
                        }

                        moves++;
                        for (int t = 0; t < TicksPerStep && totalTicks < MaxSimulatedTicks; t++)
                        {
                            sim.Tick(FixedDeltaTime);
                            totalTicks++;
                        }
                    }
                    else
                    {
                        WaitForTraySpaceOrIdle(sim, tray, ref totalTicks);
                        if (!sim.IsBusy && MoveFinder.FindExits(board, exits, false) == 0)
                        {
                            DrainSim(sim, ref totalTicks);
                            finalOutcome = GameRules.Evaluate(board, picture, tray, sim.IsBusy, sim);
                            if (finalOutcome != GameOutcome.None)
                            {
                                break;
                            }
                        }
                    }
                }

                if (finalOutcome == GameOutcome.None)
                {
                    DrainSim(sim, ref totalTicks);
                    finalOutcome = GameRules.Evaluate(board, picture, tray, sim.IsBusy, sim);
                }

                peakTray = localPeak;
                return finalOutcome;
            }
            else
            {
                GameOutcome finalOutcome = GameOutcome.None;

                for (int iter = 0; iter < MaxBotIterations; iter++)
                {
                    if (!AdvancePhase())
                    {
                        finalOutcome = GameOutcome.NoMoves;
                        break;
                    }

                    TrayResolver.ResolveInstant(picture, tray);

                    GameOutcome outcome = GameRules.Evaluate(board, picture, tray, false);
                    if (outcome != GameOutcome.None)
                    {
                        finalOutcome = outcome;
                        break;
                    }

                    int exitCount = MoveFinder.FindExits(board, exits, false);
                    if (exitCount > 0)
                    {
                        ExitMove chosen = ChooseMove(exits, picture, greedy, noise, rng);
                        if (!MoveFinder.Apply(board, chosen))
                        {
                            finalOutcome = GameOutcome.NoMoves;
                            break;
                        }

                        moves++;
                        TrayResolver.ResolveInstant(picture, tray);
                    }
                    else
                    {
                        int eaten = TrayResolver.ResolveInstant(picture, tray);
                        if (eaten == 0)
                        {
                            finalOutcome = GameRules.Evaluate(board, picture, tray, false);
                            break;
                        }
                    }
                }

                if (finalOutcome == GameOutcome.None)
                {
                    finalOutcome = GameRules.Evaluate(board, picture, tray, false);
                }

                peakTray = localPeak;
                return finalOutcome;
            }
        }

        private static ExitMove ChooseMove(
            List<ExitMove> exits,
            PictureModel picture,
            bool greedy,
            float noise,
            Random rng)
        {
            if (!greedy)
            {
                return exits[rng.Next(exits.Count)];
            }

            ExitMove best = exits[0];
            double bestScore = ScoreExit(best, picture) + (noise > 0f ? rng.NextDouble() * noise : 0.0);

            for (int i = 1; i < exits.Count; i++)
            {
                ExitMove candidate = exits[i];
                double score = ScoreExit(candidate, picture) + (noise > 0f ? rng.NextDouble() * noise : 0.0);
                if (score > bestScore || (score == bestScore && candidate.GeckoId < best.GeckoId))
                {
                    best = candidate;
                    bestScore = score;
                }
            }

            return best;
        }

        private static void WaitForTraySpaceOrIdle(WormSim sim, TrayModel tray, ref int totalTicks)
        {
            while (!tray.HasSpace && totalTicks < MaxSimulatedTicks)
            {
                if (!sim.IsBusy)
                {
                    bool woke = false;
                    for (int t = 0; t < TicksPerStep && totalTicks < MaxSimulatedTicks; t++)
                    {
                        sim.Tick(FixedDeltaTime);
                        totalTicks++;
                        if (tray.HasSpace)
                        {
                            return;
                        }

                        if (sim.IsBusy)
                        {
                            woke = true;
                            break;
                        }
                    }

                    if (!woke)
                    {
                        return;
                    }
                }

                while (sim.IsBusy && !tray.HasSpace && totalTicks < MaxSimulatedTicks)
                {
                    sim.Tick(FixedDeltaTime);
                    totalTicks++;
                }
            }
        }

        private static void DrainSim(WormSim sim, ref int totalTicks)
        {
            while (totalTicks < MaxSimulatedTicks)
            {
                if (!sim.IsBusy)
                {
                    bool woke = false;
                    for (int t = 0; t < TicksPerStep && totalTicks < MaxSimulatedTicks; t++)
                    {
                        sim.Tick(FixedDeltaTime);
                        totalTicks++;
                        if (sim.IsBusy)
                        {
                            woke = true;
                            break;
                        }
                    }

                    if (!woke)
                    {
                        return;
                    }
                }

                while (sim.IsBusy && totalTicks < MaxSimulatedTicks)
                {
                    sim.Tick(FixedDeltaTime);
                    totalTicks++;
                }
            }
        }

        private static bool AreAllGeckosGone(BoardModel board)
        {
            IReadOnlyList<Gecko> geckos = board.Geckos;
            for (int i = 0; i < geckos.Count; i++)
            {
                if (!geckos[i].IsGone)
                {
                    return false;
                }
            }

            return true;
        }
    }
}
