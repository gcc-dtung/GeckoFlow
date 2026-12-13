using System;
using System.Collections.Generic;
using System.Globalization;
using System.Runtime.CompilerServices;

namespace SnackyGo.Features.Gameplay
{
    /// <summary>
    /// Tham số đầu vào để sinh bản nháp màn chơi theo phương pháp chơi ngược (<see cref="LevelDraftGenerator"/>).
    /// </summary>
    [Serializable]
    public class DraftParams
    {
        /// <summary>Mã màn chơi mong muốn; để rỗng để tự sinh theo mã tranh và seed.</summary>
        public string levelId = string.Empty;

        /// <summary>Mã định danh tranh pixel (khớp <see cref="PictureData.id"/>).</summary>
        public string pictureId = string.Empty;

        /// <summary>Dữ liệu tranh pixel dùng để chia màu và tính bất biến màu.</summary>
        public PictureData picture;

        /// <summary>Số hàng của bảng tắc kè (1..9).</summary>
        public int rows = 7;

        /// <summary>Số cột của bảng tắc kè (1..9).</summary>
        public int cols = 7;

        /// <summary>Tổng số tắc kè cần sinh trên bảng (phải >= số màu xuất hiện trên tranh).</summary>
        public int geckoCount = 8;

        /// <summary>Độ dài thân tối thiểu của mỗi tắc kè (>= 1).</summary>
        public int minLen = 2;

        /// <summary>Độ dài thân tối đa của mỗi tắc kè (>= <see cref="minLen"/>).</summary>
        public int maxLen = 4;

        /// <summary>Số ô tường đặt ngẫu nhiên trên bảng (không cô lập vùng đi được).</summary>
        public int wallCount = 2;

        /// <summary>Tỉ lệ lỗ ưu tiên đặt trong lòng bảng thay vì ở viền (0..1).</summary>
        public float innerHoleRatio = 0.35f;

        /// <summary>Hệ số chia tắc kè cho màu lớp ngoài (lớn hơn -> ít con, mỗi con số lớn; mặc định ≈ 2).</summary>
        public float outerScale = 2f;

        /// <summary>Hệ số chia tắc kè cho màu lõi (nhỏ hơn -> nhiều con, mỗi con số nhỏ; mặc định ≈ 0.7).</summary>
        public float innerScale = 0.7f;

        /// <summary>Số ô khay mở sẵn khi bắt đầu màn (1..<see cref="TrayModel.MaxSlots"/>, mặc định 4).</summary>
        public int traySlots = 4;

        /// <summary>Hạt giống ngẫu nhiên tất định cho <see cref="Random"/>.</summary>
        public int seed = 1;

        /// <summary>Số lần thử tối đa trước khi báo lỗi không sinh được bản nháp.</summary>
        public int maxAttempts = 100;

        /// <summary>Số lỗ mong muốn (0 = tự chọn trong khoảng [số màu .. số tắc kè]).</summary>
        public int holeCount;

        /// <summary>Đánh dấu bản nháp là màn khó (☠).</summary>
        public bool hard;
    }

    /// <summary>
    /// Kết quả kiểm chứng một lời giải bằng mô phỏng đầy đủ (<see cref="BoardModel"/> + <see cref="TrayModel"/> + <see cref="WormSim"/>).
    /// </summary>
    public readonly struct VerifyResult
    {
        /// <summary>Đúng nếu mô phỏng kết thúc với <see cref="GameOutcome.Won"/> và sạch tranh, sạch khay, sạch bảng.</summary>
        public bool Won { get; }

        /// <summary>Trạng thái kết thúc của màn chơi theo <see cref="GameRules"/>.</summary>
        public GameOutcome Outcome { get; }

        /// <summary>Tổng thời gian mô phỏng đã trôi qua (giây, bước dt = 1/60s).</summary>
        public float SimSeconds { get; }

        /// <summary>Độ dày đỉnh khay: số ô khay bị chiếm đồng thời lớn nhất trong suốt ván.</summary>
        public int PeakTrayUsed { get; }

        /// <summary>Số nước đi vào lỗ đã thực hiện.</summary>
        public int Moves { get; }

        /// <summary>Lý do thất bại nếu <see cref="Won"/> là <c>false</c>; chuỗi rỗng nếu thắng.</summary>
        public string FailureReason { get; }

        /// <summary>Khởi tạo kết quả kiểm chứng lời giải.</summary>
        public VerifyResult(
            bool won,
            GameOutcome outcome,
            float simSeconds,
            int peakTrayUsed,
            int moves,
            string failureReason)
        {
            Won = won;
            Outcome = outcome;
            SimSeconds = simSeconds;
            PeakTrayUsed = peakTrayUsed;
            Moves = moves;
            FailureReason = failureReason ?? string.Empty;
        }

        /// <summary>Biểu diễn chuỗi gọn kết quả kiểm chứng.</summary>
        public override string ToString()
        {
            string simStr = SimSeconds.ToString("F2", CultureInfo.InvariantCulture);
            if (Won)
            {
                return $"Verify: WON | moves={Moves}, peakTray={PeakTrayUsed}, sim={simStr}s";
            }

            if (string.IsNullOrEmpty(FailureReason))
            {
                return $"Verify: FAIL ({Outcome}) | moves={Moves}, peakTray={PeakTrayUsed}, sim={simStr}s";
            }

            return $"Verify: FAIL ({Outcome}) | moves={Moves}, peakTray={PeakTrayUsed}, sim={simStr}s | {FailureReason}";
        }
    }

