using System.Collections.Generic;

namespace SnackyGo.Features.Gameplay
{
    /// <summary>
    /// Kiểm tra tính hợp lệ của dữ liệu màn chơi và bức tranh: bất biến màu (GDD mục 2.2)
    /// và cấu trúc bảng / tắc kè / lỗ / kích thước tranh (GDD mục 3.1, 3.3).
    /// </summary>
    public static class LevelValidator
    {
        private const int MinBoardSize = 1;
        private const int MaxBoardSize = 9;
        private const int MaxFrozenTurns = 9;
        private const int MaxHiddenTurns = 9;
        private const int MaxSpawnerLen = 9;

        /// <summary>
        /// Kiểm tra bất biến màu: tổng giá trị các đoạn tắc kè của mỗi màu phải bằng đúng số pixel màu đó trên tranh (GDD 2.2).
        /// Mỗi màu lệch được ghi vào <paramref name="errors"/> theo dạng "Màu X: tắc kè 12, tranh 15".
        /// </summary>
        public static bool CheckColorInvariant(LevelData level, PictureData picture, List<string> errors)
        {
            bool ok = true;

            if (level == null)
            {
                AddError(errors, "Dữ liệu màn chơi bị null.");
                return false;
            }

            if (picture == null)
            {
                AddError(errors, "Dữ liệu tranh bị null.");
                return false;
            }

            if (level.board == null)
            {
                AddError(errors, "Màn chơi thiếu dữ liệu bảng (board).");
                return false;
            }

            List<string> orderedKeys = new List<string>();
            Dictionary<string, int> pictureCounts = new Dictionary<string, int>();
            Dictionary<string, int> geckoCounts = new Dictionary<string, int>();

            if (picture.palette != null)
            {
                for (int i = 0; i < picture.palette.Count; i++)
                {
                    PaletteEntry entry = picture.palette[i];
                    if (entry != null && !string.IsNullOrEmpty(entry.key))
                    {
                        RegisterKey(orderedKeys, pictureCounts, geckoCounts, entry.key);
                    }
                }
            }

            if (picture.rows != null)
            {
                for (int r = 0; r < picture.rows.Count; r++)
                {
                    string row = picture.rows[r];
                    if (row == null)
                    {
                        continue;
                    }

                    for (int c = 0; c < row.Length; c++)
                    {
                        char ch = row[c];
                        if (ch == '.')
                        {
                            continue;
                        }

                        string key = ch.ToString();
                        RegisterKey(orderedKeys, pictureCounts, geckoCounts, key);
                        pictureCounts[key]++;
                    }
                }
            }

            // Bất biến màu tính tổng mọi phase của màn.
            for (int p = 0; p < level.PhaseCount; p++)
            {
                BoardData pb = level.GetPhaseBoard(p);
                if (pb == null)
                {
                    AddError(errors, $"Phase {p + 1} thiếu dữ liệu bảng.");
                    return false;
                }

                if (pb.geckos != null)
                {
                    for (int i = 0; i < pb.geckos.Count; i++)
                    {
                        GeckoData gecko = pb.geckos[i];
                        if (gecko == null)
                        {
                            continue;
                        }

                        if (gecko.segs != null)
                        {
                            for (int j = 0; j < gecko.segs.Count; j++)
                            {
                                SegmentData seg = gecko.segs[j];
                                if (seg == null)
                                {
                                    continue;
                                }

                                string key = seg.color ?? string.Empty;
                                RegisterKey(orderedKeys, pictureCounts, geckoCounts, key);
                                geckoCounts[key] += seg.value;
                            }
                        }

                        // GDD 2.2: các lớp bên trong của tắc kè lồng nhau cũng tính vào bất biến màu.
                        if (gecko.inner != null)
                        {
                            for (int j = 0; j < gecko.inner.Count; j++)
                            {
                                InnerLayerData layer = gecko.inner[j];
                                if (layer == null)
                                {
                                    continue;
                                }

                                string key = layer.color ?? string.Empty;
                                RegisterKey(orderedKeys, pictureCounts, geckoCounts, key);
                                geckoCounts[key] += layer.value;
                            }
                        }
                    }
                }

                // GDD 2.2 & 5.2: tắc kè sắp nhả từ spawner cũng tính vào bất biến màu.
                if (pb.objects != null)
                {
                    for (int i = 0; i < pb.objects.Count; i++)
                    {
                        ObjectData obj = pb.objects[i];
                        if (obj == null || obj.type != MechanicKeys.Spawner || obj.spec == null)
                        {
                            continue;
                        }

                        string key = obj.spec.color ?? string.Empty;
                        RegisterKey(orderedKeys, pictureCounts, geckoCounts, key);
                        geckoCounts[key] += obj.spec.value;
                    }
                }
            }

            for (int i = 0; i < orderedKeys.Count; i++)
            {
                string key = orderedKeys[i];
                int geckoTotal = geckoCounts[key];
                int pictureTotal = pictureCounts[key];
                if (geckoTotal != pictureTotal)
                {
                    AddError(errors, $"Màu {key}: tắc kè {geckoTotal}, tranh {pictureTotal}");
                    ok = false;
                }
            }

            return ok;
        }

