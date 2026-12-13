using System;
using System.Collections.Generic;

namespace SnackyGo.Features.Gameplay
{
    /// <summary>
    /// Bộ sinh bản nháp màn chơi thuần C# theo thuật toán "chơi ngược" (T-024):
    /// chia màu theo tỉ lệ lớp ngoài / lõi đảm bảo bất biến màu, đặt tường không cô lập vùng,
    /// đặt lỗ có hàng đợi màu và cho tắc kè đi bộ ngược từ lỗ để đảm bảo tồn tại lời giải <c>solutionOrder</c>.
    /// </summary>
    public static class LevelDraftGenerator
    {
        private const int MinBoardSize = 1;
        private const int MaxBoardSize = 9;
        private const int WalkSubAttempts = 40;

        private sealed class ColorStats
        {
            public int PaletteIndex;
            public string Key;
            public int PixelCount;
            public float BottomShare;
            public float EdgeShare;
            public int ExposeDepth;
            public bool IsOuter;
        }

        private sealed class GeckoSpec
        {
            public int PaletteIndex;
            public string ColorKey;
            public int Value;
            public int Len;
            public bool IsOuter;
            public int ExposeDepth;
        }

        private sealed class PlacedGecko
        {
            public GeckoSpec Spec;
            public List<Cell> Cells;
            public List<Cell> ExitPath;
            public int HoleIndex;
        }