    /// <summary>
    /// Kết quả thống kê chạy bot (<see cref="LevelPlaytester.RandomBot(LevelData, PictureData, int, int)"/> hoặc <see cref="LevelPlaytester.GreedyBot(LevelData, PictureData)"/>).
    /// </summary>
    public readonly struct BotResult
    {
        /// <summary>Tổng số ván đã chạy.</summary>
        public int Runs { get; }

        /// <summary>Số ván thắng.</summary>
        public int Wins { get; }

        /// <summary>Tỉ lệ thắng trong khoảng [0, 1].</summary>
        public float WinRate { get; }

        /// <summary>Độ dày đỉnh khay trung bình qua tất cả các ván.</summary>
        public float AvgPeakTray { get; }

        /// <summary>Độ dày đỉnh khay lớn nhất gặp phải.</summary>
        public int MaxPeakTray { get; }

        /// <summary>Số nước đi trung bình mỗi ván.</summary>
        public float AvgMoves { get; }

        /// <summary>Thời gian chạy thực tế của bot (mili-giây).</summary>
        public float ElapsedMs { get; }

        /// <summary>Số ván thua vì đầy khay (<see cref="GameOutcome.TrayFull"/>).</summary>
        public int TrayFullLosses { get; }

        /// <summary>Số ván thua vì hết đường đi (<see cref="GameOutcome.NoMoves"/>).</summary>
        public int NoMovesLosses { get; }

        /// <summary>Khởi tạo kết quả chạy bot.</summary>
        public BotResult(
            int runs,
            int wins,
            float avgPeakTray,
            int maxPeakTray,
            float avgMoves,
            float elapsedMs,
            int trayFullLosses,
            int noMovesLosses)
        {
            Runs = runs;
            Wins = wins;
            WinRate = runs > 0 ? (float)wins / runs : 0f;
            AvgPeakTray = avgPeakTray;
            MaxPeakTray = maxPeakTray;
            AvgMoves = avgMoves;
            ElapsedMs = elapsedMs;
            TrayFullLosses = trayFullLosses;
            NoMovesLosses = noMovesLosses;
        }

        /// <summary>Biểu diễn chuỗi gọn kết quả chạy bot.</summary>
        public override string ToString()
        {
            string rateStr = (WinRate * 100f).ToString("F1", CultureInfo.InvariantCulture);
            string trayStr = AvgPeakTray.ToString("F2", CultureInfo.InvariantCulture);
            string movesStr = AvgMoves.ToString("F1", CultureInfo.InvariantCulture);
            string msStr = ElapsedMs.ToString("F1", CultureInfo.InvariantCulture);
            return $"Bot: win={rateStr}% ({Wins}/{Runs}), avgTray={trayStr} (max {MaxPeakTray}), moves={movesStr}, time={msStr}ms";
        }
    }