        /// <summary>
        /// Kiểm tra cấu trúc hợp lệ của màn chơi và tranh:
        /// bảng 1..9, các ô nằm trong biên, tắc kè là chuỗi kề 4 hướng, không chồng lấn,
        /// tổng độ dài đoạn bằng số ô thân, màu lỗ và tắc kè tồn tại trong bảng màu,
        /// tranh rộng 15–30, cao 15–32 (vẫn hỗ trợ tranh cũ 21×14).
        /// </summary>
        public static bool CheckStructure(LevelData level, PictureData picture, List<string> errors)
        {
            bool ok = true;

            if (picture == null)
            {
                AddError(errors, "Dữ liệu tranh bị null.");
                ok = false;
            }
            else
            {
                ok &= ValidatePicture(picture, errors);
            }

            if (level == null)
            {
                AddError(errors, "Dữ liệu màn chơi bị null.");
                return false;
            }

            if (level.traySlots <= 0)
            {
                AddError(errors, $"Số ô khay ({level.traySlots}) phải lớn hơn 0.");
                ok = false;
            }
            else if (level.traySlots > TrayModel.MaxSlots)
            {
                AddError(errors, $"Số ô khay ({level.traySlots}) không được vượt quá {TrayModel.MaxSlots}.");
                ok = false;
            }

            if (level.board == null)
            {
                AddError(errors, "Màn chơi thiếu dữ liệu bảng (board).");
                return false;
            }

            ok &= CheckBoard(level, picture, errors, true);

            // Phase 2, 3: cùng cỡ bảng với phase 1; lỗi gắn tiền tố "Phase N: ".
            for (int p = 1; p < level.PhaseCount; p++)
            {
                BoardData pb = level.GetPhaseBoard(p);
                if (pb == null)
                {
                    AddError(errors, $"Phase {p + 1}: thiếu dữ liệu bảng.");
                    ok = false;
                    continue;
                }

                if (pb.rows != level.board.rows || pb.cols != level.board.cols)
                {
                    AddError(errors, $"Phase {p + 1} khác cỡ bảng phase 1.");
                    ok = false;
                }

                List<string> phaseErrors = new List<string>();
                if (!CheckBoard(level.ForPhase(p), picture, phaseErrors, false))
                {
                    ok = false;
                }

                for (int e = 0; e < phaseErrors.Count; e++)
                {
                    AddError(errors, $"Phase {p + 1}: {phaseErrors[e]}");
                }
            }

            return ok;
        }