        /// <summary>
        /// Sinh một bản nháp <see cref="LevelData"/> tất định theo <see cref="DraftParams.seed"/>,
        /// xuất kèm thứ tự giải <paramref name="order"/> (chỉ số tắc kè từ con ra đầu tiên tới con ra cuối cùng).
        /// Trả về <c>null</c> kèm mô tả trong <paramref name="error"/> nếu không sinh được trong <see cref="DraftParams.maxAttempts"/>.
        /// </summary>
        public static LevelData Generate(DraftParams p, out List<int> order, out string error)
        {
            order = new List<int>();
            error = string.Empty;

            if (!ValidateParams(p, out PictureData picture, out List<ColorStats> colors, out int totalPixels, out error))
            {
                return null;
            }

            int rows = p.rows;
            int cols = p.cols;
            int boardCells = rows * cols;
            int minRequiredCells = colors.Count + (p.geckoCount * p.minLen);
            if (minRequiredCells > boardCells)
            {
                error = $"Bảng {rows}×{cols} ({boardCells} ô) không đủ chỗ tối thiểu {minRequiredCells} ô " +
                        $"cho {colors.Count} lỗ và {p.geckoCount} tắc kè dài >= {p.minLen}.";
                return null;
            }

            float outerScale = p.outerScale > 0f ? p.outerScale : 2f;
            float innerScale = p.innerScale > 0f ? p.innerScale : 0.7f;
            float innerHoleRatio = p.innerHoleRatio < 0f ? 0f : (p.innerHoleRatio > 1f ? 1f : p.innerHoleRatio);
            int maxAttempts = p.maxAttempts > 0 ? p.maxAttempts : 100;
            string pictureId = !string.IsNullOrEmpty(p.pictureId) ? p.pictureId : (picture.id ?? string.Empty);
            string levelId = !string.IsNullOrEmpty(p.levelId) ? p.levelId : $"draft_{pictureId}_s{p.seed}";

            Random rng = new Random(p.seed);
            string lastFail = "Không tìm được cách xếp bảng thỏa mãn trong số lần thử cho phép.";

            // Bộ đệm tái dùng trong vòng lặp thử để hạn chế cấp phát.
            bool[] walls = new bool[boardCells];
            int[] holeAt = new int[boardCells];
            int[] occ = new int[boardCells];
            bool[] visitedConn = new bool[boardCells];
            int[] bfsQueue = new int[boardCells];
            bool[] inTrail = new bool[boardCells];
            List<string> validationErrors = new List<string>();
            List<Cell> neighborBuf = new List<Cell>(4);

            for (int attempt = 0; attempt < maxAttempts; attempt++)
            {
                // 1. Chia màu và giá trị pixel cho từng tắc kè.
                List<GeckoSpec> specs = BuildColorSpecs(
                    colors,
                    totalPixels,
                    p.geckoCount,
                    p.minLen,
                    p.maxLen,
                    outerScale,
                    innerScale,
                    rng);

                // Thu gọn tổng độ dài thân nếu vượt sức chứa bảng sau khi chừa chỗ cho lỗ và tường.
                int desiredHoles = ChooseHoleCount(p.holeCount, colors.Count, specs.Count, boardCells, p.minLen, p.wallCount, rng);
                int maxBodyBudget = boardCells - desiredHoles - Math.Min(p.wallCount, Math.Max(0, boardCells - desiredHoles - specs.Count * p.minLen));
                FitSpecLengths(specs, p.minLen, maxBodyBudget, rng);

                // Lập thứ tự ra an toàn theo tranh + khay trước khi đặt lên bảng.
                if (!PlanTraySafeExitOrder(picture, p.traySlots, specs, rng, out List<GeckoSpec> exitSpecs))
                {
                    lastFail = "Không lập được thứ tự màu an toàn với số ô khay hiện tại.";
                    continue;
                }

                // Thứ tự tạo ngược lại với thứ tự ra: tạo trước = ra sau, tạo sau = ra trước.
                int n = exitSpecs.Count;
                List<GeckoSpec> createSpecs = new List<GeckoSpec>(n);
                for (int i = n - 1; i >= 0; i--)
                {
                    createSpecs.Add(exitSpecs[i]);
                }

                // 2. Đặt tường ngẫu nhiên (không cô lập vùng).
                Array.Clear(walls, 0, boardCells);
                for (int i = 0; i < boardCells; i++)
                {
                    holeAt[i] = -1;
                    occ[i] = -1;
                }

                int sumLen = 0;
                for (int i = 0; i < n; i++)
                {
                    sumLen += createSpecs[i].Len;
                }

                int maxWallsAllowed = Math.Max(0, boardCells - desiredHoles - sumLen);
                int targetWalls = Math.Min(p.wallCount, maxWallsAllowed);
                PlaceWalls(rows, cols, targetWalls, walls, visitedConn, bfsQueue, rng);

                // Đặt lỗ với tỉ lệ nằm trong lòng bảng theo innerHoleRatio.
                if (!PlaceHoles(
                        rows,
                        cols,
                        desiredHoles,
                        innerHoleRatio,
                        walls,
                        holeAt,
                        visitedConn,
                        bfsQueue,
                        rng,
                        out List<Cell> holeCells))
                {
                    lastFail = "Không đặt đủ lỗ hợp lệ trên bảng.";
                    continue;
                }

                // Gán mỗi lỗ cho một màu (mỗi màu >= 1 lỗ, mỗi lỗ sẽ nhận >= 1 tắc kè).
                int[] holeColorPalette = AssignColorsToHoles(colors, createSpecs, holeCells.Count, rng);
                int[] assignedHoleForCreate = AssignHolesToGeckos(createSpecs, holeColorPalette, rng);

                // 3. Tạo tắc kè theo thứ tự k = 0..n-1 (tạo trước = ra sau).
                int maxWander = attempt < maxAttempts / 2 ? 4 : 2;
                bool relaxLen = attempt >= (maxAttempts * 2) / 3;
                List<PlacedGecko> placed = new List<PlacedGecko>(n);
                List<List<string>> holeQueuesCreation = new List<List<string>>(holeCells.Count);
                for (int h = 0; h < holeCells.Count; h++)
                {
                    holeQueuesCreation.Add(new List<string>());
                }

                bool allPlaced = true;
                for (int k = 0; k < n; k++)
                {
                    GeckoSpec spec = createSpecs[k];
                    int preferredHole = assignedHoleForCreate[k];
                    int targetLen = relaxLen ? Math.Min(spec.Len, p.minLen + 1) : spec.Len;
                    if (targetLen < p.minLen)
                    {
                        targetLen = p.minLen;
                    }

                    if (!TryPlaceSingleGecko(
                            rows,
                            cols,
                            holeCells[preferredHole],
                            targetLen,
                            p.minLen,
                            maxWander,
                            walls,
                            holeAt,
                            occ,
                            inTrail,
                            neighborBuf,
                            rng,
                            out List<Cell> bodyCells,
                            out List<Cell> exitPath))
                    {
                        allPlaced = false;
                        lastFail = $"Không tìm được đường đi bộ tự-không-cắt cho tắc kè #{k} (dài {targetLen}).";
                        break;
                    }

                    for (int c = 0; c < bodyCells.Count; c++)
                    {
                        Cell cell = bodyCells[c];
                        occ[cell.R * cols + cell.C] = k;
                    }

                    placed.Add(new PlacedGecko
                    {
                        Spec = spec,
                        Cells = bodyCells,
                        ExitPath = exitPath,
                        HoleIndex = preferredHole,
                    });

                    holeQueuesCreation[preferredHole].Add(spec.ColorKey);
                }

                if (!allPlaced)
                {
                    continue;
                }

                // 4. Xuất LevelData và solutionOrder (n-1 .. 0).
                LevelData candidate = BuildLevelData(
                    levelId,
                    pictureId,
                    p.hard,
                    p.traySlots,
                    rows,
                    cols,
                    walls,
                    holeCells,
                    holeQueuesCreation,
                    placed,
                    out List<int> candidateOrder,
                    out DraftMeta meta);

                // Kiểm tra cấu trúc + bất biến màu + chạy thử nhanh với MoveFinder + TrayResolver.
                validationErrors.Clear();
                if (!LevelValidator.CheckStructure(candidate, picture, validationErrors))
                {
                    lastFail = validationErrors.Count > 0 ? validationErrors[0] : "Lỗi cấu trúc màn chơi.";
                    continue;
                }

                validationErrors.Clear();
                if (!LevelValidator.CheckColorInvariant(candidate, picture, validationErrors))
                {
                    lastFail = validationErrors.Count > 0 ? validationErrors[0] : "Lỗi bất biến màu.";
                    continue;
                }

                if (!FastCheckSolution(candidate, picture, candidateOrder, out string solveErr))
                {
                    lastFail = solveErr;
                    continue;
                }

                LevelLabUtility.AttachMeta(candidate, meta);
                order = candidateOrder;
                error = string.Empty;
                return candidate;
            }

            error = $"Không sinh được bản nháp sau {maxAttempts} lần thử (seed={p.seed}): {lastFail}";
            return null;
        }

        private static bool ValidateParams(
            DraftParams p,
            out PictureData picture,
            out List<ColorStats> colors,
            out int totalPixels,
            out string error)
        {
            picture = null;
            colors = null;
            totalPixels = 0;
            error = string.Empty;

            if (p == null)
            {
                error = "DraftParams không được null.";
                return false;
            }

            if (p.picture == null)
            {
                error = "Thiếu dữ liệu tranh (DraftParams.picture bị null).";
                return false;
            }

            picture = p.picture;
            if (p.rows < MinBoardSize || p.rows > MaxBoardSize || p.cols < MinBoardSize || p.cols > MaxBoardSize)
            {
                error = $"Kích thước bảng {p.rows}×{p.cols} không hợp lệ (rows và cols phải trong {MinBoardSize}..{MaxBoardSize}).";
                return false;
            }

            if (p.minLen < 1 || p.maxLen < p.minLen)
            {
                error = $"Độ dài thân tắc kè không hợp lệ (minLen={p.minLen}, maxLen={p.maxLen}).";
                return false;
            }

            if (p.wallCount < 0)
            {
                error = $"Số lượng tường ({p.wallCount}) không được âm.";
                return false;
            }

            if (p.traySlots < 1 || p.traySlots > TrayModel.MaxSlots)
            {
                error = $"Số ô khay ({p.traySlots}) phải nằm trong khoảng 1..{TrayModel.MaxSlots}.";
                return false;
            }

            if (picture.palette == null || picture.palette.Count == 0 || picture.rows == null || picture.rows.Count == 0)
            {
                error = "Dữ liệu tranh không có bảng màu hoặc hàng pixel.";
                return false;
            }

            colors = AnalyzePictureColors(picture, out totalPixels);
            if (colors.Count == 0 || totalPixels <= 0)
            {
                error = "Tranh không có pixel màu hợp lệ nào.";
                return false;
            }

            if (p.geckoCount < colors.Count)
            {
                error = $"Số tắc kè ({p.geckoCount}) phải lớn hơn hoặc bằng số màu trong tranh ({colors.Count}).";
                return false;
            }

            if (p.geckoCount > totalPixels)
            {
                error = $"Số tắc kè ({p.geckoCount}) không được vượt quá tổng số pixel trên tranh ({totalPixels}).";
                return false;
            }

            return true;
        }