    /// <summary>
    /// Kết quả gắn một cơ chế của <see cref="MechanicPlacer"/> kèm trạng thái kiểm chứng sau khi gắn.
    /// </summary>
    public readonly struct PlaceResult
    {
        /// <summary>Đúng nếu cơ chế đã gắn thành công và bản nháp vẫn vượt qua kiểm chứng.</summary>
        public bool Ok { get; }

        /// <summary>Thông báo mô tả kết quả hoặc lý do hoàn tác.</summary>
        public string Message { get; }

        /// <summary>Kết quả kiểm chứng sau khi gắn cơ chế (hoặc trước khi hoàn tác nếu thất bại ở bước Verify).</summary>
        public VerifyResult Verify { get; }

        /// <summary>Khởi tạo kết quả gắn cơ chế.</summary>
        public PlaceResult(bool ok, string message, VerifyResult verify)
        {
            Ok = ok;
            Message = message ?? string.Empty;
            Verify = verify;
        }

        /// <summary>Tạo kết quả gắn cơ chế thành công.</summary>
        public static PlaceResult Success(string message, VerifyResult verify)
        {
            return new PlaceResult(true, message, verify);
        }

        /// <summary>Tạo kết quả gắn cơ chế thất bại (đã hoàn tác dữ liệu).</summary>
        public static PlaceResult Fail(string message, VerifyResult verify = default)
        {
            return new PlaceResult(false, message, verify);
        }

        /// <summary>Biểu diễn chuỗi gọn kết quả gắn cơ chế.</summary>
        public override string ToString()
        {
            return Ok ? $"OK: {Message} ({Verify})" : $"FAIL: {Message}";
        }
    }

    /// <summary>
    /// Vết đường ra của một bước trong lời giải, lưu theo thứ tự thực thi của <c>solutionOrder</c>.
    /// </summary>
    internal sealed class ExitStepTrace
    {
        public int TurnIndex;
        public int GeckoId;
        public int HoleId;
        public int ColorIndex;
        public string ColorKey;
        public GeckoEnd End;
        public List<Cell> PathCells;
    }

    /// <summary>
    /// Siêu dữ liệu đường ra gốc được <see cref="LevelDraftGenerator"/> lưu kèm theo thể hiện <see cref="LevelData"/>.
    /// </summary>
    internal sealed class DraftMeta
    {
        /// <summary>Đường ra (không gồm ô lỗ) cho từng chỉ số tắc kè gốc trên <see cref="BoardData.geckos"/>.</summary>
        public List<List<Cell>> ExitPathsByGecko;

        /// <summary>Chỉ số lỗ mục tiêu cho từng chỉ số tắc kè gốc.</summary>
        public List<int> HoleIndexByGecko;

        /// <summary>Thứ tự ra gốc (chỉ số tắc kè theo thứ tự rời bảng).</summary>
        public List<int> InitialOrder;
    }

    /// <summary>
    /// Hàm tiện ích thuần C# nội bộ cho Level Lab: sao chép sâu dữ liệu màn, hoàn tác bảng, lưu vết đường ra.
    /// </summary>
    internal static class LevelLabUtility
    {
        private static readonly ConditionalWeakTable<LevelData, DraftMeta> DraftMetaTable =
            new ConditionalWeakTable<LevelData, DraftMeta>();

        /// <summary>Gắn siêu dữ liệu đường ra gốc cho một bản nháp vừa sinh.</summary>
        public static void AttachMeta(LevelData level, DraftMeta meta)
        {
            if (level == null || meta == null)
            {
                return;
            }

            DraftMetaTable.Remove(level);
            DraftMetaTable.Add(level, meta);
        }

        /// <summary>Lấy siêu dữ liệu đường ra gốc nếu bản nháp này được sinh bởi <see cref="LevelDraftGenerator"/>.</summary>
        public static bool TryGetMeta(LevelData level, out DraftMeta meta)
        {
            if (level == null)
            {
                meta = null;
                return false;
            }

            return DraftMetaTable.TryGetValue(level, out meta);
        }

        /// <summary>Xóa cache đường ra gốc sau khi cấu trúc bảng đã đổi hình học (ví dụ nối đoạn, thêm vật cản).</summary>
        public static void InvalidateMeta(LevelData level)
        {
            if (level != null)
            {
                DraftMetaTable.Remove(level);
            }
        }