        /// <summary>Kiểm cấu trúc của bảng <c>level.board</c> (một phase); tutorial chỉ kiểm ở phase 1.</summary>
        private static bool CheckBoard(LevelData level, PictureData picture, List<string> errors, bool checkTutorial)
        {
            bool ok = true;
            BoardData board = level.board;
            if (board.rows < MinBoardSize || board.rows > MaxBoardSize ||
                board.cols < MinBoardSize || board.cols > LevelEditOps.MaxBoardCols)
            {
                AddError(
                    errors,
                    $"Kích thước bảng {board.rows}x{board.cols} không hợp lệ (rows {MinBoardSize}–{MaxBoardSize}, cols {MinBoardSize}–{LevelEditOps.MaxBoardCols}).");
                ok = false;
            }

            Dictionary<Cell, string> occupied = new Dictionary<Cell, string>();
            Dictionary<Cell, string> wallOrHoleOwners = new Dictionary<Cell, string>();

            if (board.walls != null)
            {
                for (int i = 0; i < board.walls.Count; i++)
                {
                    CellData wall = board.walls[i];
                    if (wall == null)
                    {
                        AddError(errors, $"Tường thứ {i} bị null.");
                        ok = false;
                        continue;
                    }

                    Cell cell = new Cell(wall.r, wall.c);
                    if (!InBounds(cell, board.rows, board.cols))
                    {
                        AddError(errors, $"Tường thứ {i} tại {cell} nằm ngoài biên bảng {board.rows}x{board.cols}.");
                        ok = false;
                        continue;
                    }

                    if (occupied.TryGetValue(cell, out string owner))
                    {
                        AddError(errors, $"Tường thứ {i} tại {cell} chồng lên {owner}.");
                        ok = false;
                    }
                    else
                    {
                        occupied[cell] = $"tường #{i}";
                        wallOrHoleOwners[cell] = $"tường #{i}";
                    }
                }
            }

            if (board.holes != null)
            {
                for (int i = 0; i < board.holes.Count; i++)
                {
                    HoleData hole = board.holes[i];
                    if (hole == null)
                    {
                        AddError(errors, $"Lỗ thứ {i} bị null.");
                        ok = false;
                        continue;
                    }

                    Cell cell = new Cell(hole.r, hole.c);
                    if (!InBounds(cell, board.rows, board.cols))
                    {
                        AddError(errors, $"Lỗ thứ {i} tại {cell} nằm ngoài biên bảng {board.rows}x{board.cols}.");
                        ok = false;
                    }
                    else if (occupied.TryGetValue(cell, out string owner))
                    {
                        AddError(errors, $"Lỗ thứ {i} tại {cell} chồng lên {owner}.");
                        ok = false;
                    }
                    else
                    {
                        occupied[cell] = $"lỗ #{i}";
                        wallOrHoleOwners[cell] = $"lỗ #{i}";
                    }

                    if (!string.IsNullOrEmpty(hole.kind) && hole.kind != "normal" && hole.kind != "perm")
                    {
                        AddError(errors, $"Lỗ thứ {i} có loại không hợp lệ '{hole.kind}'.");
                        ok = false;
                    }

                    if (hole.frozen < 0 || hole.frozen > MaxFrozenTurns)
                    {
                        AddError(errors, $"Lỗ thứ {i} có số lượt đóng băng ({hole.frozen}) phải nằm trong 0..{MaxFrozenTurns}.");
                        ok = false;
                    }

                    if (hole.colors == null || hole.colors.Count == 0)
                    {
                        AddError(errors, $"Lỗ thứ {i} không có màu nào.");
                        ok = false;
                    }
                    else if (picture != null)
                    {
                        for (int c = 0; c < hole.colors.Count; c++)
                        {
                            string colorKey = hole.colors[c];
                            if (!HasPaletteKey(picture, colorKey))
                            {
                                AddError(errors, $"Lỗ thứ {i} dùng khóa màu '{colorKey}' không có trong bảng màu tranh.");
                                ok = false;
                            }
                        }
                    }
                }
            }

            HashSet<string> usedLockColors = new HashSet<string>();
            HashSet<string> availableKeyColors = new HashSet<string>();

            if (board.geckos != null)
            {
                for (int i = 0; i < board.geckos.Count; i++)
                {
                    GeckoData gecko = board.geckos[i];
                    if (gecko == null)
                    {
                        AddError(errors, $"Tắc kè thứ {i} bị null.");
                        ok = false;
                        continue;
                    }

                    if (gecko.frozen < 0 || gecko.frozen > MaxFrozenTurns)
                    {
                        AddError(errors, $"Tắc kè thứ {i} có số lượt đóng băng ({gecko.frozen}) phải nằm trong 0..{MaxFrozenTurns}.");
                        ok = false;
                    }

                    if (gecko.hidden < 0 || gecko.hidden > MaxHiddenTurns)
                    {
                        AddError(errors, $"Tắc kè thứ {i} có số lượt giấu màu ({gecko.hidden}) phải nằm trong 0..{MaxHiddenTurns}.");
                        ok = false;
                    }

                    if (gecko.inner != null)
                    {
                        for (int j = 0; j < gecko.inner.Count; j++)
                        {
                            InnerLayerData layer = gecko.inner[j];
                            if (layer == null)
                            {
                                AddError(errors, $"Tắc kè thứ {i}: lớp trong thứ {j} bị null.");
                                ok = false;
                                continue;
                            }

                            if (picture != null && !HasPaletteKey(picture, layer.color))
                            {
                                AddError(
                                    errors,
                                    $"Tắc kè thứ {i}, lớp trong {j}: khóa màu '{layer.color}' không có trong bảng màu tranh.");
                                ok = false;
                            }

                            if (layer.value < 1)
                            {
                                AddError(
                                    errors,
                                    $"Tắc kè thứ {i}, lớp trong {j}: giá trị pixel ({layer.value}) phải >= 1.");
                                ok = false;
                            }
                        }
                    }

                    if (!string.IsNullOrEmpty(gecko.lockColor))
                    {
                        if (!MechanicKeys.IsValidLockColor(gecko.lockColor))
                        {
                            AddError(errors, $"Tắc kè thứ {i} có màu khóa không hợp lệ '{gecko.lockColor}'.");
                            ok = false;
                        }
                        else
                        {
                            usedLockColors.Add(gecko.lockColor);
                        }
                    }

                    if (!string.IsNullOrEmpty(gecko.keyColor))
                    {
                        if (!MechanicKeys.IsValidLockColor(gecko.keyColor))
                        {
                            AddError(errors, $"Tắc kè thứ {i} có màu chìa không hợp lệ '{gecko.keyColor}'.");
                            ok = false;
                        }
                        else
                        {
                            availableKeyColors.Add(gecko.keyColor);
                        }
                    }

                    if (!string.IsNullOrEmpty(gecko.lockColor) && gecko.lockColor == gecko.keyColor)
                    {
                        AddError(errors, $"Tắc kè thứ {i} không thể vừa bị khóa vừa mang chìa cùng màu '{gecko.lockColor}'.");
                        ok = false;
                    }

                    if (gecko.cells == null || gecko.cells.Count == 0)
                    {
                        AddError(errors, $"Tắc kè thứ {i} không có ô thân nào.");
                        ok = false;
                    }
                    else
                    {
                        bool hasPrev = false;
                        Cell prevCell = default;

                        for (int j = 0; j < gecko.cells.Count; j++)
                        {
                            CellData cellData = gecko.cells[j];
                            if (cellData == null)
                            {
                                AddError(errors, $"Tắc kè thứ {i}: ô thân thứ {j} bị null.");
                                ok = false;
                                hasPrev = false;
                                continue;
                            }

                            Cell cell = new Cell(cellData.r, cellData.c);
                            if (!InBounds(cell, board.rows, board.cols))
                            {
                                AddError(
                                    errors,
                                    $"Tắc kè thứ {i}: ô thứ {j} tại {cell} nằm ngoài biên bảng {board.rows}x{board.cols}.");
                                ok = false;
                            }
                            else if (occupied.TryGetValue(cell, out string owner))
                            {
                                AddError(errors, $"Tắc kè thứ {i} tại {cell} chồng lên {owner}.");
                                ok = false;
                            }
                            else
                            {
                                occupied[cell] = $"tắc kè #{i}";
                            }

                            if (hasPrev && !AreAdjacent4(prevCell, cell))
                            {
                                AddError(
                                    errors,
                                    $"Tắc kè thứ {i}: hai ô liên tiếp {prevCell} và {cell} không kề 4 hướng.");
                                ok = false;
                            }

                            prevCell = cell;
                            hasPrev = true;
                        }
                    }

                    if (gecko.segs == null || gecko.segs.Count == 0)
                    {
                        AddError(errors, $"Tắc kè thứ {i} không có đoạn màu nào.");
                        ok = false;
                    }
                    else
                    {
                        int totalSegLen = 0;
                        for (int j = 0; j < gecko.segs.Count; j++)
                        {
                            SegmentData seg = gecko.segs[j];
                            if (seg == null)
                            {
                                AddError(errors, $"Tắc kè thứ {i}: đoạn màu thứ {j} bị null.");
                                ok = false;
                                continue;
                            }

                            if (picture != null && !HasPaletteKey(picture, seg.color))
                            {
                                AddError(
                                    errors,
                                    $"Tắc kè thứ {i}, đoạn {j}: khóa màu '{seg.color}' không có trong bảng màu tranh.");
                                ok = false;
                            }

                            if (seg.len <= 0)
                            {
                                AddError(errors, $"Tắc kè thứ {i}, đoạn {j}: độ dài đoạn ({seg.len}) phải lớn hơn 0.");
                                ok = false;
                            }

                            if (seg.value <= 0)
                            {
                                AddError(errors, $"Tắc kè thứ {i}, đoạn {j}: giá trị pixel ({seg.value}) phải lớn hơn 0.");
                                ok = false;
                            }

                            totalSegLen += seg.len;
                        }

                        if (gecko.cells != null && totalSegLen != gecko.cells.Count)
                        {
                            AddError(
                                errors,
                                $"Tắc kè thứ {i}: tổng độ dài các đoạn ({totalSegLen}) không khớp số ô thân ({gecko.cells.Count}).");
                            ok = false;
                        }
                    }
                }
            }

            foreach (string lockColor in usedLockColors)
            {
                if (!availableKeyColors.Contains(lockColor))
                {
                    AddError(errors, $"Màu khóa '{lockColor}' đang dùng nhưng không có tắc kè nào mang chìa cùng màu.");
                    ok = false;
                }
            }

            if (board.objects != null)
            {
                for (int i = 0; i < board.objects.Count; i++)
                {
                    ObjectData obj = board.objects[i];
                    if (obj == null)
                    {
                        AddError(errors, $"Vật thể thứ {i} bị null.");
                        ok = false;
                        continue;
                    }

                    if (obj.cells == null || obj.cells.Count != 1)
                    {
                        AddError(errors, $"Vật thể thứ {i} ('{obj.type}') phải chiếm đúng 1 ô.");
                        ok = false;
                    }

                    if (obj.cells != null)
                    {
                        for (int j = 0; j < obj.cells.Count; j++)
                        {
                            CellData cellData = obj.cells[j];
                            if (cellData == null)
                            {
                                AddError(errors, $"Vật thể thứ {i}: ô thứ {j} bị null.");
                                ok = false;
                                continue;
                            }

                            Cell cell = new Cell(cellData.r, cellData.c);
                            if (!InBounds(cell, board.rows, board.cols))
                            {
                                AddError(
                                    errors,
                                    $"Vật thể thứ {i} tại {cell} nằm ngoài biên bảng {board.rows}x{board.cols}.");
                                ok = false;
                            }
                            else if (occupied.TryGetValue(cell, out string owner))
                            {
                                AddError(errors, $"Vật thể thứ {i} tại {cell} chồng lên {owner}.");
                                ok = false;
                            }
                            else
                            {
                                occupied[cell] = $"vật thể #{i}";
                            }
                        }
                    }

                    if (obj.type == MechanicKeys.Rock)
                    {
                        if (obj.n < 1)
                        {
                            AddError(errors, $"Đá thứ {i} phải có số lượt n >= 1 (hiện tại {obj.n}).");
                            ok = false;
                        }
                    }
                    else if (obj.type == MechanicKeys.Spawner)
                    {
                        if (obj.n < 0)
                        {
                            AddError(errors, $"Lỗ nhả thứ {i} phải có số lượt n >= 0 (hiện tại {obj.n}).");
                            ok = false;
                        }

                        if (obj.spec == null)
                        {
                            AddError(errors, $"Lỗ nhả thứ {i} thiếu dữ liệu spec.");
                            ok = false;
                        }
                        else
                        {
                            if (picture != null && !HasPaletteKey(picture, obj.spec.color))
                            {
                                AddError(
                                    errors,
                                    $"Lỗ nhả thứ {i} dùng khóa màu '{obj.spec.color}' không có trong bảng màu tranh.");
                                ok = false;
                            }

                            if (obj.spec.value < 1)
                            {
                                AddError(errors, $"Lỗ nhả thứ {i} có giá trị pixel ({obj.spec.value}) phải >= 1.");
                                ok = false;
                            }

                            if (obj.spec.len < 1 || obj.spec.len > MaxSpawnerLen)
                            {
                                AddError(
                                    errors,
                                    $"Lỗ nhả thứ {i} có độ dài thân ({obj.spec.len}) phải từ 1 đến {MaxSpawnerLen}.");
                                ok = false;
                            }
                        }
                    }
                    else
                    {
                        AddError(errors, $"Vật thể thứ {i} có loại không hợp lệ '{obj.type}'.");
                        ok = false;
                    }
                }
            }

            if (board.floors != null)
            {
                HashSet<Cell> seenFloors = new HashSet<Cell>();
                for (int i = 0; i < board.floors.Count; i++)
                {
                    FloorData floor = board.floors[i];
                    if (floor == null)
                    {
                        AddError(errors, $"Sàn màu thứ {i} bị null.");
                        ok = false;
                        continue;
                    }

                    Cell cell = new Cell(floor.r, floor.c);
                    if (!InBounds(cell, board.rows, board.cols))
                    {
                        AddError(
                            errors,
                            $"Sàn màu thứ {i} tại {cell} nằm ngoài biên bảng {board.rows}x{board.cols}.");
                        ok = false;
                    }
                    else if (wallOrHoleOwners.TryGetValue(cell, out string owner))
                    {
                        AddError(errors, $"Sàn màu thứ {i} tại {cell} không được đè lên {owner}.");
                        ok = false;
                    }
                    else if (!seenFloors.Add(cell))
                    {
                        AddError(errors, $"Sàn màu thứ {i} tại {cell} bị trùng với một ô sàn màu khác.");
                        ok = false;
                    }

                    if (picture != null && !HasPaletteKey(picture, floor.color))
                    {
                        AddError(
                            errors,
                            $"Sàn màu thứ {i}: khóa màu '{floor.color}' không có trong bảng màu tranh.");
                        ok = false;
                    }
                }

                if (!CheckGeckosOnFloors(board, errors))
                {
                    ok = false;
                }
            }

            if (checkTutorial && level.tutorial != null)
            {
                int geckoCount = board.geckos != null ? board.geckos.Count : 0;
                for (int i = 0; i < level.tutorial.Count; i++)
                {
                    TutorialStepData step = level.tutorial[i];
                    if (step == null)
                    {
                        AddError(errors, $"Bước tutorial thứ {i} bị null.");
                        ok = false;
                        continue;
                    }

                    if (!TutorialStepKinds.IsValid(step.kind))
                    {
                        AddError(errors, $"Bước tutorial thứ {i} có loại không hợp lệ '{step.kind}'.");
                        ok = false;
                    }
                    else if (step.kind == TutorialStepKinds.Drag)
                    {
                        if (step.gecko < 0 || step.gecko >= geckoCount)
                        {
                            AddError(
                                errors,
                                $"Bước tutorial thứ {i} (drag) trỏ tới tắc kè #{step.gecko} không hợp lệ (số tắc kè: {geckoCount}).");
                            ok = false;
                        }
                    }

                    if (!string.IsNullOrEmpty(step.highlightColor) && picture != null && !HasPaletteKey(picture, step.highlightColor))
                    {
                        AddError(
                            errors,
                            $"Bước tutorial thứ {i} dùng màu highlight '{step.highlightColor}' không có trong bảng màu tranh.");
                        ok = false;
                    }

                    if (step.duration < 0f)
                    {
                        AddError(errors, $"Bước tutorial thứ {i} có duration ({step.duration}) phải >= 0.");
                        ok = false;
                    }
                }
            }

            return ok;
        }