        private static List<ColorStats> AnalyzePictureColors(PictureData picture, out int totalPixels)
        {
            int paletteCount = picture.palette.Count;
            int[] counts = new int[paletteCount];
            int[] bottomCounts = new int[paletteCount];
            int[] edgeCounts = new int[paletteCount];
            int[] minDepth = new int[paletteCount];
            for (int i = 0; i < paletteCount; i++)
            {
                minDepth[i] = int.MaxValue;
            }

            PictureModel model = picture.ToModel();
            int w = model.Width;
            int h = model.Height;
            int gridSize = w * h;
            totalPixels = 0;
            int bottomTotal = 0;
            int edgeTotal = 0;

            // Tính độ sâu BFS từ hàng dưới cùng qua các pixel (ô trống coi là khoảng cách 0).
            int[] depthGrid = new int[gridSize];
            int[] queue = new int[gridSize];
            for (int i = 0; i < gridSize; i++)
            {
                depthGrid[i] = -1;
            }

            int qHead = 0;
            int qTail = 0;

            for (int r = 0; r < h; r++)
            {
                for (int c = 0; c < w; c++)
                {
                    int col = model.ColorAt(r, c);
                    if (col < 0 || col >= paletteCount)
                    {
                        continue;
                    }

                    counts[col]++;
                    totalPixels++;

                    if (r == h - 1)
                    {
                        bottomCounts[col]++;
                        bottomTotal++;
                    }

                    if (r == 0 || r == h - 1 || c == 0 || c == w - 1)
                    {
                        edgeCounts[col]++;
                        edgeTotal++;
                    }

                    if (model.IsExposed(r, c))
                    {
                        int idx = r * w + c;
                        depthGrid[idx] = 0;
                        queue[qTail++] = idx;
                    }
                }
            }

            while (qHead < qTail)
            {
                int idx = queue[qHead++];
                int r = idx / w;
                int c = idx - r * w;
                int curColor = model.ColorAt(r, c);
                int curDepth = depthGrid[idx];
                if (curColor >= 0 && curColor < paletteCount && curDepth < minDepth[curColor])
                {
                    minDepth[curColor] = curDepth;
                }

                for (int d = 0; d < Cell.Dirs4.Length; d++)
                {
                    int nr = r + Cell.Dirs4[d].R;
                    int nc = c + Cell.Dirs4[d].C;
                    if (nr < 0 || nr >= h || nc < 0 || nc >= w)
                    {
                        continue;
                    }

                    int nIdx = nr * w + nc;
                    if (depthGrid[nIdx] >= 0 || model.ColorAt(nr, nc) == PictureModel.Empty)
                    {
                        continue;
                    }

                    depthGrid[nIdx] = curDepth + 1;
                    queue[qTail++] = nIdx;
                }
            }

            List<ColorStats> result = new List<ColorStats>();
            for (int i = 0; i < paletteCount; i++)
            {
                if (counts[i] <= 0)
                {
                    continue;
                }

                float bShare = bottomTotal > 0 ? (float)bottomCounts[i] / bottomTotal : 0f;
                float eShare = edgeTotal > 0 ? (float)edgeCounts[i] / edgeTotal : 0f;
                int depth = minDepth[i] == int.MaxValue ? h : minDepth[i];
                bool isOuter = bShare >= 0.2f || (depth == 0 && eShare >= 0.2f);

                result.Add(new ColorStats
                {
                    PaletteIndex = i,
                    Key = picture.palette[i].key,
                    PixelCount = counts[i],
                    BottomShare = bShare,
                    EdgeShare = eShare,
                    ExposeDepth = depth,
                    IsOuter = isOuter,
                });
            }

            // Đảm bảo nếu không màu nào đạt ngưỡng thì màu nhiều pixel chạm mép dưới nhất là màu ngoài.
            bool anyOuter = false;
            for (int i = 0; i < result.Count; i++)
            {
                if (result[i].IsOuter)
                {
                    anyOuter = true;
                    break;
                }
            }

            if (!anyOuter && result.Count > 0)
            {
                int bestIdx = 0;
                for (int i = 1; i < result.Count; i++)
                {
                    if (result[i].ExposeDepth < result[bestIdx].ExposeDepth
                        || (result[i].ExposeDepth == result[bestIdx].ExposeDepth
                            && result[i].PixelCount > result[bestIdx].PixelCount))
                    {
                        bestIdx = i;
                    }
                }

                result[bestIdx].IsOuter = true;
            }

            return result;
        }