        /// <summary>Tạo bản sao sâu thuần C# của <see cref="BoardData"/> (không phụ thuộc JsonUtility).</summary>
        public static BoardData CloneBoard(BoardData src)
        {
            if (src == null)
            {
                return null;
            }

            BoardData dst = new BoardData
            {
                rows = src.rows,
                cols = src.cols,
                walls = new List<CellData>(),
                holes = new List<HoleData>(),
                geckos = new List<GeckoData>(),
                objects = new List<ObjectData>(),
                floors = new List<FloorData>(),
            };

            if (src.walls != null)
            {
                for (int i = 0; i < src.walls.Count; i++)
                {
                    CellData w = src.walls[i];
                    if (w != null)
                    {
                        dst.walls.Add(new CellData { r = w.r, c = w.c });
                    }
                }
            }

            if (src.holes != null)
            {
                for (int i = 0; i < src.holes.Count; i++)
                {
                    HoleData h = src.holes[i];
                    if (h != null)
                    {
                        HoleData copy = new HoleData
                        {
                            r = h.r,
                            c = h.c,
                            kind = h.kind,
                            frozen = h.frozen,
                            colors = h.colors != null ? new List<string>(h.colors) : new List<string>(),
                        };
                        dst.holes.Add(copy);
                    }
                }
            }

            if (src.geckos != null)
            {
                for (int i = 0; i < src.geckos.Count; i++)
                {
                    GeckoData g = src.geckos[i];
                    if (g == null)
                    {
                        continue;
                    }

                    GeckoData copy = new GeckoData
                    {
                        cells = new List<CellData>(),
                        segs = new List<SegmentData>(),
                        frozen = g.frozen,
                        lockColor = g.lockColor ?? string.Empty,
                        keyColor = g.keyColor ?? string.Empty,
                        hidden = g.hidden,
                        inner = new List<InnerLayerData>(),
                    };

                    if (g.cells != null)
                    {
                        for (int j = 0; j < g.cells.Count; j++)
                        {
                            CellData c = g.cells[j];
                            if (c != null)
                            {
                                copy.cells.Add(new CellData { r = c.r, c = c.c });
                            }
                        }
                    }

                    if (g.segs != null)
                    {
                        for (int j = 0; j < g.segs.Count; j++)
                        {
                            SegmentData s = g.segs[j];
                            if (s != null)
                            {
                                copy.segs.Add(new SegmentData
                                {
                                    color = s.color,
                                    value = s.value,
                                    len = s.len,
                                });
                            }
                        }
                    }

                    if (g.inner != null)
                    {
                        for (int j = 0; j < g.inner.Count; j++)
                        {
                            InnerLayerData layer = g.inner[j];
                            if (layer != null)
                            {
                                copy.inner.Add(new InnerLayerData
                                {
                                    color = layer.color,
                                    value = layer.value,
                                });
                            }
                        }
                    }

                    dst.geckos.Add(copy);
                }
            }

            if (src.objects != null)
            {
                for (int i = 0; i < src.objects.Count; i++)
                {
                    ObjectData o = src.objects[i];
                    if (o == null)
                    {
                        continue;
                    }

                    ObjectData copy = new ObjectData
                    {
                        type = o.type,
                        cells = new List<CellData>(),
                        n = o.n,
                        spec = o.spec != null
                            ? new SpawnSpec
                            {
                                color = o.spec.color,
                                value = o.spec.value,
                                len = o.spec.len,
                            }
                            : null,
                    };

                    if (o.cells != null)
                    {
                        for (int j = 0; j < o.cells.Count; j++)
                        {
                            CellData c = o.cells[j];
                            if (c != null)
                            {
                                copy.cells.Add(new CellData { r = c.r, c = c.c });
                            }
                        }
                    }

                    dst.objects.Add(copy);
                }
            }

            if (src.floors != null)
            {
                for (int i = 0; i < src.floors.Count; i++)
                {
                    FloorData f = src.floors[i];
                    if (f != null)
                    {
                        dst.floors.Add(new FloorData
                        {
                            r = f.r,
                            c = f.c,
                            color = f.color,
                        });
                    }
                }
            }

            return dst;
        }

