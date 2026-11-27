using System.Collections.Generic;

namespace GeckoGo.Features.Gameplay
{
    /// <summary>
    /// Kiểm tra tính hợp lệ của dữ liệu màn chơi và bức tranh: bất biến màu (GDD mục 2.2)
    /// và cấu trúc bảng / tắc kè / lỗ / kích thước tranh (GDD mục 3.1, 3.3).
    /// </summary>
    public static class LevelValidator
    {
        private const int MinBoardSize = 1;
        private const int MaxBoardSize = 9;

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

            if (level.board.geckos != null)
            {
                for (int i = 0; i < level.board.geckos.Count; i++)
                {
                    GeckoData gecko = level.board.geckos[i];
                    if (gecko == null || gecko.segs == null)
                    {
                        continue;
                    }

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
        /// kích thước tranh là 21x14 / 27x18 / 30x20.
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

            if (level.board == null)
            {
                AddError(errors, "Màn chơi thiếu dữ liệu bảng (board).");
                return false;
            }

            BoardData board = level.board;
            if (board.rows < MinBoardSize || board.rows > MaxBoardSize ||
                board.cols < MinBoardSize || board.cols > MaxBoardSize)
            {
                AddError(
                    errors,
                    $"Kích thước bảng {board.rows}x{board.cols} không hợp lệ (rows và cols phải từ {MinBoardSize} đến {MaxBoardSize}).");
                ok = false;
            }

            Dictionary<Cell, string> occupied = new Dictionary<Cell, string>();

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
                    }

                    if (!string.IsNullOrEmpty(hole.kind) && hole.kind != "normal" && hole.kind != "perm")
                    {
                        AddError(errors, $"Lỗ thứ {i} có loại không hợp lệ '{hole.kind}'.");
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

            return ok;
        }

        private static bool ValidatePicture(PictureData picture, List<string> errors)
        {
            bool ok = true;

            bool validSize =
                (picture.width == 21 && picture.height == 14) ||
                (picture.width == 27 && picture.height == 18) ||
                (picture.width == 30 && picture.height == 20);
            if (!validSize)
            {
                AddError(
                    errors,
                    $"Kích thước tranh {picture.width}x{picture.height} không hợp lệ (chỉ chấp nhận 21x14, 27x18 hoặc 30x20).");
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