        private static List<GeckoSpec> BuildColorSpecs(
            List<ColorStats> colors,
            int totalPixels,
            int geckoCount,
            int minLen,
            int maxLen,
            float outerScale,
            float innerScale,
            Random rng)
        {
            int m = colors.Count;
            double avg = (double)totalPixels / geckoCount;
            double[] ideal = new double[m];
            int[] parts = new int[m];
            int sumParts = 0;

            for (int i = 0; i < m; i++)
            {
                ColorStats cs = colors[i];
                double scale = cs.IsOuter ? outerScale : innerScale;
                ideal[i] = cs.PixelCount / (avg * scale);
                int rounded = (int)Math.Round(ideal[i], MidpointRounding.AwayFromZero);
                int minForColor = !cs.IsOuter && cs.PixelCount >= 2 ? 2 : 1;
                if (rounded < minForColor)
                {
                    rounded = minForColor;
                }

                if (rounded > cs.PixelCount)
                {
                    rounded = cs.PixelCount;
                }

                parts[i] = rounded;
                sumParts += rounded;
            }

            // Điều chỉnh tổng số con khớp chính xác geckoCount.
            while (sumParts < geckoCount)
            {
                int bestIdx = -1;
                double bestScore = double.NegativeInfinity;
                for (int i = 0; i < m; i++)
                {
                    if (parts[i] >= colors[i].PixelCount)
                    {
                        continue;
                    }

                    double priority = (!colors[i].IsOuter && parts[i] < 2) ? 1000.0 : 0.0;
                    double score = priority + (ideal[i] / parts[i]);
                    if (score > bestScore)
                    {
                        bestScore = score;
                        bestIdx = i;
                    }
                }

                if (bestIdx < 0)
                {
                    break;
                }

                parts[bestIdx]++;
                sumParts++;
            }

            while (sumParts > geckoCount)
            {
                int bestIdx = -1;
                double lowestScore = double.PositiveInfinity;
                for (int i = 0; i < m; i++)
                {
                    if (parts[i] <= 1)
                    {
                        continue;
                    }

                    // Ưu tiên giảm những màu đang có nhiều hơn mức tối thiểu mong muốn trước.
                    double keepBonus = (!colors[i].IsOuter && parts[i] <= 2) ? 1000.0 : 0.0;
                    double score = keepBonus + (ideal[i] / (parts[i] - 1));
                    if (score < lowestScore)
                    {
                        lowestScore = score;
                        bestIdx = i;
                    }
                }

                if (bestIdx < 0)
                {
                    break;
                }

                parts[bestIdx]--;
                sumParts--;
            }

            List<GeckoSpec> specs = new List<GeckoSpec>(sumParts);
            for (int i = 0; i < m; i++)
            {
                ColorStats cs = colors[i];
                int pCount = parts[i];
                int[] vals = SplitPixels(cs.PixelCount, pCount, rng);

                for (int j = 0; j < pCount; j++)
                {
                    int len = minLen == maxLen ? minLen : rng.Next(minLen, maxLen + 1);
                    specs.Add(new GeckoSpec
                    {
                        PaletteIndex = cs.PaletteIndex,
                        ColorKey = cs.Key,
                        Value = vals[j],
                        Len = len,
                        IsOuter = cs.IsOuter,
                        ExposeDepth = cs.ExposeDepth,
                    });
                }
            }

            return specs;
        }

        private static int[] SplitPixels(int total, int parts, Random rng)
        {
            int[] vals = new int[parts];
            int baseVal = total / (parts * 2);
            if (baseVal < 1)
            {
                baseVal = 1;
            }

            int remaining = total - (baseVal * parts);
            for (int i = 0; i < parts; i++)
            {
                vals[i] = baseVal;
            }

            for (int r = 0; r < remaining; r++)
            {
                vals[rng.Next(parts)]++;
            }

            return vals;
        }

        private static int ChooseHoleCount(
            int requestedHoles,
            int colorCount,
            int geckoCount,
            int boardCells,
            int minLen,
            int wallCount,
            Random rng)
        {
            int maxBySpace = boardCells - (geckoCount * minLen);
            if (maxBySpace < colorCount)
            {
                maxBySpace = colorCount;
            }

            int upper = Math.Min(geckoCount, maxBySpace);
            if (requestedHoles > 0)
            {
                if (requestedHoles < colorCount)
                {
                    return colorCount;
                }

                return requestedHoles > upper ? upper : requestedHoles;
            }

            // Chừa một phần ô cho tường nếu bảng nhỏ.
            int comfortableUpper = Math.Max(colorCount, Math.Min(upper, boardCells - (geckoCount * minLen) - Math.Min(wallCount, 4)));
            int cap = Math.Min(comfortableUpper, colorCount * 2);
            if (cap <= colorCount)
            {
                return colorCount;
            }

            return rng.Next(colorCount, cap + 1);
        }

        private static void FitSpecLengths(List<GeckoSpec> specs, int minLen, int maxTotalBody, Random rng)
        {
            int total = 0;
            for (int i = 0; i < specs.Count; i++)
            {
                total += specs[i].Len;
            }

            while (total > maxTotalBody)
            {
                int shrinkableCount = 0;
                for (int i = 0; i < specs.Count; i++)
                {
                    if (specs[i].Len > minLen)
                    {
                        shrinkableCount++;
                    }
                }

                if (shrinkableCount == 0)
                {
                    break;
                }

                int pick = rng.Next(shrinkableCount);
                for (int i = 0; i < specs.Count; i++)
                {
                    if (specs[i].Len > minLen)
                    {
                        if (pick == 0)
                        {
                            specs[i].Len--;
                            total--;
                            break;
                        }

                        pick--;
                    }
                }
            }
        }