        /// <summary>Tạo bản sao sâu thuần C# của <see cref="LevelData"/>.</summary>
        public static LevelData CloneLevel(LevelData src)
        {
            if (src == null)
            {
                return null;
            }

            LevelData dst = new LevelData
            {
                id = src.id,
                pictureId = src.pictureId,
                hard = src.hard,
                traySlots = src.traySlots,
                introMechanics = src.introMechanics != null
                    ? new List<string>(src.introMechanics)
                    : new List<string>(),
                tutorial = new List<TutorialStepData>(),
                board = CloneBoard(src.board),
                phases = new List<BoardData>(),
            };

            if (src.phases != null)
            {
                for (int i = 0; i < src.phases.Count; i++)
                {
                    dst.phases.Add(CloneBoard(src.phases[i]));
                }
            }

            if (src.tutorial != null)
            {
                for (int i = 0; i < src.tutorial.Count; i++)
                {
                    TutorialStepData step = src.tutorial[i];
                    if (step != null)
                    {
                        dst.tutorial.Add(new TutorialStepData
                        {
                            kind = step.kind,
                            gecko = step.gecko,
                            message = step.message,
                            highlightColor = step.highlightColor,
                            duration = step.duration,
                        });
                    }
                }
            }

            return dst;
        }

        /// <summary>Đảm bảo mọi danh sách con của <see cref="BoardData"/> không bị null.</summary>
        public static void EnsureBoardLists(BoardData board)
        {
            if (board == null)
            {
                return;
            }

            if (board.walls == null)
            {
                board.walls = new List<CellData>();
            }

            if (board.holes == null)
            {
                board.holes = new List<HoleData>();
            }

            if (board.geckos == null)
            {
                board.geckos = new List<GeckoData>();
            }

            if (board.objects == null)
            {
                board.objects = new List<ObjectData>();
            }

            if (board.floors == null)
            {
                board.floors = new List<FloorData>();
            }
        }

        /// <summary>Kiểm tra hai ô có kề nhau theo 4 hướng hay không.</summary>
        public static bool AreAdjacent4(Cell a, Cell b)
        {
            int dr = a.R - b.R;
            int dc = a.C - b.C;
            if (dr < 0)
            {
                dr = -dr;
            }

            if (dc < 0)
            {
                dc = -dc;
            }

            return dr + dc == 1;
        }

        /// <summary>Kiểm tra ô có trống trên <see cref="BoardData"/> (không tường, lỗ, tắc kè, vật thể).</summary>
        public static bool IsCellEmpty(BoardData board, Cell cell)
        {
            if (board == null || cell.R < 0 || cell.R >= board.rows || cell.C < 0 || cell.C >= board.cols)
            {
                return false;
            }

            return !IsWallOrHole(board, cell) && !HasGeckoOrObject(board, cell);
        }

        /// <summary>Kiểm tra ô có đang là tường hoặc lỗ trên <see cref="BoardData"/> hay không.</summary>
        public static bool IsWallOrHole(BoardData board, Cell cell)
        {
            if (board == null)
            {
                return false;
            }

            if (board.walls != null)
            {
                for (int i = 0; i < board.walls.Count; i++)
                {
                    CellData w = board.walls[i];
                    if (w != null && w.r == cell.R && w.c == cell.C)
                    {
                        return true;
                    }
                }
            }

            if (board.holes != null)
            {
                for (int i = 0; i < board.holes.Count; i++)
                {
                    HoleData h = board.holes[i];
                    if (h != null && h.r == cell.R && h.c == cell.C)
                    {
                        return true;
                    }
                }
            }

            return false;
        }

        private static bool HasGeckoOrObject(BoardData board, Cell cell)
        {
            if (board.geckos != null)
            {
                for (int i = 0; i < board.geckos.Count; i++)
                {
                    GeckoData g = board.geckos[i];
                    if (g == null || g.cells == null)
                    {
                        continue;
                    }

                    for (int j = 0; j < g.cells.Count; j++)
                    {
                        CellData c = g.cells[j];
                        if (c != null && c.r == cell.R && c.c == cell.C)
                        {
                            return true;
                        }
                    }
                }
            }

            if (board.objects != null)
            {
                for (int i = 0; i < board.objects.Count; i++)
                {
                    ObjectData o = board.objects[i];
                    if (o == null || o.cells == null)
                    {
                        continue;
                    }

                    for (int j = 0; j < o.cells.Count; j++)
                    {
                        CellData c = o.cells[j];
                        if (c != null && c.r == cell.R && c.c == cell.C)
                        {
                            return true;
                        }
                    }
                }
            }

            return false;
        }

