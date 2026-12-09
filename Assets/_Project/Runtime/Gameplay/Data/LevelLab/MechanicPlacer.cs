using System;
using System.Collections.Generic;

namespace SnackyGo.Features.Gameplay
{
    /// <summary>
    /// Bộ gắn cơ chế an toàn theo lời giải <c>solutionOrder</c> (T-024):
    /// mỗi hàm kiểm tra điều kiện lượt / đường ra / bất biến màu, áp dụng cơ chế,
    /// sau đó chạy <see cref="LevelValidator"/> và <see cref="LevelPlaytester.Verify"/>;
    /// nếu thất bại thì hoàn tác toàn bộ thay đổi và trả kết quả lỗi rõ ràng.
    /// </summary>
    public static class MechanicPlacer
    {
        private const int MaxFrozenTurns = 9;
        private const int MaxHiddenTurns = 9;
        private const int MaxSpawnerLen = 9;

        private sealed class Snapshot
        {
            public BoardData Board;
            public List<string> IntroMechanics;
            public List<TutorialStepData> Tutorial;
            public List<int> Order;
        }

        /// <summary>
        /// Đóng băng tắc kè <paramref name="geckoIndex"/> với số lượt <paramref name="n"/>
        /// (yêu cầu <c>1 &lt;= n &lt;= số con ra trước con này</c>).
        /// </summary>
        public static PlaceResult AddFrozenGecko(
            LevelData level,
            PictureData picture,
            List<int> solutionOrder,
            int geckoIndex,
            int n)
        {
            if (!ValidateBasicInputs(level, picture, solutionOrder, out string basicErr))
            {
                return PlaceResult.Fail(basicErr);
            }

            BoardData board = level.board;
            if (geckoIndex < 0 || geckoIndex >= board.geckos.Count)
            {
                return PlaceResult.Fail($"Chỉ số tắc kè {geckoIndex} nằm ngoài phạm vi 0..{board.geckos.Count - 1}.");
            }

            if (n < 1 || n > MaxFrozenTurns)
            {
                return PlaceResult.Fail($"Số lượt đóng băng tắc kè ({n}) phải nằm trong 1..{MaxFrozenTurns}.");
            }

            int firstTurn = solutionOrder.IndexOf(geckoIndex);
            if (firstTurn < 0)
            {
                return PlaceResult.Fail($"Tắc kè #{geckoIndex} không có trong solutionOrder.");
            }

            if (n > firstTurn)
            {
                return PlaceResult.Fail($"Không thể đặt băng n={n} cho tắc kè #{geckoIndex} vì chỉ có {firstTurn} con ra trước.");
            }

            Snapshot snap = CaptureSnapshot(level, solutionOrder);
            board.geckos[geckoIndex].frozen = n;
            return CommitOrRollback(level, picture, solutionOrder, snap, $"Băng tắc kè #{geckoIndex} (n={n})");
        }

        /// <summary>
        /// Đóng băng lỗ <paramref name="holeIndex"/> với số lượt <paramref name="n"/>
        /// (yêu cầu <c>1 &lt;= n &lt;= số con ra trước lần đầu dùng lỗ này</c>).
        /// </summary>
        public static PlaceResult AddFrozenHole(
            LevelData level,
            PictureData picture,
            List<int> solutionOrder,
            int holeIndex,
            int n)
        {
            if (!ValidateBasicInputs(level, picture, solutionOrder, out string basicErr))
            {
                return PlaceResult.Fail(basicErr);
            }

            BoardData board = level.board;
            if (holeIndex < 0 || holeIndex >= board.holes.Count)
            {
                return PlaceResult.Fail($"Chỉ số lỗ {holeIndex} nằm ngoài phạm vi 0..{board.holes.Count - 1}.");
            }

            if (n < 1 || n > MaxFrozenTurns)
            {
                return PlaceResult.Fail($"Số lượt đóng băng lỗ ({n}) phải nằm trong 1..{MaxFrozenTurns}.");
            }

            if (!LevelLabUtility.TraceSolutionPaths(level, picture, solutionOrder, out List<ExitStepTrace> traces, out string traceErr))
            {
                return PlaceResult.Fail(traceErr);
            }

            int firstUseTurn = -1;
            for (int i = 0; i < traces.Count; i++)
            {
                if (traces[i].HoleId == holeIndex)
                {
                    firstUseTurn = traces[i].TurnIndex;
                    break;
                }
            }

            if (firstUseTurn < 0)
            {
                return PlaceResult.Fail($"Lỗ #{holeIndex} không được dùng trong solutionOrder.");
            }

            if (n > firstUseTurn)
            {
                return PlaceResult.Fail($"Không thể đặt băng n={n} cho lỗ #{holeIndex} vì lỗ được dùng ở lượt {firstUseTurn}.");
            }

            Snapshot snap = CaptureSnapshot(level, solutionOrder);
            board.holes[holeIndex].frozen = n;
            return CommitOrRollback(level, picture, solutionOrder, snap, $"Băng lỗ #{holeIndex} (n={n})");
        }

        /// <summary>
        /// Đặt đá có số (<see cref="MechanicKeys.Rock"/>) tại ô trống <paramref name="cell"/> với số lượt <paramref name="n"/>:
        /// kiểm tra bằng đường ra đã lưu để đá không chặn bất kỳ con nào ra trước lượt <paramref name="n"/>.
        /// </summary>
        public static PlaceResult AddRock(
            LevelData level,
            PictureData picture,
            List<int> solutionOrder,
            Cell cell,
            int n)
        {
            if (!ValidateBasicInputs(level, picture, solutionOrder, out string basicErr))
            {
                return PlaceResult.Fail(basicErr);
            }

            BoardData board = level.board;
            if (n < 1)
            {
                return PlaceResult.Fail($"Số lượt đá ({n}) phải >= 1.");
            }

            if (!LevelLabUtility.IsCellEmpty(board, cell))
            {
                return PlaceResult.Fail($"Ô {cell} không trống để đặt đá.");
            }

            if (!LevelLabUtility.TraceSolutionPaths(level, picture, solutionOrder, out List<ExitStepTrace> traces, out string traceErr))
            {
                return PlaceResult.Fail(traceErr);
            }

            // Đá có số n sẽ vỡ sau đúng n lượt (sau khi bước 0..n-1 đã ra). Do đó không được nằm trên đường của bước < n.
            for (int i = 0; i < traces.Count && i < n; i++)
            {
                if (ContainsCell(traces[i].PathCells, cell))
                {
                    return PlaceResult.Fail($"Ô {cell} chặn đường của bước {i} (tắc kè #{traces[i].GeckoId}, ra trước lượt {n}).");
                }
            }

            if (LevelLabUtility.TryGetMeta(level, out DraftMeta meta) && meta.ExitPathsByGecko != null)
            {
                for (int step = 0; step < solutionOrder.Count && step < n; step++)
                {
                    int gIdx = solutionOrder[step];
                    if (gIdx >= 0 && gIdx < meta.ExitPathsByGecko.Count && ContainsCell(meta.ExitPathsByGecko[gIdx], cell))
                    {
                        return PlaceResult.Fail($"Ô {cell} nằm trên đường ra gốc của tắc kè #{gIdx} (bước {step} < {n}).");
                    }
                }
            }

            Snapshot snap = CaptureSnapshot(level, solutionOrder);
            board.objects.Add(new ObjectData
            {
                type = MechanicKeys.Rock,
                cells = new List<CellData> { new CellData { r = cell.R, c = cell.C } },
                n = n,
            });

            return CommitOrRollback(level, picture, solutionOrder, snap, $"Đá tại {cell} (n={n})");
        }