        /// <summary>
        /// Lập thứ tự ra an toàn theo tranh và khay (mô phỏng nhanh bằng <see cref="TrayResolver.ResolveInstant"/>)
        /// sao cho đi đúng thứ tự này luôn ăn sạch tranh mà không bị đầy khay.
        /// </summary>
        private static bool PlanTraySafeExitOrder(
            PictureData pictureData,
            int traySlots,
            List<GeckoSpec> specs,
            Random rng,
            out List<GeckoSpec> exitOrder)
        {
            exitOrder = new List<GeckoSpec>(specs.Count);
            PictureModel picture = pictureData.ToModel();
            TrayModel tray = new TrayModel(traySlots);

            List<GeckoSpec> pool = new List<GeckoSpec>(specs);
            List<int> exposedCandidates = new List<int>(specs.Count);
            List<int> finishingCandidates = new List<int>(specs.Count);

            while (pool.Count > 0)
            {
                TrayResolver.ResolveInstant(picture, tray);
                if (!tray.HasSpace)
                {
                    return false;
                }

                int freeSlots = tray.UnlockedCount - LevelLabUtility.CountOccupiedSlots(tray);
                exposedCandidates.Clear();
                finishingCandidates.Clear();

                for (int i = 0; i < pool.Count; i++)
                {
                    int exposed = picture.CountExposed(pool[i].PaletteIndex);
                    if (exposed > 0)
                    {
                        exposedCandidates.Add(i);
                        if (exposed >= pool[i].Value)
                        {
                            finishingCandidates.Add(i);
                        }
                    }
                }

                int chosenPoolIdx;
                if (freeSlots <= 1 && finishingCandidates.Count > 0)
                {
                    // Khi khay sắp đầy, ưu tiên con ăn xong ngay để giải phóng ô khay.
                    chosenPoolIdx = finishingCandidates[rng.Next(finishingCandidates.Count)];
                }
                else if (exposedCandidates.Count > 0)
                {
                    // Có yếu tố ngẫu nhiên giữa các màu đang lộ, ưu tiên màu có độ hữu ích cao khi khay ít chỗ.
                    if (freeSlots <= 2)
                    {
                        chosenPoolIdx = PickHighestScoreCandidate(pool, exposedCandidates, picture, rng);
                    }
                    else
                    {
                        chosenPoolIdx = exposedCandidates[rng.Next(exposedCandidates.Count)];
                    }
                }
                else
                {
                    // Trường hợp chưa có pixel lộ cho các con còn lại (hiếm khi xảy ra nếu còn màu chờ trên khay).
                    chosenPoolIdx = 0;
                    for (int i = 1; i < pool.Count; i++)
                    {
                        if (pool[i].ExposeDepth < pool[chosenPoolIdx].ExposeDepth)
                        {
                            chosenPoolIdx = i;
                        }
                    }
                }

                GeckoSpec chosen = pool[chosenPoolIdx];
                pool.RemoveAt(chosenPoolIdx);
                exitOrder.Add(chosen);

                if (!tray.TryPush(chosen.PaletteIndex, chosen.Value, exitOrder.Count - 1, out _))
                {
                    return false;
                }

                TrayResolver.ResolveInstant(picture, tray);
            }

            TrayResolver.ResolveInstant(picture, tray);
            return picture.PixelsLeft == 0 && tray.IsEmpty;
        }

        private static int PickHighestScoreCandidate(
            List<GeckoSpec> pool,
            List<int> candidates,
            PictureModel picture,
            Random rng)
        {
            int bestIdx = candidates[0];
            double bestScore = double.NegativeInfinity;

            for (int i = 0; i < candidates.Count; i++)
            {
                int idx = candidates[i];
                GeckoSpec spec = pool[idx];
                int exposed = picture.CountExposed(spec.PaletteIndex);
                int useful = exposed < spec.Value ? exposed : spec.Value;
                double score = 100.0 + (10.0 * useful) - spec.Value + (rng.NextDouble() * 5.0);
                if (score > bestScore)
                {
                    bestScore = score;
                    bestIdx = idx;
                }
            }

            return bestIdx;
        }

        private static void PlaceWalls(
            int rows,
            int cols,
            int targetWalls,
            bool[] walls,
            bool[] visited,
            int[] queue,
            Random rng)
        {
            if (targetWalls <= 0)
            {
                return;
            }

            List<int> border = new List<int>();
            List<int> inner = new List<int>();

            for (int r = 0; r < rows; r++)
            {
                for (int c = 0; c < cols; c++)
                {
                    int idx = r * cols + c;
                    if (r == 0 || r == rows - 1 || c == 0 || c == cols - 1)
                    {
                        border.Add(idx);
                    }
                    else
                    {
                        inner.Add(idx);
                    }
                }
            }

            LevelLabUtility.Shuffle(border, rng);
            LevelLabUtility.Shuffle(inner, rng);

            int placed = 0;
            placed = TryPlaceWallsFromPool(rows, cols, border, targetWalls, placed, walls, visited, queue);
            if (placed < targetWalls)
            {
                TryPlaceWallsFromPool(rows, cols, inner, targetWalls, placed, walls, visited, queue);
            }
        }

        private static int TryPlaceWallsFromPool(
            int rows,
            int cols,
            List<int> pool,
            int targetWalls,
            int currentPlaced,
            bool[] walls,
            bool[] visited,
            int[] queue)
        {
            for (int i = 0; i < pool.Count && currentPlaced < targetWalls; i++)
            {
                int idx = pool[i];
                if (walls[idx])
                {
                    continue;
                }

                walls[idx] = true;
                if (IsWalkableConnected(rows, cols, walls, null, visited, queue))
                {
                    currentPlaced++;
                }
                else
                {
                    walls[idx] = false;
                }
            }

            return currentPlaced;
        }