        private static bool ValidatePicture(PictureData picture, List<string> errors)
        {
            bool ok = true;

            bool validSize = PictureData.IsSupportedSize(picture.width, picture.height);
            if (!validSize)
            {
                AddError(
                    errors,
                    $"Kích thước tranh {picture.width}x{picture.height} không hợp lệ (rộng {PictureData.MinDimension}–{PictureData.MaxWidth}, cao {PictureData.MinDimension}–{PictureData.MaxDimension}; hỗ trợ tranh cũ 21x14).");
                ok = false;
            }

            HashSet<char> seenKeys = new HashSet<char>();
            if (picture.palette == null || picture.palette.Count == 0)
            {
                AddError(errors, "Bảng màu của tranh bị rỗng.");
                ok = false;
            }
            else
            {
                for (int i = 0; i < picture.palette.Count; i++)
                {
                    PaletteEntry entry = picture.palette[i];
                    if (entry == null || string.IsNullOrEmpty(entry.key) || entry.key.Length != 1 || entry.key[0] == '.')
                    {
                        AddError(errors, $"Mục bảng màu thứ {i} có khóa không hợp lệ.");
                        ok = false;
                        continue;
                    }

                    if (!seenKeys.Add(entry.key[0]))
                    {
                        AddError(errors, $"Bảng màu tranh bị trùng khóa '{entry.key}'.");
                        ok = false;
                    }
                }
            }

            if (picture.rows == null || picture.rows.Count != picture.height)
            {
                int actualRows = picture.rows != null ? picture.rows.Count : 0;
                AddError(errors, $"Số hàng của tranh ({actualRows}) không khớp height={picture.height}.");
                ok = false;
            }
            else
            {
                HashSet<char> unknownChars = new HashSet<char>();
                for (int r = 0; r < picture.rows.Count; r++)
                {
                    string row = picture.rows[r];
                    if (row == null || row.Length != picture.width)
                    {
                        int actualCols = row != null ? row.Length : 0;
                        AddError(errors, $"Hàng {r} của tranh có độ dài ({actualCols}) không khớp width={picture.width}.");
                        ok = false;
                        continue;
                    }

                    for (int c = 0; c < row.Length; c++)
                    {
                        char ch = row[c];
                        if (ch != '.' && picture.PaletteIndexOf(ch) < 0 && unknownChars.Add(ch))
                        {
                            AddError(errors, $"Tranh chứa ký tự màu '{ch}' không có trong bảng màu.");
                            ok = false;
                        }
                    }
                }
            }

            return ok;
        }