        /// <summary>
        /// Gắn khóa màu <paramref name="color"/> lên tắc kè <paramref name="lockedIdx"/>
        /// và gắn chìa cùng màu lên các tắc kè <paramref name="keyIdxs"/> (mọi con mang chìa phải ra trước con bị khóa).
        /// </summary>
        public static PlaceResult AddLockKey(
            LevelData level,
            PictureData picture,
            List<int> solutionOrder,
            int lockedIdx,
            IReadOnlyList<int> keyIdxs,
            string color)
        {
            if (!ValidateBasicInputs(level, picture, solutionOrder, out string basicErr))
            {
                return PlaceResult.Fail(basicErr);
            }

            if (!MechanicKeys.IsValidLockColor(color))
            {
                return PlaceResult.Fail($"Màu khóa/chìa '{color}' không hợp lệ (chỉ nhận gold / silver / bronze).");
            }

            BoardData board = level.board;
            if (lockedIdx < 0 || lockedIdx >= board.geckos.Count)
            {
                return PlaceResult.Fail($"Chỉ số tắc kè bị khóa {lockedIdx} không hợp lệ.");
            }

            if (keyIdxs == null || keyIdxs.Count == 0)
            {
                return PlaceResult.Fail("Cần ít nhất 1 tắc kè mang chìa.");
            }

            int lockedTurn = solutionOrder.IndexOf(lockedIdx);
            if (lockedTurn < 1)
            {
                return PlaceResult.Fail($"Tắc kè bị khóa #{lockedIdx} phải ra sau ít nhất 1 con khác (lượt hiện tại: {lockedTurn}).");
            }

            if (board.geckos[lockedIdx].keyColor == color)
            {
                return PlaceResult.Fail($"Tắc kè #{lockedIdx} đang mang chìa màu '{color}', không thể tự khóa mình.");
            }

            for (int i = 0; i < keyIdxs.Count; i++)
            {
                int keyIdx = keyIdxs[i];
                if (keyIdx < 0 || keyIdx >= board.geckos.Count)
                {
                    return PlaceResult.Fail($"Chỉ số tắc kè mang chìa {keyIdx} không hợp lệ.");
                }

                if (keyIdx == lockedIdx)
                {
                    return PlaceResult.Fail($"Tắc kè #{keyIdx} không thể vừa bị khóa vừa mang chìa cùng màu.");
                }

                if (board.geckos[keyIdx].lockColor == color)
                {
                    return PlaceResult.Fail($"Tắc kè #{keyIdx} đang bị khóa bằng màu '{color}'.");
                }

                int keyTurn = solutionOrder.IndexOf(keyIdx);
                if (keyTurn < 0 || keyTurn >= lockedTurn)
                {
                    return PlaceResult.Fail($"Tắc kè mang chìa #{keyIdx} (lượt {keyTurn}) phải ra trước con bị khóa #{lockedIdx} (lượt {lockedTurn}).");
                }
            }

            // Kiểm tra mọi con khác đã mang sẵn chìa cùng màu từ trước cũng phải ra trước con bị khóa.
            for (int i = 0; i < board.geckos.Count; i++)
            {
                if (board.geckos[i] != null && board.geckos[i].keyColor == color)
                {
                    int existingKeyTurn = solutionOrder.IndexOf(i);
                    if (existingKeyTurn < 0 || existingKeyTurn >= lockedTurn)
                    {
                        return PlaceResult.Fail($"Tắc kè #{i} đang có sẵn chìa màu '{color}' ra ở lượt {existingKeyTurn} >= lượt con bị khóa ({lockedTurn}).");
                    }
                }
            }

            Snapshot snap = CaptureSnapshot(level, solutionOrder);
            board.geckos[lockedIdx].lockColor = color;
            for (int i = 0; i < keyIdxs.Count; i++)
            {
                board.geckos[keyIdxs[i]].keyColor = color;
            }

            return CommitOrRollback(level, picture, solutionOrder, snap, $"Khóa/chìa '{color}' (khóa #{lockedIdx}, {keyIdxs.Count} chìa)");
        }

        /// <summary>
        /// Đặt lỗ nhả tắc kè (<see cref="MechanicKeys.Spawner"/>) tại ô trống <paramref name="cell"/>:
        /// trích <paramref name="value"/> từ một tắc kè cùng màu để giữ bất biến màu,
        /// bổ sung màu vào hàng đợi một lỗ thường phù hợp và thêm con được nhả vào cuối <paramref name="solutionOrder"/>.
        /// </summary>
        public static PlaceResult AddSpawner(
            LevelData level,
            PictureData picture,
            List<int> solutionOrder,
            Cell cell,
            int n,
            string color,
            int value,
            int len)
        {
            if (!ValidateBasicInputs(level, picture, solutionOrder, out string basicErr))
            {
                return PlaceResult.Fail(basicErr);
            }

            BoardData board = level.board;
            if (!LevelLabUtility.IsCellEmpty(board, cell))
            {
                return PlaceResult.Fail($"Ô {cell} không trống để đặt lỗ nhả.");
            }

            if (n < 0)
            {
                return PlaceResult.Fail($"Số lượt chờ của lỗ nhả ({n}) phải >= 0.");
            }

            if (string.IsNullOrEmpty(color) || color.Length != 1 || picture.PaletteIndexOf(color[0]) < 0)
            {
                return PlaceResult.Fail($"Khóa màu '{color}' không tồn tại trong bảng màu tranh.");
            }

            if (value < 1)
            {
                return PlaceResult.Fail($"Giá trị pixel của tắc kè nhả ({value}) phải >= 1.");
            }

            if (len < 1 || len > MaxSpawnerLen)
            {
                return PlaceResult.Fail($"Độ dài thân tắc kè nhả ({len}) phải trong 1..{MaxSpawnerLen}.");
            }

            if (!TryFindDonorSegment(board, color, value, -1, out int donorGeckoIdx, out int donorSegIdx))
            {
                return PlaceResult.Fail($"Không có tắc kè nào màu '{color}' có giá trị > {value} để trích cho lỗ nhả.");
            }

            int targetHoleIdx = FindNormalHoleForAppending(board, color);
            if (targetHoleIdx < 0)
            {
                return PlaceResult.Fail("Không có lỗ thường (normal) nào để nhận tắc kè được nhả ra.");
            }

            int existingSpawners = CountSpawners(board);
            int spawnedGeckoId = board.geckos.Count + existingSpawners;

            Snapshot snap = CaptureSnapshot(level, solutionOrder);
            board.geckos[donorGeckoIdx].segs[donorSegIdx].value -= value;
            board.holes[targetHoleIdx].colors.Add(color);
            board.objects.Add(new ObjectData
            {
                type = MechanicKeys.Spawner,
                cells = new List<CellData> { new CellData { r = cell.R, c = cell.C } },
                n = n,
                spec = new SpawnSpec
                {
                    color = color,
                    value = value,
                    len = len,
                },
            });
            solutionOrder.Add(spawnedGeckoId);

            return CommitOrRollback(level, picture, solutionOrder, snap, $"Lỗ nhả tại {cell} (n={n}, {color}:{value}, len={len})");
        }