        private static bool PlaceHoles(
            int rows,
            int cols,
            int holeCount,
            float innerHoleRatio,
            bool[] walls,
            int[] holeAt,
            bool[] visited,
            int[] queue,
            Random rng,
            out List<Cell> holeCells)
        {
            holeCells = new List<Cell>(holeCount);
            List<Cell> border = new List<Cell>();
            List<Cell> inner = new List<Cell>();

            for (int r = 0; r < rows; r++)
            {
                for (int c = 0; c < cols; c++)
                {
                    if (walls[r * cols + c])
                    {
                        continue;
                    }

                    Cell cell = new Cell(r, c);
                    if (r == 0 || r == rows - 1 || c == 0 || c == cols - 1)
                    {
                        border.Add(cell);
                    }
                    else
                    {
                        inner.Add(cell);
                    }
                }
            }

            for (int h = 0; h < holeCount; h++)
            {
                bool wantInner = inner.Count > 0 && rng.NextDouble() < innerHoleRatio;
                List<Cell> primary = wantInner ? inner : border;
                List<Cell> secondary = wantInner ? border : inner;

                if (!TryPickHoleCell(rows, cols, primary, walls, holeAt, visited, queue, rng, true, out Cell chosen)
                    && !TryPickHoleCell(rows, cols, secondary, walls, holeAt, visited, queue, rng, true, out chosen)
                    && !TryPickHoleCell(rows, cols, primary, walls, holeAt, visited, queue, rng, false, out chosen)
                    && !TryPickHoleCell(rows, cols, secondary, walls, holeAt, visited, queue, rng, false, out chosen))
                {
                    return false;
                }

                holeAt[chosen.R * cols + chosen.C] = h;
                holeCells.Add(chosen);
            }

            return true;
        }

        private static bool TryPickHoleCell(
            int rows,
            int cols,
            List<Cell> pool,
            bool[] walls,
            int[] holeAt,
            bool[] visited,
            int[] queue,
            Random rng,
            bool avoidAdjacentHoles,
            out Cell chosen)
        {
            chosen = default;
            if (pool.Count == 0)
            {
                return false;
            }

            LevelLabUtility.Shuffle(pool, rng);
            for (int i = 0; i < pool.Count; i++)
            {
                Cell c = pool[i];
                int idx = c.R * cols + c.C;
                if (walls[idx] || holeAt[idx] >= 0)
                {
                    continue;
                }

                int freeNeighbors = 0;
                bool touchesHole = false;
                for (int d = 0; d < Cell.Dirs4.Length; d++)
                {
                    Cell nb = c.Offset(Cell.Dirs4[d]);
                    if (nb.R < 0 || nb.R >= rows || nb.C < 0 || nb.C >= cols)
                    {
                        continue;
                    }

                    int nIdx = nb.R * cols + nb.C;
                    if (holeAt[nIdx] >= 0)
                    {
                        touchesHole = true;
                    }
                    else if (!walls[nIdx])
                    {
                        freeNeighbors++;
                    }
                }

                if (freeNeighbors == 0 || (avoidAdjacentHoles && touchesHole))
                {
                    continue;
                }

                // Kiểm tra đặt lỗ không chia cắt phần ô trống còn lại.
                holeAt[idx] = 0;
                bool connected = IsWalkableConnected(rows, cols, walls, holeAt, visited, queue);
                holeAt[idx] = -1;

                if (connected || !avoidAdjacentHoles)
                {
                    chosen = c;
                    return true;
                }
            }

            return false;
        }

        private static bool IsWalkableConnected(
            int rows,
            int cols,
            bool[] walls,
            int[] holeAt,
            bool[] visited,
            int[] queue)
        {
            int total = rows * cols;
            Array.Clear(visited, 0, total);

            int walkableCount = 0;
            int startIdx = -1;
            for (int i = 0; i < total; i++)
            {
                bool blocked = walls[i] || (holeAt != null && holeAt[i] >= 0);
                if (!blocked)
                {
                    walkableCount++;
                    if (startIdx < 0)
                    {
                        startIdx = i;
                    }
                }
            }

            if (walkableCount <= 1)
            {
                return true;
            }

            int head = 0;
            int tail = 0;
            visited[startIdx] = true;
            queue[tail++] = startIdx;

            while (head < tail)
            {
                int idx = queue[head++];
                int r = idx / cols;
                int c = idx - r * cols;

                for (int d = 0; d < Cell.Dirs4.Length; d++)
                {
                    int nr = r + Cell.Dirs4[d].R;
                    int nc = c + Cell.Dirs4[d].C;
                    if (nr < 0 || nr >= rows || nc < 0 || nc >= cols)
                    {
                        continue;
                    }

                    int nIdx = nr * cols + nc;
                    if (visited[nIdx] || walls[nIdx] || (holeAt != null && holeAt[nIdx] >= 0))
                    {
                        continue;
                    }

                    visited[nIdx] = true;
                    queue[tail++] = nIdx;
                }
            }

            return tail == walkableCount;
        }

        private static int[] AssignColorsToHoles(
            List<ColorStats> colors,
            List<GeckoSpec> createSpecs,
            int holeCount,
            Random rng)
        {
            int[] holePalette = new int[holeCount];
            Dictionary<int, int> geckoCountByColor = new Dictionary<int, int>();
            Dictionary<int, int> holesByColor = new Dictionary<int, int>();

            for (int i = 0; i < createSpecs.Count; i++)
            {
                int col = createSpecs[i].PaletteIndex;
                geckoCountByColor[col] = geckoCountByColor.TryGetValue(col, out int cnt) ? cnt + 1 : 1;
            }

            // Mỗi màu nhận ít nhất 1 lỗ.
            int cursor = 0;
            for (int i = 0; i < colors.Count && cursor < holeCount; i++)
            {
                int col = colors[i].PaletteIndex;
                holePalette[cursor++] = col;
                holesByColor[col] = 1;
            }

            // Các lỗ dư gán cho những màu có số tắc kè > số lỗ đã có.
            List<int> eligible = new List<int>();
            while (cursor < holeCount)
            {
                eligible.Clear();
                for (int i = 0; i < colors.Count; i++)
                {
                    int col = colors[i].PaletteIndex;
                    int gc = geckoCountByColor.TryGetValue(col, out int g) ? g : 0;
                    int hc = holesByColor.TryGetValue(col, out int h) ? h : 0;
                    if (hc < gc)
                    {
                        eligible.Add(col);
                    }
                }

                int chosenCol = eligible.Count > 0
                    ? eligible[rng.Next(eligible.Count)]
                    : colors[rng.Next(colors.Count)].PaletteIndex;
                holePalette[cursor++] = chosenCol;
                holesByColor[chosenCol] = holesByColor.TryGetValue(chosenCol, out int cur) ? cur + 1 : 1;
            }

            return holePalette;
        }

