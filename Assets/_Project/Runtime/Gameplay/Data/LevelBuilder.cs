using System;

namespace SnackyGo.Features.Gameplay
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
            FrozenGeckoMechanic frozenGeckos = null;
            FrozenHoleMechanic frozenHoles = null;
            RockMechanic rocks = null;
            LockKeyMechanic lockKeys = null;
            HiddenColorMechanic hiddenColors = null;
            NestedMechanic nested = null;
            ColorFloorMechanic colorFloors = null;
            SpawnerMechanic spawners = null;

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

                    if (holeData.frozen < 0)
                    {
                        throw new InvalidOperationException($"{holeContext}: số lượt đóng băng ({holeData.frozen}) không được âm.");
                    }

                    int[] colorIndices = new int[holeData.colors.Count];
                    for (int c = 0; c < holeData.colors.Count; c++)
                    {
                        colorIndices[c] = ResolveColorIndex(picture, holeData.colors[c], holeContext);
                    }

                    HoleKind kind = ParseHoleKind(holeData.kind, holeContext);

                    Hole hole;
                    try
                    {
                        hole = board.AddHole(cell, colorIndices, kind);
                    }
                    catch (ArgumentException ex)
                    {
                        throw new InvalidOperationException($"{holeContext}: {ex.Message}", ex);
                    }

                    if (holeData.frozen > 0)
                    {
                        if (frozenHoles == null)
                        {
                            frozenHoles = new FrozenHoleMechanic();
                        }

                        frozenHoles.SetFrozen(hole.Id, holeData.frozen);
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

                    if (geckoData.frozen < 0)
                    {
                        throw new InvalidOperationException($"{geckoContext}: số lượt đóng băng ({geckoData.frozen}) không được âm.");
                    }

                    if (geckoData.hidden < 0)
                    {
                        throw new InvalidOperationException($"{geckoContext}: số lượt giấu màu ({geckoData.hidden}) không được âm.");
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

                    Gecko gecko;
                    try
                    {
                        gecko = board.AddGecko(cells, segments);
                    }
                    catch (ArgumentException ex)
                    {
                        throw new InvalidOperationException($"{geckoContext}: {ex.Message}", ex);
                    }

                    if (geckoData.frozen > 0)
                    {
                        if (frozenGeckos == null)
                        {
                            frozenGeckos = new FrozenGeckoMechanic();
                        }

                        frozenGeckos.SetFrozen(gecko.Id, geckoData.frozen);
                    }

                    if (!string.IsNullOrEmpty(geckoData.lockColor))
                    {
                        if (!MechanicKeys.IsValidLockColor(geckoData.lockColor))
                        {
                            throw new InvalidOperationException($"{geckoContext}: màu khóa '{geckoData.lockColor}' không hợp lệ.");
                        }

                        if (lockKeys == null)
                        {
                            lockKeys = new LockKeyMechanic();
                        }

                        lockKeys.AddLock(gecko.Id, geckoData.lockColor);
                    }

                    if (!string.IsNullOrEmpty(geckoData.keyColor))
                    {
                        if (!MechanicKeys.IsValidLockColor(geckoData.keyColor))
                        {
                            throw new InvalidOperationException($"{geckoContext}: màu chìa '{geckoData.keyColor}' không hợp lệ.");
                        }

                        if (lockKeys == null)
                        {
                            lockKeys = new LockKeyMechanic();
                        }

                        lockKeys.AddKey(gecko.Id, geckoData.keyColor);
                    }

                    if (geckoData.hidden > 0)
                    {
                        if (hiddenColors == null)
                        {
                            hiddenColors = new HiddenColorMechanic();
                        }

                        hiddenColors.SetHidden(gecko.Id, geckoData.hidden);
                    }

                    if (geckoData.inner != null && geckoData.inner.Count > 0)
                    {
                        if (nested == null)
                        {
                            nested = new NestedMechanic();
                        }

                        for (int j = 0; j < geckoData.inner.Count; j++)
                        {
                            InnerLayerData layer = geckoData.inner[j];
                            string layerContext = $"{geckoContext}, lớp trong {j}";
                            if (layer == null)
                            {
                                throw new InvalidOperationException($"{layerContext}: dữ liệu bị null.");
                            }

                            int layerColorIndex = ResolveColorIndex(picture, layer.color, layerContext);
                            if (layer.value < 1)
                            {
                                throw new InvalidOperationException(
                                    $"{layerContext}: giá trị pixel ({layer.value}) phải >= 1.");
                            }

                            nested.AddInnerLayer(gecko.Id, layerColorIndex, layer.value);
                        }
                    }
                }
            }

            if (boardData.objects != null)
            {
                for (int i = 0; i < boardData.objects.Count; i++)
                {
                    ObjectData obj = boardData.objects[i];
                    string objContext = $"Màn '{level.id}', vật thể thứ {i}";

                    if (obj == null)
                    {
                        throw new InvalidOperationException($"{objContext}: dữ liệu bị null.");
                    }

                    if (obj.cells == null || obj.cells.Count != 1 || obj.cells[0] == null)
                    {
                        throw new InvalidOperationException($"{objContext}: vật thể loại '{obj.type}' phải chiếm đúng 1 ô hợp lệ.");
                    }

                    Cell cell = new Cell(obj.cells[0].r, obj.cells[0].c);
                    if (!board.InBounds(cell))
                    {
                        throw new InvalidOperationException(
                            $"{objContext}: ô {cell} nằm ngoài biên bảng {boardData.rows}x{boardData.cols}.");
                    }

                    if (obj.type == MechanicKeys.Rock)
                    {
                        if (obj.n < 1)
                        {
                            throw new InvalidOperationException($"{objContext}: đá phải có n >= 1 (hiện tại {obj.n}).");
                        }

                        if (rocks == null)
                        {
                            rocks = new RockMechanic();
                        }

                        rocks.AddRock(cell, obj.n);
                    }
                    else if (obj.type == MechanicKeys.Spawner)
                    {
                        if (obj.n < 0)
                        {
                            throw new InvalidOperationException($"{objContext}: lỗ nhả phải có n >= 0 (hiện tại {obj.n}).");
                        }

                        if (obj.spec == null)
                        {
                            throw new InvalidOperationException($"{objContext}: lỗ nhả thiếu thông số spec.");
                        }

                        int colorIndex = ResolveColorIndex(picture, obj.spec.color, objContext);
                        if (obj.spec.value < 1)
                        {
                            throw new InvalidOperationException(
                                $"{objContext}: giá trị pixel của tắc kè nhả ({obj.spec.value}) phải >= 1.");
                        }

                        if (obj.spec.len < 1)
                        {
                            throw new InvalidOperationException(
                                $"{objContext}: độ dài thân của tắc kè nhả ({obj.spec.len}) phải >= 1.");
                        }

                        if (spawners == null)
                        {
                            spawners = new SpawnerMechanic();
                        }

                        spawners.AddSpawner(cell, obj.n, colorIndex, obj.spec.value, obj.spec.len);
                    }
                    else
                    {
                        throw new InvalidOperationException($"{objContext}: loại vật thể '{obj.type}' không hợp lệ.");
                    }
                }
            }

            if (boardData.floors != null && boardData.floors.Count > 0)
            {
                colorFloors = new ColorFloorMechanic();
                for (int i = 0; i < boardData.floors.Count; i++)
                {
                    FloorData floor = boardData.floors[i];
                    string floorContext = $"Màn '{level.id}', sàn màu thứ {i}";

                    if (floor == null)
                    {
                        throw new InvalidOperationException($"{floorContext}: dữ liệu bị null.");
                    }

                    Cell cell = new Cell(floor.r, floor.c);
                    if (!board.InBounds(cell))
                    {
                        throw new InvalidOperationException(
                            $"{floorContext}: ô {cell} nằm ngoài biên bảng {boardData.rows}x{boardData.cols}.");
                    }

                    if (board.IsWall(cell))
                    {
                        throw new InvalidOperationException($"{floorContext}: ô {cell} đang là tường.");
                    }

                    if (board.HoleIdAt(cell) >= 0)
                    {
                        throw new InvalidOperationException($"{floorContext}: ô {cell} đang có lỗ.");
                    }

                    int colorIndex = ResolveColorIndex(picture, floor.color, floorContext);
                    colorFloors.AddFloor(cell, colorIndex);
                }
            }

            if (frozenGeckos != null)
            {
                board.AddMechanic(frozenGeckos);
            }

            if (frozenHoles != null)
            {
                board.AddMechanic(frozenHoles);
            }

            if (rocks != null)
            {
                board.AddMechanic(rocks);
            }

            if (lockKeys != null)
            {
                lockKeys.FinalizeNeeds();
                board.AddMechanic(lockKeys);
            }

            if (hiddenColors != null)
            {
                board.AddMechanic(hiddenColors);
            }

            if (nested != null)
            {
                board.AddMechanic(nested);
            }

            if (colorFloors != null)
            {
                board.AddMechanic(colorFloors);
            }

            // Gắn SpawnerMechanic sau cùng để các vật cản (đá…) vỡ xong trong OnTurn trước khi thử nhả tắc kè.
            if (spawners != null)
            {
                board.AddMechanic(spawners);
            }

            return board;
        }

        /// <summary>Tìm cơ chế đầu tiên thuộc kiểu <typeparamref name="T"/> trên <paramref name="board"/>, trả về <c>null</c> nếu không có.</summary>
        public static T FindMechanic<T>(BoardModel board) where T : class, IBoardMechanic
        {
            if (board == null)
            {
                return null;
            }

            return board.TryGetMechanic(out T mechanic) ? mechanic : null;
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