        /// <summary>
        /// Gắn cơ chế giấu màu (<see cref="MechanicKeys.HiddenColor"/>) lên tắc kè <paramref name="geckoIndex"/>
        /// với số lượt <paramref name="n"/> (tương tự băng tắc kè: <c>1 &lt;= n &lt;= số con ra trước</c>).
        /// </summary>
        public static PlaceResult AddHidden(
            LevelData level,
            PictureData picture,
            List<int> solutionOrder,
            int geckoIndex,
            int n)
        {
            if (!ValidateBasicInputs(level, picture, solutionOrder, out string basicErr))
            {
                return PlaceResult.Fail(basicErr);
            }

            BoardData board = level.board;
            if (geckoIndex < 0 || geckoIndex >= board.geckos.Count)
            {
                return PlaceResult.Fail($"Chỉ số tắc kè {geckoIndex} nằm ngoài phạm vi 0..{board.geckos.Count - 1}.");
            }

            if (n < 1 || n > MaxHiddenTurns)
            {
                return PlaceResult.Fail($"Số lượt giấu màu ({n}) phải nằm trong 1..{MaxHiddenTurns}.");
            }

            int firstTurn = solutionOrder.IndexOf(geckoIndex);
            if (firstTurn < 0)
            {
                return PlaceResult.Fail($"Tắc kè #{geckoIndex} không có trong solutionOrder.");
            }

            if (n > firstTurn)
            {
                return PlaceResult.Fail($"Không thể đặt giấu màu n={n} cho tắc kè #{geckoIndex} vì chỉ có {firstTurn} con ra trước.");
            }

            Snapshot snap = CaptureSnapshot(level, solutionOrder);
            board.geckos[geckoIndex].hidden = n;
            return CommitOrRollback(level, picture, solutionOrder, snap, $"Giấu màu tắc kè #{geckoIndex} (n={n})");
        }

        /// <summary>
        /// Gắn cơ chế tắc kè lồng nhau (<see cref="MechanicKeys.Nested"/>) cho tắc kè <paramref name="geckoIndex"/>:
        /// trích <paramref name="innerValue"/> từ một tắc kè cùng màu <paramref name="innerColor"/> để giữ bất biến,
        /// chèn <paramref name="innerColor"/> vào hàng đợi lỗ ngay sau lớp ngoài và chèn lượt ra của lớp trong ngay sau lớp ngoài.
        /// </summary>
        public static PlaceResult AddNested(
            LevelData level,
            PictureData picture,
            List<int> solutionOrder,
            int geckoIndex,
            string innerColor,
            int innerValue)
        {
            if (!ValidateBasicInputs(level, picture, solutionOrder, out string basicErr))
            {
                return PlaceResult.Fail(basicErr);
            }

            BoardData board = level.board;
            if (geckoIndex < 0 || geckoIndex >= board.geckos.Count)
            {
                return PlaceResult.Fail($"Chỉ số tắc kè {geckoIndex} nằm ngoài phạm vi 0..{board.geckos.Count - 1}.");
            }

            if (string.IsNullOrEmpty(innerColor) || innerColor.Length != 1 || picture.PaletteIndexOf(innerColor[0]) < 0)
            {
                return PlaceResult.Fail($"Khóa màu lớp trong '{innerColor}' không có trong bảng màu tranh.");
            }

            if (innerValue < 1)
            {
                return PlaceResult.Fail($"Giá trị lớp trong ({innerValue}) phải >= 1.");
            }

            if (!TryFindDonorSegment(board, innerColor, innerValue, geckoIndex, out int donorGeckoIdx, out int donorSegIdx)
                && !TryFindDonorSegment(board, innerColor, innerValue, -1, out donorGeckoIdx, out donorSegIdx))
            {
                return PlaceResult.Fail($"Không có tắc kè nào màu '{innerColor}' có giá trị > {innerValue} để trích cho lớp trong.");
            }

            if (!LevelLabUtility.TraceSolutionPaths(level, picture, solutionOrder, out List<ExitStepTrace> traces, out string traceErr))
            {
                return PlaceResult.Fail(traceErr);
            }

            int lastStep = -1;
            for (int i = traces.Count - 1; i >= 0; i--)
            {
                if (traces[i].GeckoId == geckoIndex)
                {
                    lastStep = i;
                    break;
                }
            }

            if (lastStep < 0)
            {
                return PlaceResult.Fail($"Tắc kè #{geckoIndex} không xuất hiện trong lời giải.");
            }

            int holeId = traces[lastStep].HoleId;
            if (holeId < 0 || holeId >= board.holes.Count)
            {
                return PlaceResult.Fail($"Không xác định được lỗ ra của tắc kè #{geckoIndex}.");
            }

            HoleData hole = board.holes[holeId];
            if (hole.kind == "perm")
            {
                return PlaceResult.Fail($"Lỗ #{holeId} là lỗ vĩnh viễn, không thể thêm màu lớp trong vào hàng đợi.");
            }

            // Đếm số lần lỗ này đã được dùng tính tới hết bước lastStep để chèn innerColor đúng ngay sau lớp ngoài.
            int usesThroughLast = 0;
            for (int i = 0; i <= lastStep; i++)
            {
                if (traces[i].HoleId == holeId)
                {
                    usesThroughLast++;
                }
            }

            Snapshot snap = CaptureSnapshot(level, solutionOrder);
            board.geckos[donorGeckoIdx].segs[donorSegIdx].value -= innerValue;

            GeckoData targetGecko = board.geckos[geckoIndex];
            if (targetGecko.inner == null)
            {
                targetGecko.inner = new List<InnerLayerData>();
            }

            targetGecko.inner.Add(new InnerLayerData
            {
                color = innerColor,
                value = innerValue,
            });

            int insertQueueIdx = usesThroughLast <= hole.colors.Count ? usesThroughLast : hole.colors.Count;
            hole.colors.Insert(insertQueueIdx, innerColor);
            solutionOrder.Insert(lastStep + 1, geckoIndex);

            return CommitOrRollback(level, picture, solutionOrder, snap, $"Lồng nhau trên tắc kè #{geckoIndex} (lớp trong {innerColor}:{innerValue})");
        }