        private static int[] AssignHolesToGeckos(
            List<GeckoSpec> createSpecs,
            int[] holePalette,
            Random rng)
        {
            int n = createSpecs.Count;
            int[] assigned = new int[n];
            Dictionary<int, List<int>> holesOfColor = new Dictionary<int, List<int>>();
            Dictionary<int, int> holeUseCount = new Dictionary<int, int>();

            for (int h = 0; h < holePalette.Length; h++)
            {
                int col = holePalette[h];
                if (!holesOfColor.TryGetValue(col, out List<int> list))
                {
                    list = new List<int>();
                    holesOfColor[col] = list;
                }

                list.Add(h);
                holeUseCount[h] = 0;
            }

            for (int k = 0; k < n; k++)
            {
                List<int> candidates = holesOfColor[createSpecs[k].PaletteIndex];
                // Ưu tiên lỗ chưa có tắc kè nào để không sinh lỗ rỗng.
                int bestHole = candidates[0];
                int minUse = holeUseCount[bestHole];
                List<int> tied = new List<int>();
                for (int i = 0; i < candidates.Count; i++)
                {
                    int h = candidates[i];
                    int use = holeUseCount[h];
                    if (use < minUse)
                    {
                        minUse = use;
                        tied.Clear();
                        tied.Add(h);
                    }
                    else if (use == minUse)
                    {
                        tied.Add(h);
                    }
                }

                int picked = tied[rng.Next(tied.Count)];
                assigned[k] = picked;
                holeUseCount[picked]++;
            }

            return assigned;
        }

        private static bool TryPlaceSingleGecko(
            int rows,
            int cols,
            Cell holeCell,
            int targetLen,
            int minLen,
            int maxWander,
            bool[] walls,
            int[] holeAt,
            int[] occ,
            bool[] inTrail,
            List<Cell> neighborBuf,
            Random rng,
            out List<Cell> bodyCells,
            out List<Cell> exitPath)
        {
            bodyCells = null;
            exitPath = null;

            List<Cell> startNeighbors = new List<Cell>(4);
            for (int d = 0; d < Cell.Dirs4.Length; d++)
            {
                Cell nb = holeCell.Offset(Cell.Dirs4[d]);
                if (IsFreeForWalk(nb, rows, cols, walls, holeAt, occ))
                {
                    startNeighbors.Add(nb);
                }
            }

            if (startNeighbors.Count == 0)
            {
                return false;
            }

            List<Cell> trail = new List<Cell>(targetLen + maxWander + 1);
            int boardCells = rows * cols;

            for (int sub = 0; sub < WalkSubAttempts; sub++)
            {
                int desiredLen = sub < WalkSubAttempts / 2 ? targetLen : minLen;
                int wander = maxWander > 0 ? rng.Next(0, maxWander + 1) : 0;
                if (sub >= WalkSubAttempts / 2)
                {
                    wander = rng.Next(0, Math.Min(2, maxWander) + 1);
                }

                int desiredTrailLen = desiredLen + wander;

                Array.Clear(inTrail, 0, boardCells);
                trail.Clear();

                Cell start = startNeighbors[rng.Next(startNeighbors.Count)];
                trail.Add(start);
                inTrail[start.R * cols + start.C] = true;

                while (trail.Count < desiredTrailLen)
                {
                    Cell last = trail[trail.Count - 1];
                    neighborBuf.Clear();
                    for (int d = 0; d < Cell.Dirs4.Length; d++)
                    {
                        Cell next = last.Offset(Cell.Dirs4[d]);
                        if (IsFreeForWalk(next, rows, cols, walls, holeAt, occ)
                            && !inTrail[next.R * cols + next.C])
                        {
                            neighborBuf.Add(next);
                        }
                    }

                    if (neighborBuf.Count == 0)
                    {
                        break;
                    }

                    Cell chosen = neighborBuf[rng.Next(neighborBuf.Count)];
                    trail.Add(chosen);
                    inTrail[chosen.R * cols + chosen.C] = true;
                }

                if (trail.Count < desiredLen)
                {
                    continue;
                }

                // Tắc kè = desiredLen ô cuối của đường đi bộ; đầu = ô gần lỗ hơn (chỉ số nhỏ hơn trong trail).
                int bodyStart = trail.Count - desiredLen;
                bodyCells = new List<Cell>(desiredLen);
                for (int i = bodyStart; i < trail.Count; i++)
                {
                    bodyCells.Add(trail[i]);
                }

                // Đường ra (không gồm ô lỗ): từ ô ngay trước đầu đi ngược về trail[0] (kề lỗ).
                exitPath = new List<Cell>(bodyStart);
                for (int i = bodyStart - 1; i >= 0; i--)
                {
                    exitPath.Add(trail[i]);
                }

                return true;
            }

            return false;
        }

        private static bool IsFreeForWalk(Cell cell, int rows, int cols, bool[] walls, int[] holeAt, int[] occ)
        {
            if (cell.R < 0 || cell.R >= rows || cell.C < 0 || cell.C >= cols)
            {
                return false;
            }

            int idx = cell.R * cols + cell.C;
            return !walls[idx] && holeAt[idx] < 0 && occ[idx] < 0;
        }