        /// <summary>Đếm số ô khay đang bị chiếm hiện tại.</summary>
        public static int CountOccupiedSlots(TrayModel tray)
        {
            if (tray == null)
            {
                return 0;
            }

            int occupied = 0;
            IReadOnlyList<TraySlot> slots = tray.Slots;
            for (int i = 0; i < slots.Count; i++)
            {
                if (slots[i].IsOccupied)
                {
                    occupied++;
                }
            }

            return occupied;
        }

        /// <summary>Lấy khóa màu (1 ký tự) từ chỉ số bảng màu tranh.</summary>
        public static string GetColorKey(PictureData picture, int colorIndex)
        {
            if (picture != null
                && picture.palette != null
                && colorIndex >= 0
                && colorIndex < picture.palette.Count
                && picture.palette[colorIndex] != null
                && !string.IsNullOrEmpty(picture.palette[colorIndex].key))
            {
                return picture.palette[colorIndex].key;
            }

            return string.Empty;
        }

        /// <summary>
        /// Phát lại lời giải trên <see cref="BoardModel"/> (bỏ qua giới hạn khay) để ghi lại đường đi,
        /// lỗ được dùng và màu đầu mút ở từng bước. Dùng cho <see cref="MechanicPlacer"/>.
        /// </summary>
        public static bool TraceSolutionPaths(
            LevelData level,
            PictureData picture,
            IReadOnlyList<int> order,
            out List<ExitStepTrace> traces,
            out string error)
        {
            traces = new List<ExitStepTrace>();
            error = string.Empty;

            if (level == null || picture == null || order == null)
            {
                error = "Thiếu dữ liệu level, picture hoặc solutionOrder để truy vết đường ra.";
                return false;
            }

            BoardModel board;
            try
            {
                board = LevelBuilder.BuildBoard(level, picture);
            }
            catch (Exception ex)
            {
                error = $"Không dựng được bảng để truy vết: {ex.Message}";
                return false;
            }

            List<ExitMove> exits = new List<ExitMove>();
            int phase = 0;
            for (int step = 0; step < order.Count; step++)
            {
                // Bảng hết tắc kè mà còn phase sau: dựng bảng phase kế.
                if (board.AllGeckosGone && phase + 1 < level.PhaseCount)
                {
                    try
                    {
                        board = LevelBuilder.BuildBoard(level.ForPhase(++phase), picture);
                    }
                    catch (Exception ex)
                    {
                        error = $"Không dựng được phase {phase + 1} để truy vết: {ex.Message}";
                        return false;
                    }
                }

                int geckoId = order[step];
                MoveFinder.FindExits(board, exits, true);

                ExitMove found = null;
                for (int i = 0; i < exits.Count; i++)
                {
                    if (exits[i].GeckoId == geckoId)
                    {
                        found = exits[i];
                        break;
                    }
                }

                if (found == null)
                {
                    error = $"Không tìm thấy đường ra cho tắc kè #{geckoId} ở bước {step}.";
                    return false;
                }

                List<Cell> pathCells = new List<Cell>();
                if (found.Path != null && found.Path.Count > 1)
                {
                    // Bỏ bước cuối cùng vì bước cuối là bước chui vào ô lỗ.
                    for (int i = 0; i < found.Path.Count - 1; i++)
                    {
                        pathCells.Add(found.Path[i].Target);
                    }
                }

                traces.Add(new ExitStepTrace
                {
                    TurnIndex = step,
                    GeckoId = found.GeckoId,
                    HoleId = found.HoleId,
                    ColorIndex = found.Color,
                    ColorKey = GetColorKey(picture, found.Color),
                    End = found.End,
                    PathCells = pathCells,
                });

                if (!MoveFinder.Apply(board, found))
                {
                    error = $"Không áp dụng được nước ra cho tắc kè #{geckoId} ở bước {step}.";
                    return false;
                }
            }

            return true;
        }

        /// <summary>Xáo trộn danh sách tại chỗ tất định theo <paramref name="rng"/> (Fisher-Yates).</summary>
        public static void Shuffle<T>(IList<T> list, Random rng)
        {
            for (int i = list.Count - 1; i > 0; i--)
            {
                int j = rng.Next(i + 1);
                T tmp = list[i];
                list[i] = list[j];
                list[j] = tmp;
            }
        }
    }
}