        /// <summary>
        /// Đặt sàn màu (<see cref="MechanicKeys.ColorFloor"/>) màu <paramref name="color"/> lên danh sách ô <paramref name="cells"/>:
        /// chỉ cho phép đặt lên các ô không phải tường/lỗ và mọi con đi qua ô đó theo lời giải đều cùng màu <paramref name="color"/>.
        /// </summary>
        public static PlaceResult AddColorFloor(
            LevelData level,
            PictureData picture,
            List<int> solutionOrder,
            IReadOnlyList<Cell> cells,
            string color)
        {
            if (!ValidateBasicInputs(level, picture, solutionOrder, out string basicErr))
            {
                return PlaceResult.Fail(basicErr);
            }

            if (cells == null || cells.Count == 0)
            {
                return PlaceResult.Fail("Danh sách ô sàn màu không được rỗng.");
            }

            if (string.IsNullOrEmpty(color) || color.Length != 1 || picture.PaletteIndexOf(color[0]) < 0)
            {
                return PlaceResult.Fail($"Khóa màu sàn '{color}' không có trong bảng màu tranh.");
            }

            if (!LevelLabUtility.TraceSolutionPaths(level, picture, solutionOrder, out List<ExitStepTrace> traces, out string traceErr))
            {
                return PlaceResult.Fail(traceErr);
            }

            BoardData board = level.board;
            HashSet<Cell> existingFloors = new HashSet<Cell>();
            for (int i = 0; i < board.floors.Count; i++)
            {
                FloorData f = board.floors[i];
                if (f != null)
                {
                    existingFloors.Add(new Cell(f.r, f.c));
                }
            }

            HashSet<Cell> pending = new HashSet<Cell>();
            for (int i = 0; i < cells.Count; i++)
            {
                Cell cell = cells[i];
                if (cell.R < 0 || cell.R >= board.rows || cell.C < 0 || cell.C >= board.cols)
                {
                    return PlaceResult.Fail($"Ô sàn màu {cell} nằm ngoài biên bảng.");
                }

                if (LevelLabUtility.IsWallOrHole(board, cell))
                {
                    return PlaceResult.Fail($"Ô sàn màu {cell} không được đặt đè lên tường hoặc lỗ.");
                }

                if (existingFloors.Contains(cell) || !pending.Add(cell))
                {
                    return PlaceResult.Fail($"Ô sàn màu {cell} bị trùng với một ô sàn màu khác.");
                }

                for (int t = 0; t < traces.Count; t++)
                {
                    if (ContainsCell(traces[t].PathCells, cell) && traces[t].ColorKey != color)
                    {
                        return PlaceResult.Fail(
                            $"Ô {cell} có tắc kè #{traces[t].GeckoId} màu '{traces[t].ColorKey}' đi qua, không khớp màu sàn '{color}'.");
                    }
                }
            }

            Snapshot snap = CaptureSnapshot(level, solutionOrder);
            for (int i = 0; i < cells.Count; i++)
            {
                board.floors.Add(new FloorData
                {
                    r = cells[i].R,
                    c = cells[i].C,
                    color = color,
                });
            }

            return CommitOrRollback(level, picture, solutionOrder, snap, $"Sàn màu '{color}' ({cells.Count} ô)");
        }

        /// <summary>
        /// Ghép hai tắc kè <paramref name="k1"/> và <paramref name="k2"/> thành một tắc kè dính nối đuôi nhiều đoạn
        /// (<see cref="MechanicKeys.Linked"/>) khi đuôi của <paramref name="k1"/> kề 4 hướng với đầu của <paramref name="k2"/>,
        /// đồng thời cập nhật lại chỉ số trong <paramref name="solutionOrder"/>.
        /// </summary>
        public static PlaceResult MakeLinked(
            LevelData level,
            PictureData picture,
            List<int> solutionOrder,
            int k1,
            int k2)
        {
            if (!ValidateBasicInputs(level, picture, solutionOrder, out string basicErr))
            {
                return PlaceResult.Fail(basicErr);
            }

            BoardData board = level.board;
            if (k1 == k2 || k1 < 0 || k1 >= board.geckos.Count || k2 < 0 || k2 >= board.geckos.Count)
            {
                return PlaceResult.Fail($"Cặp chỉ số tắc kè ({k1}, {k2}) không hợp lệ để ghép nối.");
            }

            GeckoData g1 = board.geckos[k1];
            GeckoData g2 = board.geckos[k2];
            if (g1 == null || g2 == null || g1.cells == null || g2.cells == null || g1.cells.Count == 0 || g2.cells.Count == 0)
            {
                return PlaceResult.Fail("Một trong hai tắc kè thiếu dữ liệu ô thân.");
            }

            if ((g1.inner != null && g1.inner.Count > 0) || (g2.inner != null && g2.inner.Count > 0))
            {
                return PlaceResult.Fail("Không ghép nối tắc kè đang có lớp lồng nhau.");
            }

            Cell tail1 = new Cell(g1.cells[g1.cells.Count - 1].r, g1.cells[g1.cells.Count - 1].c);
            Cell head2 = new Cell(g2.cells[0].r, g2.cells[0].c);
            if (!LevelLabUtility.AreAdjacent4(tail1, head2))
            {
                return PlaceResult.Fail($"Đuôi tắc kè #{k1} tại {tail1} không kề 4 hướng với đầu tắc kè #{k2} tại {head2}.");
            }

            Snapshot snap = CaptureSnapshot(level, solutionOrder);

            for (int i = 0; i < g2.cells.Count; i++)
            {
                g1.cells.Add(new CellData { r = g2.cells[i].r, c = g2.cells[i].c });
            }

            for (int i = 0; i < g2.segs.Count; i++)
            {
                g1.segs.Add(new SegmentData
                {
                    color = g2.segs[i].color,
                    value = g2.segs[i].value,
                    len = g2.segs[i].len,
                });
            }

            if (g2.frozen > g1.frozen)
            {
                g1.frozen = g2.frozen;
            }

            if (g2.hidden > g1.hidden)
            {
                g1.hidden = g2.hidden;
            }

            if (string.IsNullOrEmpty(g1.lockColor) && !string.IsNullOrEmpty(g2.lockColor))
            {
                g1.lockColor = g2.lockColor;
            }

            if (string.IsNullOrEmpty(g1.keyColor) && !string.IsNullOrEmpty(g2.keyColor))
            {
                g1.keyColor = g2.keyColor;
            }

            board.geckos.RemoveAt(k2);

            // Cập nhật solutionOrder: mọi k2 nhập về k1, sau đó các chỉ số > k2 giảm đi 1.
            for (int i = 0; i < solutionOrder.Count; i++)
            {
                int id = solutionOrder[i];
                if (id == k2)
                {
                    id = k1;
                }

                if (id > k2)
                {
                    id--;
                }

                solutionOrder[i] = id;
            }

            if (level.tutorial != null)
            {
                for (int i = 0; i < level.tutorial.Count; i++)
                {
                    TutorialStepData step = level.tutorial[i];
                    if (step != null && step.kind == TutorialStepKinds.Drag)
                    {
                        int id = step.gecko;
                        if (id == k2)
                        {
                            id = k1;
                        }

                        if (id > k2)
                        {
                            id--;
                        }

                        step.gecko = id;
                    }
                }
            }

            return CommitOrRollback(level, picture, solutionOrder, snap, $"Ghép nối tắc kè #{k1} + #{k2}");
        }

        // ---------- Hàm tiện ích tự chọn vị trí / mục tiêu an toàn (cho Editor & script) ----------