        private static LevelData BuildLevelData(
            string levelId,
            string pictureId,
            bool hard,
            int traySlots,
            int rows,
            int cols,
            bool[] walls,
            List<Cell> holeCells,
            List<List<string>> holeQueuesCreation,
            List<PlacedGecko> placed,
            out List<int> solutionOrder,
            out DraftMeta meta)
        {
            BoardData board = new BoardData
            {
                rows = rows,
                cols = cols,
                walls = new List<CellData>(),
                holes = new List<HoleData>(),
                geckos = new List<GeckoData>(),
                objects = new List<ObjectData>(),
                floors = new List<FloorData>(),
            };

            for (int r = 0; r < rows; r++)
            {
                for (int c = 0; c < cols; c++)
                {
                    if (walls[r * cols + c])
                    {
                        board.walls.Add(new CellData { r = r, c = c });
                    }
                }
            }

            // Ánh xạ lỗ có dùng (loại bỏ lỗ rỗng nếu có).
            int[] oldToNewHole = new int[holeCells.Count];
            for (int h = 0; h < holeCells.Count; h++)
            {
                List<string> queue = holeQueuesCreation[h];
                if (queue.Count == 0)
                {
                    oldToNewHole[h] = -1;
                    continue;
                }

                // Đảo ngược hàng đợi màu vì con tạo sau cùng sẽ ra đầu tiên.
                List<string> exitQueue = new List<string>(queue.Count);
                for (int i = queue.Count - 1; i >= 0; i--)
                {
                    exitQueue.Add(queue[i]);
                }

                oldToNewHole[h] = board.holes.Count;
                board.holes.Add(new HoleData
                {
                    r = holeCells[h].R,
                    c = holeCells[h].C,
                    colors = exitQueue,
                    kind = "normal",
                    frozen = 0,
                });
            }

            int n = placed.Count;
            List<List<Cell>> exitPathsByGecko = new List<List<Cell>>(n);
            List<int> holeIndexByGecko = new List<int>(n);

            for (int k = 0; k < n; k++)
            {
                PlacedGecko pg = placed[k];
                List<CellData> cellDatas = new List<CellData>(pg.Cells.Count);
                for (int i = 0; i < pg.Cells.Count; i++)
                {
                    cellDatas.Add(new CellData { r = pg.Cells[i].R, c = pg.Cells[i].C });
                }

                board.geckos.Add(new GeckoData
                {
                    cells = cellDatas,
                    segs = new List<SegmentData>
                    {
                        new SegmentData
                        {
                            color = pg.Spec.ColorKey,
                            value = pg.Spec.Value,
                            len = pg.Cells.Count,
                        },
                    },
                    frozen = 0,
                    lockColor = string.Empty,
                    keyColor = string.Empty,
                    hidden = 0,
                    inner = new List<InnerLayerData>(),
                });

                exitPathsByGecko.Add(pg.ExitPath);
                holeIndexByGecko.Add(oldToNewHole[pg.HoleIndex]);
            }

            solutionOrder = new List<int>(n);
            for (int k = n - 1; k >= 0; k--)
            {
                solutionOrder.Add(k);
            }

            meta = new DraftMeta
            {
                ExitPathsByGecko = exitPathsByGecko,
                HoleIndexByGecko = holeIndexByGecko,
                InitialOrder = new List<int>(solutionOrder),
            };

            return new LevelData
            {
                id = levelId,
                pictureId = pictureId,
                hard = hard,
                introMechanics = new List<string>(),
                traySlots = traySlots,
                tutorial = new List<TutorialStepData>(),
                board = board,
            };
        }

        private static bool FastCheckSolution(
            LevelData level,
            PictureData pictureData,
            List<int> order,
            out string error)
        {
            error = string.Empty;
            BoardModel board;
            PictureModel picture;
            try
            {
                board = LevelBuilder.BuildBoard(level, pictureData);
                picture = LevelBuilder.BuildPicture(pictureData);
            }
            catch (Exception ex)
            {
                error = ex.Message;
                return false;
            }

            TrayModel tray = new TrayModel(level.traySlots);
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
                    }
                };
            }

            AttachBoard(board);

            List<ExitMove> exits = new List<ExitMove>();
            for (int step = 0; step < order.Count; step++)
            {
                // Bảng hết tắc kè mà còn phase sau: dựng bảng phase kế.
                if (board.AllGeckosGone && phase + 1 < level.PhaseCount)
                {
                    try
                    {
                        board = LevelBuilder.BuildBoard(level.ForPhase(++phase), pictureData);
                    }
                    catch (Exception ex)
                    {
                        error = ex.Message;
                        return false;
                    }

                    AttachBoard(board);
                }

                TrayResolver.ResolveInstant(picture, tray);
                if (!tray.HasSpace)
                {
                    error = $"Khay đầy trước bước {step}.";
                    return false;
                }

                MoveFinder.FindExits(board, exits, false);
                ExitMove chosen = null;
                int targetId = order[step];
                for (int i = 0; i < exits.Count; i++)
                {
                    if (exits[i].GeckoId == targetId)
                    {
                        chosen = exits[i];
                        break;
                    }
                }

                if (chosen == null)
                {
                    error = $"MoveFinder không tìm thấy đường ra cho tắc kè #{targetId} ở bước {step}.";
                    return false;
                }

                if (!MoveFinder.Apply(board, chosen) || pushFailed)
                {
                    error = $"Không áp dụng được nước ra cho tắc kè #{targetId} ở bước {step}.";
                    return false;
                }

                TrayResolver.ResolveInstant(picture, tray);
            }

            TrayResolver.ResolveInstant(picture, tray);
            GameOutcome outcome = GameRules.Evaluate(board, picture, tray, false);
            if (outcome != GameOutcome.Won || picture.PixelsLeft != 0 || !tray.IsEmpty)
            {
                error = $"Kiểm tra nhanh không đạt Won (outcome={outcome}, pixelsLeft={picture.PixelsLeft}).";
                return false;
            }

            return true;
        }
    }
}