        /// <summary>
        /// Sàn màu chỉ cho tắc kè cùng màu đứng/đi qua, nên lúc bắt đầu màn không ô thân nào được nằm sẵn trên sàn khác màu
        /// (màu của ô = màu đoạn chứa ô đó, đếm từ đầu). Trả về false và ghi lỗi nếu vi phạm.
        /// </summary>
        private static bool CheckGeckosOnFloors(BoardData board, List<string> errors)
        {
            if (board.floors == null || board.floors.Count == 0 || board.geckos == null)
            {
                return true;
            }

            Dictionary<Cell, string> floorColors = new Dictionary<Cell, string>();
            for (int i = 0; i < board.floors.Count; i++)
            {
                FloorData floor = board.floors[i];
                if (floor != null)
                {
                    floorColors[new Cell(floor.r, floor.c)] = floor.color;
                }
            }

            bool ok = true;
            for (int i = 0; i < board.geckos.Count; i++)
            {
                GeckoData gecko = board.geckos[i];
                if (gecko == null || gecko.cells == null || gecko.segs == null)
                {
                    continue;
                }

                int cellIndex = 0;
                for (int j = 0; j < gecko.segs.Count; j++)
                {
                    SegmentData seg = gecko.segs[j];
                    if (seg == null)
                    {
                        continue;
                    }

                    for (int k = 0; k < seg.len && cellIndex < gecko.cells.Count; k++, cellIndex++)
                    {
                        CellData cd = gecko.cells[cellIndex];
                        if (cd == null)
                        {
                            continue;
                        }

                        Cell cell = new Cell(cd.r, cd.c);
                        if (floorColors.TryGetValue(cell, out string floorColor) && floorColor != seg.color)
                        {
                            AddError(
                                errors,
                                $"Tắc kè thứ {i} (màu '{seg.color}') nằm sẵn trên sàn màu '{floorColor}' tại {cell}.");
                            ok = false;
                        }
                    }
                }
            }

            return ok;
        }

        private static bool HasPaletteKey(PictureData picture, string colorKey)
        {
            return !string.IsNullOrEmpty(colorKey) && colorKey.Length == 1 && picture.PaletteIndexOf(colorKey[0]) >= 0;
        }

        private static bool InBounds(Cell cell, int rows, int cols)
        {
            return cell.R >= 0 && cell.R < rows && cell.C >= 0 && cell.C < cols;
        }

        private static bool AreAdjacent4(Cell a, Cell b)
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

        private static void RegisterKey(
            List<string> orderedKeys,
            Dictionary<string, int> pictureCounts,
            Dictionary<string, int> geckoCounts,
            string key)
        {
            if (!pictureCounts.ContainsKey(key))
            {
                orderedKeys.Add(key);
                pictureCounts[key] = 0;
                geckoCounts[key] = 0;
            }
        }

        private static void AddError(List<string> errors, string message)
        {
            if (errors != null)
            {
                errors.Add(message);
            }
        }
    }
}