        /// <summary>Tự chọn một tắc kè phù hợp chưa đóng băng và gắn băng với số lượt <= <paramref name="maxN"/>.</summary>
        public static PlaceResult TryAddFrozenGecko(
            LevelData level,
            PictureData picture,
            List<int> solutionOrder,
            int maxN,
            Random rng)
        {
            if (!ValidateBasicInputs(level, picture, solutionOrder, out string err))
            {
                return PlaceResult.Fail(err);
            }

            int cap = ClampInt(maxN, 1, MaxFrozenTurns);
            List<int> candidates = new List<int>();
            for (int i = 0; i < level.board.geckos.Count; i++)
            {
                GeckoData g = level.board.geckos[i];
                if (g != null && g.frozen == 0 && solutionOrder.IndexOf(i) >= 1)
                {
                    candidates.Add(i);
                }
            }

            LevelLabUtility.Shuffle(candidates, rng ?? new Random(1));
            for (int i = 0; i < candidates.Count; i++)
            {
                int k = candidates[i];
                int turn = solutionOrder.IndexOf(k);
                int n = Math.Min(turn, cap);
                if (rng != null && n > 1)
                {
                    n = rng.Next(1, n + 1);
                }

                PlaceResult res = AddFrozenGecko(level, picture, solutionOrder, k, n);
                if (res.Ok)
                {
                    return res;
                }
            }

            return PlaceResult.Fail("Không tìm được tắc kè phù hợp để gắn đóng băng.");
        }

        /// <summary>Tự chọn một lỗ phù hợp chưa đóng băng và gắn băng với số lượt <= <paramref name="maxN"/>.</summary>
        public static PlaceResult TryAddFrozenHole(
            LevelData level,
            PictureData picture,
            List<int> solutionOrder,
            int maxN,
            Random rng)
        {
            if (!ValidateBasicInputs(level, picture, solutionOrder, out string err))
            {
                return PlaceResult.Fail(err);
            }

            if (!LevelLabUtility.TraceSolutionPaths(level, picture, solutionOrder, out List<ExitStepTrace> traces, out string traceErr))
            {
                return PlaceResult.Fail(traceErr);
            }

            int cap = ClampInt(maxN, 1, MaxFrozenTurns);
            Dictionary<int, int> firstUseByHole = new Dictionary<int, int>();
            for (int i = 0; i < traces.Count; i++)
            {
                int h = traces[i].HoleId;
                if (!firstUseByHole.ContainsKey(h))
                {
                    firstUseByHole[h] = traces[i].TurnIndex;
                }
            }

            List<int> candidates = new List<int>();
            foreach (KeyValuePair<int, int> pair in firstUseByHole)
            {
                int h = pair.Key;
                if (h >= 0 && h < level.board.holes.Count && level.board.holes[h].frozen == 0 && pair.Value >= 1)
                {
                    candidates.Add(h);
                }
            }

            LevelLabUtility.Shuffle(candidates, rng ?? new Random(1));
            for (int i = 0; i < candidates.Count; i++)
            {
                int h = candidates[i];
                int maxAllowed = Math.Min(firstUseByHole[h], cap);
                int n = rng != null && maxAllowed > 1 ? rng.Next(1, maxAllowed + 1) : maxAllowed;
                PlaceResult res = AddFrozenHole(level, picture, solutionOrder, h, n);
                if (res.Ok)
                {
                    return res;
                }
            }

            return PlaceResult.Fail("Không tìm được lỗ phù hợp để gắn đóng băng.");
        }

        /// <summary>Tự chọn một ô trống trên đường của tắc kè ra sau và đặt đá có số <= <paramref name="maxN"/>.</summary>
        public static PlaceResult TryAddRock(
            LevelData level,
            PictureData picture,
            List<int> solutionOrder,
            int maxN,
            Random rng)
        {
            if (!ValidateBasicInputs(level, picture, solutionOrder, out string err))
            {
                return PlaceResult.Fail(err);
            }

            if (!LevelLabUtility.TraceSolutionPaths(level, picture, solutionOrder, out List<ExitStepTrace> traces, out string traceErr))
            {
                return PlaceResult.Fail(traceErr);
            }

            Random localRng = rng ?? new Random(1);
            int cap = ClampInt(maxN, 1, Math.Max(1, traces.Count - 1));

            // Ưu tiên ô nằm trên đường của con ra sau (turn >= n) nhưng không nằm trên đường con ra trước (turn < n).
            for (int n = cap; n >= 1; n--)
            {
                HashSet<Cell> early = new HashSet<Cell>();
                for (int i = 0; i < traces.Count && i < n; i++)
                {
                    for (int c = 0; c < traces[i].PathCells.Count; c++)
                    {
                        early.Add(traces[i].PathCells[c]);
                    }
                }

                List<Cell> laterCells = new List<Cell>();
                HashSet<Cell> seen = new HashSet<Cell>();
                for (int i = n; i < traces.Count; i++)
                {
                    for (int c = 0; c < traces[i].PathCells.Count; c++)
                    {
                        Cell cell = traces[i].PathCells[c];
                        if (!early.Contains(cell) && LevelLabUtility.IsCellEmpty(level.board, cell) && seen.Add(cell))
                        {
                            laterCells.Add(cell);
                        }
                    }
                }

                LevelLabUtility.Shuffle(laterCells, localRng);
                for (int i = 0; i < laterCells.Count; i++)
                {
                    PlaceResult res = AddRock(level, picture, solutionOrder, laterCells[i], n);
                    if (res.Ok)
                    {
                        return res;
                    }
                }
            }

            // Dự phòng: bất kỳ ô trống nào không chặn đường của bước < 1.
            List<Cell> fallback = new List<Cell>();
            for (int r = 0; r < level.board.rows; r++)
            {
                for (int c = 0; c < level.board.cols; c++)
                {
                    Cell cell = new Cell(r, c);
                    if (LevelLabUtility.IsCellEmpty(level.board, cell))
                    {
                        fallback.Add(cell);
                    }
                }
            }

            LevelLabUtility.Shuffle(fallback, localRng);
            for (int i = 0; i < fallback.Count; i++)
            {
                PlaceResult res = AddRock(level, picture, solutionOrder, fallback[i], 1);
                if (res.Ok)
                {
                    return res;
                }
            }

            return PlaceResult.Fail("Không tìm được ô trống an toàn để đặt đá.");
        }

        /// <summary>Tự chọn một cặp khóa &amp; chìa hợp lệ theo <paramref name="solutionOrder"/>.</summary>
        public static PlaceResult TryAddLockKey(
            LevelData level,
            PictureData picture,
            List<int> solutionOrder,
            int keyCount,
            string color,
            Random rng)
        {
            if (!ValidateBasicInputs(level, picture, solutionOrder, out string err))
            {
                return PlaceResult.Fail(err);
            }

            Random localRng = rng ?? new Random(1);
            string lockColor = MechanicKeys.IsValidLockColor(color)
                ? color
                : MechanicKeys.LockColors[localRng.Next(MechanicKeys.LockColors.Length)];
            int desiredKeys = keyCount < 1 ? 1 : keyCount;

            List<int> lockedCandidates = new List<int>();
            for (int i = 0; i < level.board.geckos.Count; i++)
            {
                GeckoData g = level.board.geckos[i];
                if (g != null && string.IsNullOrEmpty(g.lockColor) && string.IsNullOrEmpty(g.keyColor) && solutionOrder.IndexOf(i) >= 1)
                {
                    lockedCandidates.Add(i);
                }
            }

            LevelLabUtility.Shuffle(lockedCandidates, localRng);
            for (int i = 0; i < lockedCandidates.Count; i++)
            {
                int lockedIdx = lockedCandidates[i];
                int lockedTurn = solutionOrder.IndexOf(lockedIdx);

                List<int> keyPool = new List<int>();
                for (int j = 0; j < level.board.geckos.Count; j++)
                {
                    if (j == lockedIdx)
                    {
                        continue;
                    }

                    GeckoData kg = level.board.geckos[j];
                    if (kg != null && string.IsNullOrEmpty(kg.keyColor) && kg.lockColor != lockColor)
                    {
                        int kt = solutionOrder.IndexOf(j);
                        if (kt >= 0 && kt < lockedTurn)
                        {
                            keyPool.Add(j);
                        }
                    }
                }

                if (keyPool.Count == 0)
                {
                    continue;
                }

                LevelLabUtility.Shuffle(keyPool, localRng);
                int take = Math.Min(desiredKeys, keyPool.Count);
                List<int> chosenKeys = new List<int>(take);
                for (int k = 0; k < take; k++)
                {
                    chosenKeys.Add(keyPool[k]);
                }

                PlaceResult res = AddLockKey(level, picture, solutionOrder, lockedIdx, chosenKeys, lockColor);
                if (res.Ok)
                {
                    return res;
                }
            }

            return PlaceResult.Fail($"Không tìm được cặp tắc kè phù hợp để gắn khóa/chìa màu '{lockColor}'.");
        }

