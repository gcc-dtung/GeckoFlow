using System;

namespace GeckoGo.Features.Gameplay
{
    /// <summary>
    /// Chuyển đổi dữ liệu tuần tự hóa (<see cref="LevelData"/>, <see cref="PictureData"/>)
    /// thành các model C# thuần (<see cref="BoardModel"/>, <see cref="PictureModel"/>).
    /// </summary>
    public static class LevelBuilder
    {
        /// <summary>
        /// Dựng <see cref="PictureModel"/> từ <see cref="PictureData"/>.
        /// Ném <see cref="InvalidOperationException"/> nếu dữ liệu tranh không hợp lệ.
        /// </summary>
        public static PictureModel BuildPicture(PictureData picture)
        {
            if (picture == null)
            {
                throw new InvalidOperationException("Dữ liệu tranh không được null.");
            }

            return picture.ToModel();
        }

        /// <summary>
        /// Dựng <see cref="BoardModel"/> từ <see cref="LevelData"/> và <see cref="PictureData"/> tương ứng.
        /// Ánh xạ toàn bộ khóa màu sang chỉ số bảng màu tranh; ném <see cref="InvalidOperationException"/> nếu gặp dữ liệu sai.
        /// </summary>
        public static BoardModel BuildBoard(LevelData level, PictureData picture)
        {
            if (level == null)
            {
                throw new InvalidOperationException("Dữ liệu màn chơi không được null.");
            }

            if (picture == null)
            {
                throw new InvalidOperationException("Dữ liệu tranh không được null.");
            }

            if (level.board == null)
            {
                throw new InvalidOperationException($"Màn '{level.id}' thiếu dữ liệu bảng (board).");
            }

            BoardData boardData = level.board;
            if (boardData.rows <= 0 || boardData.cols <= 0)
            {
                throw new InvalidOperationException(
                    $"Màn '{level.id}' có kích thước bảng không hợp lệ ({boardData.rows}x{boardData.cols}).");
            }

            BoardModel board = new BoardModel(boardData.rows, boardData.cols);

            if (boardData.walls != null)
            {
                for (int i = 0; i < boardData.walls.Count; i++)
                {
                    CellData wall = boardData.walls[i];
                    if (wall == null)
                    {
                        throw new InvalidOperationException($"Màn '{level.id}': tường thứ {i} bị null.");
                    }

                    Cell cell = new Cell(wall.r, wall.c);
                    if (!board.InBounds(cell))
                    {
                        throw new InvalidOperationException(
                            $"Màn '{level.id}': tường thứ {i} tại {cell} nằm ngoài biên bảng {boardData.rows}x{boardData.cols}.");
                    }

                    board.SetWall(cell, true);
                }
            }

            if (boardData.holes != null)
            {
                for (int i = 0; i < boardData.holes.Count; i++)
                {
                    HoleData holeData = boardData.holes[i];
                    if (holeData == null)
                    {
                        throw new InvalidOperationException($"Màn '{level.id}': lỗ thứ {i} bị null.");
                    }

                    Cell cell = new Cell(holeData.r, holeData.c);
                    string holeContext = $"Màn '{level.id}', lỗ thứ {i} tại {cell}";

                    if (holeData.colors == null || holeData.colors.Count == 0)
                    {
                        throw new InvalidOperationException($"{holeContext}: danh sách màu bị rỗng.");
                    }

                    int[] colorIndices = new int[holeData.colors.Count];
                    for (int c = 0; c < holeData.colors.Count; c++)
                    {
                        colorIndices[c] = ResolveColorIndex(picture, holeData.colors[c], holeContext);
                    }

                    HoleKind kind = ParseHoleKind(holeData.kind, holeContext);

                    try
                    {
                        board.AddHole(cell, colorIndices, kind);
                    }
                    catch (ArgumentException ex)
                    {
                        throw new InvalidOperationException($"{holeContext}: {ex.Message}", ex);
                    }
                }
            }

            if (boardData.geckos != null)
            {
                for (int i = 0; i < boardData.geckos.Count; i++)
                {
                    GeckoData geckoData = boardData.geckos[i];
                    string geckoContext = $"Màn '{level.id}', tắc kè thứ {i}";

                    if (geckoData == null)
                    {
                        throw new InvalidOperationException($"{geckoContext}: dữ liệu bị null.");
                    }

                    if (geckoData.cells == null || geckoData.cells.Count == 0)
                    {
                        throw new InvalidOperationException($"{geckoContext}: không có ô thân nào.");
                    }

                    if (geckoData.segs == null || geckoData.segs.Count == 0)
                    {
                        throw new InvalidOperationException($"{geckoContext}: không có đoạn màu nào.");
                    }

                    Cell[] cells = new Cell[geckoData.cells.Count];
                    for (int j = 0; j < geckoData.cells.Count; j++)
                    {
                        CellData cellData = geckoData.cells[j];
                        if (cellData == null)
                        {
                            throw new InvalidOperationException($"{geckoContext}: ô thân thứ {j} bị null.");
                        }

                        cells[j] = new Cell(cellData.r, cellData.c);
                    }

                    GeckoSegment[] segments = new GeckoSegment[geckoData.segs.Count];
                    for (int j = 0; j < geckoData.segs.Count; j++)
                    {
                        SegmentData segData = geckoData.segs[j];
                        if (segData == null)
                        {
                            throw new InvalidOperationException($"{geckoContext}: đoạn màu thứ {j} bị null.");
                        }

                        int colorIndex = ResolveColorIndex(picture, segData.color, $"{geckoContext}, đoạn {j}");
                        if (segData.value < 0)
                        {
                            throw new InvalidOperationException(
                                $"{geckoContext}, đoạn {j}: giá trị pixel ({segData.value}) không được âm.");
                        }

                        segments[j] = new GeckoSegment(colorIndex, segData.value, segData.len);
                    }

                    try
                    {
                        board.AddGecko(cells, segments);
                    }
                    catch (ArgumentException ex)
                    {
                        throw new InvalidOperationException($"{geckoContext}: {ex.Message}", ex);
                    }
                }
            }

            return board;
        }

        private static int ResolveColorIndex(PictureData picture, string colorKey, string context)
        {
            if (string.IsNullOrEmpty(colorKey) || colorKey.Length != 1)
            {
                throw new InvalidOperationException(
                    $"{context}: khóa màu '{colorKey}' không hợp lệ (phải là đúng 1 ký tự).");
            }

            int index = picture.PaletteIndexOf(colorKey[0]);
            if (index < 0)
            {
                throw new InvalidOperationException(
                    $"{context}: khóa màu '{colorKey}' không tồn tại trong bảng màu của tranh '{picture.id}'.");
            }

            return index;
        }

        private static HoleKind ParseHoleKind(string kind, string context)
        {
            if (string.IsNullOrEmpty(kind) || kind == "normal")
            {
                return HoleKind.Normal;
            }

            if (kind == "perm")
            {
                return HoleKind.Permanent;
            }

            throw new InvalidOperationException(
                $"{context}: loại lỗ '{kind}' không hợp lệ (chỉ chấp nhận 'normal' hoặc 'perm').");
        }
    }
}