        /// <summary>Tự chọn ô trống và tắc kè nguồn để đặt 1 lỗ nhả tắc kè an toàn.</summary>
        public static PlaceResult TryAddSpawner(
            LevelData level,
            PictureData picture,
            List<int> solutionOrder,
            int len,
            Random rng)
        {
            if (!ValidateBasicInputs(level, picture, solutionOrder, out string err))
            {
                return PlaceResult.Fail(err);
            }

            Random localRng = rng ?? new Random(1);
            int spawnLen = ClampInt(len, 1, MaxSpawnerLen);

            // Chọn màu từ tắc kè có giá trị lớn nhất để tách giá trị dễ dàng.
            List<string> donorColors = new List<string>();
            Dictionary<string, int> maxValByColor = new Dictionary<string, int>();
            for (int i = 0; i < level.board.geckos.Count; i++)
            {
                GeckoData g = level.board.geckos[i];
                if (g == null || g.segs == null)
                {
                    continue;
                }

                for (int s = 0; s < g.segs.Count; s++)
                {
                    SegmentData seg = g.segs[s];
                    if (seg != null && seg.value >= 2 && !string.IsNullOrEmpty(seg.color))
                    {
                        if (!maxValByColor.TryGetValue(seg.color, out int cur) || seg.value > cur)
                        {
                            maxValByColor[seg.color] = seg.value;
                        }
                    }
                }
            }

            foreach (KeyValuePair<string, int> pair in maxValByColor)
            {
                donorColors.Add(pair.Key);
            }

            if (donorColors.Count == 0)
            {
                return PlaceResult.Fail("Không có tắc kè nào đủ giá trị (>= 2) để trích cho lỗ nhả.");
            }

            // Ưu tiên trích từ màu của các con ra muộn (màu lõi) để không làm thiếu màu ngoài khi mở tranh.
            Dictionary<string, int> lastTurnByColor = new Dictionary<string, int>();
            for (int step = 0; step < solutionOrder.Count; step++)
            {
                int gid = solutionOrder[step];
                if (gid < 0 || gid >= level.board.geckos.Count)
                {
                    continue;
                }

                GeckoData g = level.board.geckos[gid];
                if (g == null || g.segs == null)
                {
                    continue;
                }

                for (int s = 0; s < g.segs.Count; s++)
                {
                    string cKey = g.segs[s] != null ? g.segs[s].color : null;
                    if (!string.IsNullOrEmpty(cKey))
                    {
                        lastTurnByColor[cKey] = step;
                    }
                }
            }

            donorColors.Sort((a, b) =>
            {
                int turnA = lastTurnByColor.TryGetValue(a, out int ta) ? ta : -1;
                int turnB = lastTurnByColor.TryGetValue(b, out int tb) ? tb : -1;
                int cmp = turnB.CompareTo(turnA);
                return cmp != 0 ? cmp : maxValByColor[b].CompareTo(maxValByColor[a]);
            });

            List<Cell> emptyCells = new List<Cell>();
            for (int r = 0; r < level.board.rows; r++)
            {
                for (int c = 0; c < level.board.cols; c++)
                {
                    Cell cell = new Cell(r, c);
                    if (LevelLabUtility.IsCellEmpty(level.board, cell))
                    {
                        emptyCells.Add(cell);
                    }
                }
            }

            LevelLabUtility.Shuffle(emptyCells, localRng);
            int turnN = solutionOrder.Count;

            for (int ci = 0; ci < donorColors.Count; ci++)
            {
                string col = donorColors[ci];
                int donorMax = maxValByColor[col];
                int spawnVal = Math.Max(1, Math.Min(donorMax - 1, donorMax / 3));

                for (int ei = 0; ei < emptyCells.Count; ei++)
                {
                    PlaceResult res = AddSpawner(level, picture, solutionOrder, emptyCells[ei], turnN, col, spawnVal, spawnLen);
                    if (res.Ok)
                    {
                        return res;
                    }
                }
            }

            return PlaceResult.Fail("Không tìm được ô trống an toàn để đặt lỗ nhả tắc kè.");
        }

        /// <summary>Tự chọn một tắc kè chưa giấu màu và gắn giấu màu với số lượt <= <paramref name="maxN"/>.</summary>
        public static PlaceResult TryAddHidden(
            LevelData level,
            PictureData picture,
            List<int> solutionOrder,
            int maxN,
            Random rng)
        {
            if (!ValidateBasicInputs(level, picture, solutionOrder, out string err))
            {
                return PlaceResult.Fail(err);
            }

            int cap = ClampInt(maxN, 1, MaxHiddenTurns);
            List<int> candidates = new List<int>();
            for (int i = 0; i < level.board.geckos.Count; i++)
            {
                GeckoData g = level.board.geckos[i];
                if (g != null && g.hidden == 0 && solutionOrder.IndexOf(i) >= 1)
                {
                    candidates.Add(i);
                }
            }

            LevelLabUtility.Shuffle(candidates, rng ?? new Random(1));
            for (int i = 0; i < candidates.Count; i++)
            {
                int k = candidates[i];
                int turn = solutionOrder.IndexOf(k);
                int maxAllowed = Math.Min(turn, cap);
                int n = rng != null && maxAllowed > 1 ? rng.Next(1, maxAllowed + 1) : maxAllowed;
                PlaceResult res = AddHidden(level, picture, solutionOrder, k, n);
                if (res.Ok)
                {
                    return res;
                }
            }

            return PlaceResult.Fail("Không tìm được tắc kè phù hợp để gắn giấu màu.");
        }

        /// <summary>Tự chọn một tắc kè và màu lõi phù hợp để gắn cơ chế lồng nhau.</summary>
        public static PlaceResult TryAddNested(
            LevelData level,
            PictureData picture,
            List<int> solutionOrder,
            Random rng)
        {
            if (!ValidateBasicInputs(level, picture, solutionOrder, out string err))
            {
                return PlaceResult.Fail(err);
            }

            Random localRng = rng ?? new Random(1);
            List<int> geckos = new List<int>();
            for (int i = 0; i < level.board.geckos.Count; i++)
            {
                GeckoData g = level.board.geckos[i];
                if (g != null && (g.inner == null || g.inner.Count == 0))
                {
                    geckos.Add(i);
                }
            }

            LevelLabUtility.Shuffle(geckos, localRng);

            // Gom các màu có nguồn >= 2 để trích giá trị cho lớp trong.
            Dictionary<string, int> maxValByColor = new Dictionary<string, int>();
            for (int i = 0; i < level.board.geckos.Count; i++)
            {
                GeckoData g = level.board.geckos[i];
                if (g == null || g.segs == null)
                {
                    continue;
                }

                for (int s = 0; s < g.segs.Count; s++)
                {
                    SegmentData seg = g.segs[s];
                    if (seg != null && seg.value >= 2 && !string.IsNullOrEmpty(seg.color))
                    {
                        if (!maxValByColor.TryGetValue(seg.color, out int cur) || seg.value > cur)
                        {
                            maxValByColor[seg.color] = seg.value;
                        }
                    }
                }
            }

            List<string> colors = new List<string>(maxValByColor.Keys);
            colors.Sort((a, b) => maxValByColor[b].CompareTo(maxValByColor[a]));

            // Thử ưu tiên màu lớp trong khác màu lớp ngoài trước, rồi mới tới cùng màu.
            for (int pass = 0; pass < 2; pass++)
            {
                for (int gi = 0; gi < geckos.Count; gi++)
                {
                    int k = geckos[gi];
                    string outerColor = level.board.geckos[k].segs != null && level.board.geckos[k].segs.Count > 0
                        ? level.board.geckos[k].segs[0].color
                        : string.Empty;

                    for (int ci = 0; ci < colors.Count; ci++)
                    {
                        string col = colors[ci];
                        bool isDiff = col != outerColor;
                        if ((pass == 0 && !isDiff) || (pass == 1 && isDiff))
                        {
                            continue;
                        }

                        int donorMax = maxValByColor[col];
                        int innerVal = Math.Max(1, Math.Min(donorMax - 1, donorMax / 3));
                        PlaceResult res = AddNested(level, picture, solutionOrder, k, col, innerVal);
                        if (res.Ok)
                        {
                            return res;
                        }
                    }
                }
            }

            return PlaceResult.Fail("Không tìm được tắc kè và màu lõi phù hợp để gắn lồng nhau.");
        }

        /// <summary>Tự chọn các ô chỉ có một màu duy nhất đi qua theo lời giải để đặt sàn màu.</summary>
        public static PlaceResult TryAddColorFloor(
            LevelData level,
            PictureData picture,
            List<int> solutionOrder,
            int maxCells,
            Random rng)
        {
            if (!ValidateBasicInputs(level, picture, solutionOrder, out string err))
            {
                return PlaceResult.Fail(err);
            }

            if (!LevelLabUtility.TraceSolutionPaths(level, picture, solutionOrder, out List<ExitStepTrace> traces, out string traceErr))
            {
                return PlaceResult.Fail(traceErr);
            }

            BoardData board = level.board;
            HashSet<Cell> existingFloors = new HashSet<Cell>();
            for (int i = 0; i < board.floors.Count; i++)
            {
                if (board.floors[i] != null)
                {
                    existingFloors.Add(new Cell(board.floors[i].r, board.floors[i].c));
                }
            }

            Dictionary<Cell, HashSet<string>> colorsAtCell = new Dictionary<Cell, HashSet<string>>();
            for (int t = 0; t < traces.Count; t++)
            {
                ExitStepTrace tr = traces[t];
                for (int i = 0; i < tr.PathCells.Count; i++)
                {
                    Cell cell = tr.PathCells[i];
                    if (!colorsAtCell.TryGetValue(cell, out HashSet<string> set))
                    {
                        set = new HashSet<string>();
                        colorsAtCell[cell] = set;
                    }

                    set.Add(tr.ColorKey);
                }
            }

            Dictionary<string, List<Cell>> exclusiveByColor = new Dictionary<string, List<Cell>>();
            foreach (KeyValuePair<Cell, HashSet<string>> pair in colorsAtCell)
            {
                if (pair.Value.Count != 1 || existingFloors.Contains(pair.Key))
                {
                    continue;
                }

                if (LevelLabUtility.IsWallOrHole(board, pair.Key))
                {
                    continue;
                }

                string onlyColor = null;
                foreach (string c in pair.Value)
                {
                    onlyColor = c;
                }

                if (!exclusiveByColor.TryGetValue(onlyColor, out List<Cell> list))
                {
                    list = new List<Cell>();
                    exclusiveByColor[onlyColor] = list;
                }

                list.Add(pair.Key);
            }

            Random localRng = rng ?? new Random(1);
            int limit = maxCells < 1 ? 1 : maxCells;
            List<string> keys = new List<string>(exclusiveByColor.Keys);
            LevelLabUtility.Shuffle(keys, localRng);

            for (int i = 0; i < keys.Count; i++)
            {
                string colorKey = keys[i];
                List<Cell> pool = exclusiveByColor[colorKey];
                LevelLabUtility.Shuffle(pool, localRng);
                int take = Math.Min(limit, pool.Count);
                List<Cell> subset = new List<Cell>(take);
                for (int j = 0; j < take; j++)
                {
                    subset.Add(pool[j]);
                }

                PlaceResult res = AddColorFloor(level, picture, solutionOrder, subset, colorKey);
                if (res.Ok)
                {
                    return res;
                }
            }

            // Dự phòng: đặt trên ô trống không có tắc kè nào đi qua.
            if (picture.palette != null && picture.palette.Count > 0)
            {
                string fallbackColor = picture.palette[0].key;
                List<Cell> untouched = new List<Cell>();
                for (int r = 0; r < board.rows; r++)
                {
                    for (int c = 0; c < board.cols; c++)
                    {
                        Cell cell = new Cell(r, c);
                        if (!colorsAtCell.ContainsKey(cell)
                            && !existingFloors.Contains(cell)
                            && LevelLabUtility.IsCellEmpty(board, cell))
                        {
                            untouched.Add(cell);
                        }
                    }
                }

                LevelLabUtility.Shuffle(untouched, localRng);
                if (untouched.Count > 0)
                {
                    int take = Math.Min(limit, untouched.Count);
                    List<Cell> subset = new List<Cell>(take);
                    for (int j = 0; j < take; j++)
                    {
                        subset.Add(untouched[j]);
                    }

                    PlaceResult res = AddColorFloor(level, picture, solutionOrder, subset, fallbackColor);
                    if (res.Ok)
                    {
                        return res;
                    }
                }
            }

            return PlaceResult.Fail("Không tìm được ô phù hợp để đặt sàn màu.");
        }

        /// <summary>Tự tìm cặp tắc kè có đuôi k1 kề đầu k2 (ưu tiên khác màu) để ghép thành 1 con nhiều đoạn.</summary>
        public static PlaceResult TryMakeLinked(
            LevelData level,
            PictureData picture,
            List<int> solutionOrder,
            Random rng)
        {
            if (!ValidateBasicInputs(level, picture, solutionOrder, out string err))
            {
                return PlaceResult.Fail(err);
            }

            BoardData board = level.board;
            List<(int k1, int k2, bool diffColor)> pairs = new List<(int, int, bool)>();

            for (int i = 0; i < board.geckos.Count; i++)
            {
                GeckoData g1 = board.geckos[i];
                if (g1 == null || g1.cells == null || g1.cells.Count == 0 || g1.segs == null || g1.segs.Count == 0)
                {
                    continue;
                }

                Cell tail1 = new Cell(g1.cells[g1.cells.Count - 1].r, g1.cells[g1.cells.Count - 1].c);
                string tailColor = g1.segs[g1.segs.Count - 1].color;

                for (int j = 0; j < board.geckos.Count; j++)
                {
                    if (i == j)
                    {
                        continue;
                    }

                    GeckoData g2 = board.geckos[j];
                    if (g2 == null || g2.cells == null || g2.cells.Count == 0 || g2.segs == null || g2.segs.Count == 0)
                    {
                        continue;
                    }

                    Cell head2 = new Cell(g2.cells[0].r, g2.cells[0].c);
                    if (!LevelLabUtility.AreAdjacent4(tail1, head2))
                    {
                        continue;
                    }

                    bool diff = tailColor != g2.segs[0].color;
                    pairs.Add((i, j, diff));
                }
            }

            if (pairs.Count == 0)
            {
                return PlaceResult.Fail("Không có cặp tắc kè nào có đuôi kề đầu để ghép nối.");
            }

            Random localRng = rng ?? new Random(1);
            LevelLabUtility.Shuffle(pairs, localRng);

            for (int pass = 0; pass < 2; pass++)
            {
                for (int i = 0; i < pairs.Count; i++)
                {
                    bool wantDiff = pass == 0;
                    if (pairs[i].diffColor != wantDiff)
                    {
                        continue;
                    }

                    PlaceResult res = MakeLinked(level, picture, solutionOrder, pairs[i].k1, pairs[i].k2);
                    if (res.Ok)
                    {
                        return res;
                    }
                }
            }

            return PlaceResult.Fail("Mọi cặp tắc kè kề nhau đều làm hỏng lời giải khi ghép nối.");
        }

        // ---------- Hỗ trợ nội bộ: kiểm chứng & hoàn tác ----------

        private static PlaceResult CommitOrRollback(
            LevelData level,
            PictureData picture,
            List<int> solutionOrder,
            Snapshot snapshot,
            string label)
        {
            List<string> errors = new List<string>();
            if (!LevelValidator.CheckStructure(level, picture, errors))
            {
                RestoreSnapshot(level, solutionOrder, snapshot);
                string msg = errors.Count > 0 ? errors[0] : "Lỗi cấu trúc màn chơi.";
                return PlaceResult.Fail($"{label} không hợp lệ cấu trúc (đã hoàn tác): {msg}");
            }

            errors.Clear();
            if (!LevelValidator.CheckColorInvariant(level, picture, errors))
            {
                RestoreSnapshot(level, solutionOrder, snapshot);
                string msg = errors.Count > 0 ? errors[0] : "Lỗi bất biến màu.";
                return PlaceResult.Fail($"{label} làm lệch bất biến màu (đã hoàn tác): {msg}");
            }

            VerifyResult verify = LevelPlaytester.Verify(level, picture, solutionOrder);
            if (!verify.Won)
            {
                RestoreSnapshot(level, solutionOrder, snapshot);
                return PlaceResult.Fail($"{label} phá lời giải (đã hoàn tác): {verify.FailureReason}", verify);
            }

            LevelLabUtility.InvalidateMeta(level);
            return PlaceResult.Success(label, verify);
        }

        private static Snapshot CaptureSnapshot(LevelData level, List<int> solutionOrder)
        {
            List<TutorialStepData> tutCopy = new List<TutorialStepData>();
            if (level.tutorial != null)
            {
                for (int i = 0; i < level.tutorial.Count; i++)
                {
                    TutorialStepData st = level.tutorial[i];
                    if (st != null)
                    {
                        tutCopy.Add(new TutorialStepData
                        {
                            kind = st.kind,
                            gecko = st.gecko,
                            message = st.message,
                            highlightColor = st.highlightColor,
                            duration = st.duration,
                        });
                    }
                }
            }

            return new Snapshot
            {
                Board = LevelLabUtility.CloneBoard(level.board),
                IntroMechanics = level.introMechanics != null
                    ? new List<string>(level.introMechanics)
                    : new List<string>(),
                Tutorial = tutCopy,
                Order = new List<int>(solutionOrder),
            };
        }

        private static void RestoreSnapshot(LevelData level, List<int> solutionOrder, Snapshot snapshot)
        {
            level.board = snapshot.Board;
            level.introMechanics = snapshot.IntroMechanics;
            level.tutorial = snapshot.Tutorial;
            solutionOrder.Clear();
            for (int i = 0; i < snapshot.Order.Count; i++)
            {
                solutionOrder.Add(snapshot.Order[i]);
            }
        }

        private static bool ValidateBasicInputs(
            LevelData level,
            PictureData picture,
            List<int> solutionOrder,
            out string error)
        {
            error = string.Empty;
            if (level == null || level.board == null)
            {
                error = "LevelData hoặc BoardData bị null.";
                return false;
            }

            if (picture == null)
            {
                error = "PictureData bị null.";
                return false;
            }

            if (solutionOrder == null || solutionOrder.Count == 0)
            {
                error = "solutionOrder bị null hoặc rỗng.";
                return false;
            }

            LevelLabUtility.EnsureBoardLists(level.board);
            return true;
        }

        private static bool TryFindDonorSegment(
            BoardData board,
            string color,
            int needValue,
            int avoidGeckoIndex,
            out int donorGeckoIdx,
            out int donorSegIdx)
        {
            donorGeckoIdx = -1;
            donorSegIdx = -1;
            int bestVal = -1;

            for (int i = 0; i < board.geckos.Count; i++)
            {
                if (i == avoidGeckoIndex)
                {
                    continue;
                }

                GeckoData g = board.geckos[i];
                if (g == null || g.segs == null)
                {
                    continue;
                }

                for (int s = 0; s < g.segs.Count; s++)
                {
                    SegmentData seg = g.segs[s];
                    if (seg != null && seg.color == color && seg.value > needValue && seg.value > bestVal)
                    {
                        bestVal = seg.value;
                        donorGeckoIdx = i;
                        donorSegIdx = s;
                    }
                }
            }

            return donorGeckoIdx >= 0;
        }

        private static int FindNormalHoleForAppending(BoardData board, string color)
        {
            int fallback = -1;
            for (int i = 0; i < board.holes.Count; i++)
            {
                HoleData h = board.holes[i];
                if (h == null || h.kind == "perm")
                {
                    continue;
                }

                if (fallback < 0)
                {
                    fallback = i;
                }

                if (h.colors != null && h.colors.Contains(color))
                {
                    return i;
                }
            }

            return fallback;
        }

        private static int CountSpawners(BoardData board)
        {
            int count = 0;
            for (int i = 0; i < board.objects.Count; i++)
            {
                if (board.objects[i] != null && board.objects[i].type == MechanicKeys.Spawner)
                {
                    count++;
                }
            }

            return count;
        }

        private static bool ContainsCell(List<Cell> list, Cell target)
        {
            if (list == null)
            {
                return false;
            }

            for (int i = 0; i < list.Count; i++)
            {
                if (list[i] == target)
                {
                    return true;
                }
            }

            return false;
        }

        private static int ClampInt(int value, int min, int max)
        {
            if (value < min)
            {
                return min;
            }

            return value > max ? max : value;
        }
    }
}
