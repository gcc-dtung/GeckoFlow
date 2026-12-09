using System;
using System.Collections.Generic;

namespace SnackyGo.Features.Gameplay
{
    /// <summary>
    /// Loại đối tượng đang chiếm một ô trên <see cref="BoardData"/>.
    /// </summary>
    public enum CellKind
    {
        Empty,
        Wall,
        Hole,
        Gecko,
        Object,
    }

    /// <summary>
    /// Thống kê cân bằng giữa tranh và bảng cho một khóa màu.
    /// </summary>
    public struct ColorBalance
    {
        /// <summary>Khóa màu (thường là 1 ký tự trong bảng màu tranh).</summary>
        public string key;

        /// <summary>Số pixel mang màu này trên bức tranh.</summary>
        public int picturePixels;

        /// <summary>Tổng giá trị <see cref="SegmentData.value"/> của mọi đoạn tắc kè mang màu này.</summary>
        public int geckoValue;

        /// <summary>Số lượng tắc kè có ít nhất một đoạn mang màu này.</summary>
        public int geckoCount;

        /// <summary>Số lượng lỗ có màu này trong hàng đợi màu.</summary>
        public int holeCount;

        /// <summary>Đúng khi tổng giá trị tắc kè khớp chính xác số pixel màu đó trên tranh.</summary>
        public bool IsBalanced => picturePixels == geckoValue;
    }

    /// <summary>
    /// Các thao tác chỉnh sửa dữ liệu thuần trên <see cref="LevelData"/> và <see cref="BoardData"/>
    /// dùng cho Level Editor và kiểm thử EditMode (không phụ thuộc UnityEditor).
    /// </summary>
    public static class LevelEditOps
    {
        /// <summary>Kích thước bảng tối thiểu theo GDD mục 3.3.</summary>
        public const int MinBoardSize = 1;

        /// <summary>Kích thước bảng tối đa theo GDD mục 3.3.</summary>
        public const int MaxBoardSize = 9;

        /// <summary>Số cột tối đa: bảng được nới 2 bên (<see cref="BoardWiden"/>) cho kín bề ngang, số hàng vẫn ≤ <see cref="MaxBoardSize"/>.</summary>
        public const int MaxBoardCols = 12;

        /// <summary>
        /// Kiểm tra ô (<paramref name="r"/>, <paramref name="c"/>) trên bảng đang chứa đối tượng loại nào
        /// và trả về chỉ số trong danh sách tương ứng (hoặc -1 nếu trống / ngoài biên).
        /// </summary>
        public static CellKind GetCell(BoardData b, int r, int c, out int index)
        {
            index = -1;
            if (!IsInBounds(b, r, c))
            {
                return CellKind.Empty;
            }

            if (b.walls != null)
            {
                for (int i = 0; i < b.walls.Count; i++)
                {
                    CellData wall = b.walls[i];
                    if (wall != null && wall.r == r && wall.c == c)
                    {
                        index = i;
                        return CellKind.Wall;
                    }
                }
            }

            if (b.holes != null)
            {
                for (int i = 0; i < b.holes.Count; i++)
                {
                    HoleData hole = b.holes[i];
                    if (hole != null && hole.r == r && hole.c == c)
                    {
                        index = i;
                        return CellKind.Hole;
                    }
                }
            }

            if (b.geckos != null)
            {
                for (int i = 0; i < b.geckos.Count; i++)
                {
                    GeckoData gecko = b.geckos[i];
                    if (gecko == null || gecko.cells == null)
                    {
                        continue;
                    }

                    for (int j = 0; j < gecko.cells.Count; j++)
                    {
                        CellData cell = gecko.cells[j];
                        if (cell != null && cell.r == r && cell.c == c)
                        {
                            index = i;
                            return CellKind.Gecko;
                        }
                    }
                }
            }

            if (b.objects != null)
            {
                for (int i = 0; i < b.objects.Count; i++)
                {
                    ObjectData obj = b.objects[i];
                    if (obj == null || obj.cells == null)
                    {
                        continue;
                    }

                    for (int j = 0; j < obj.cells.Count; j++)
                    {
                        CellData cell = obj.cells[j];
                        if (cell != null && cell.r == r && cell.c == c)
                        {
                            index = i;
                            return CellKind.Object;
                        }
                    }
                }
            }

            return CellKind.Empty;
        }

        /// <summary>
        /// Bật / tắt tường tại ô (<paramref name="r"/>, <paramref name="c"/>):
        /// ô trống trở thành tường, ô tường trở thành trống, ô đang có lỗ hoặc tắc kè trả về <c>false</c>.
        /// </summary>
        public static bool ToggleWall(BoardData b, int r, int c)
        {
            if (!IsInBounds(b, r, c))
            {
                return false;
            }

            EnsureLists(b);
            CellKind kind = GetCell(b, r, c, out int index);
            if (kind == CellKind.Empty)
            {
                RemoveFloor(b, r, c);
                b.walls.Add(new CellData { r = r, c = c });
                return true;
            }

            if (kind == CellKind.Wall)
            {
                b.walls.RemoveAt(index);
                return true;
            }

            return false;
        }

        /// <summary>
        /// Đặt tường (<paramref name="isWall"/> = <c>true</c>) lên ô trống hoặc gỡ tường (<c>false</c>) khỏi ô tường.
        /// Dùng khi kéo chuột vẽ / xóa tường liên tục theo trạng thái ô đầu tiên.
        /// </summary>
        public static bool SetWall(BoardData b, int r, int c, bool isWall)
        {
            if (!IsInBounds(b, r, c))
            {
                return false;
            }

            EnsureLists(b);
            CellKind kind = GetCell(b, r, c, out int index);
            if (isWall)
            {
                if (kind != CellKind.Empty)
                {
                    return false;
                }

                RemoveFloor(b, r, c);
                b.walls.Add(new CellData { r = r, c = c });
                return true;
            }

            if (kind != CellKind.Wall)
            {
                return false;
            }

            b.walls.RemoveAt(index);
            return true;
        }

        /// <summary>
        /// Đặt một lỗ mới tại ô trống (<paramref name="r"/>, <paramref name="c"/>) với màu đầu tiên <paramref name="colorKey"/>
        /// và loại <paramref name="kind"/> ("normal" hoặc "perm"). Trả về <c>false</c> nếu ô không trống hoặc khóa màu rỗng.
        /// </summary>
        public static bool PlaceHole(BoardData b, int r, int c, string colorKey, string kind)
        {
            if (!IsInBounds(b, r, c) || string.IsNullOrEmpty(colorKey))
            {
                return false;
            }

            EnsureLists(b);
            if (GetCell(b, r, c, out _) != CellKind.Empty)
            {
                return false;
            }

            string normalizedKind = kind == "perm" ? "perm" : "normal";
            RemoveFloor(b, r, c);
            b.holes.Add(new HoleData
            {
                r = r,
                c = c,
                colors = new List<string> { colorKey },
                kind = normalizedKind,
            });
            return true;
        }

        /// <summary>
        /// Đặt một viên đá có số (<see cref="MechanicKeys.Rock"/>) tại ô trống (<paramref name="r"/>, <paramref name="c"/>)
        /// với số lượt vỡ <paramref name="n"/> (≥ 1). Trả về <c>false</c> nếu ô không trống hoặc <paramref name="n"/> &lt; 1.
        /// </summary>
        public static bool PlaceRock(BoardData b, int r, int c, int n)
        {
            if (!IsInBounds(b, r, c) || n < 1)
            {
                return false;
            }

            EnsureLists(b);
            if (GetCell(b, r, c, out _) != CellKind.Empty)
            {
                return false;
            }

            b.objects.Add(new ObjectData
            {
                type = MechanicKeys.Rock,
                cells = new List<CellData>
                {
                    new CellData { r = r, c = c },
                },
                n = n,
            });
            return true;
        }

        /// <summary>
        /// Đặt một lỗ nhả tắc kè (<see cref="MechanicKeys.Spawner"/>) tại ô trống (<paramref name="r"/>, <paramref name="c"/>)
        /// với số lượt chờ <paramref name="n"/> (≥ 0) và thông số tắc kè sẽ sinh (<paramref name="color"/>, <paramref name="value"/> ≥ 1, <paramref name="len"/> trong 1..9).
        /// </summary>
        public static bool PlaceSpawner(BoardData b, int r, int c, int n, string color, int value, int len)
        {
            if (!IsInBounds(b, r, c)
                || n < 0
                || string.IsNullOrEmpty(color)
                || value < 1
                || len < 1
                || len > MaxBoardSize)
            {
                return false;
            }

            EnsureLists(b);
            if (GetCell(b, r, c, out _) != CellKind.Empty)
            {
                return false;
            }

            b.objects.Add(new ObjectData
            {
                type = MechanicKeys.Spawner,
                cells = new List<CellData>
                {
                    new CellData { r = r, c = c },
                },
                n = n,
                spec = new SpawnSpec
                {
                    color = color,
                    value = value,
                    len = len,
                },
            });
            return true;
        }

        /// <summary>
        /// Tìm chỉ số ô sàn màu tại (<paramref name="r"/>, <paramref name="c"/>) trong <see cref="BoardData.floors"/>,
        /// hoặc -1 nếu ô không có sàn màu / ngoài biên.
        /// </summary>
        public static int FindFloor(BoardData b, int r, int c)
        {
            if (!IsInBounds(b, r, c) || b.floors == null)
            {
                return -1;
            }

            for (int i = 0; i < b.floors.Count; i++)
            {
                FloorData floor = b.floors[i];
                if (floor != null && floor.r == r && floor.c == c)
                {
                    return i;
                }
            }

            return -1;
        }

        /// <summary>
        /// Đặt hoặc đổi màu một ô sàn màu tại (<paramref name="r"/>, <paramref name="c"/>).
        /// Chỉ đặt được trên ô trống hoặc ô đang có tắc kè (sàn nằm dưới); không đặt lên tường, lỗ hoặc vật thể cơ chế.
        /// Trả về <c>false</c> nếu không hợp lệ hoặc ô đã mang đúng màu <paramref name="colorKey"/>.
        /// </summary>
        public static bool SetFloor(BoardData b, int r, int c, string colorKey)
        {
            if (!IsInBounds(b, r, c) || string.IsNullOrEmpty(colorKey))
            {
                return false;
            }

            EnsureLists(b);
            CellKind kind = GetCell(b, r, c, out _);
            if (kind != CellKind.Empty && kind != CellKind.Gecko)
            {
                return false;
            }

            int existingIdx = FindFloor(b, r, c);
            if (existingIdx >= 0)
            {
                if (string.Equals(b.floors[existingIdx].color, colorKey, StringComparison.Ordinal))
                {
                    return false;
                }

                b.floors[existingIdx].color = colorKey;
                return true;
            }

            b.floors.Add(new FloorData
            {
                r = r,
                c = c,
                color = colorKey,
            });
            return true;
        }

        /// <summary>
        /// Gỡ ô sàn màu tại (<paramref name="r"/>, <paramref name="c"/>); trả về <c>true</c> nếu có sàn để gỡ.
        /// </summary>
        public static bool RemoveFloor(BoardData b, int r, int c)
        {
            int idx = FindFloor(b, r, c);
            if (idx < 0)
            {
                return false;
            }

            b.floors.RemoveAt(idx);
            return true;
        }

        /// <summary>
        /// Xóa đối tượng tại ô (<paramref name="r"/>, <paramref name="c"/>): tường, lỗ, toàn bộ tắc kè hoặc vật thể cơ chế.
        /// Không xóa sàn màu (sàn màu gỡ riêng bằng <see cref="RemoveFloor"/>).
        /// </summary>
        public static bool EraseAt(BoardData b, int r, int c)
        {
            if (!IsInBounds(b, r, c))
            {
                return false;
            }

            CellKind kind = GetCell(b, r, c, out int index);
            switch (kind)
            {
                case CellKind.Wall:
                    b.walls.RemoveAt(index);
                    return true;
                case CellKind.Hole:
                    b.holes.RemoveAt(index);
                    return true;
                case CellKind.Gecko:
                    b.geckos.RemoveAt(index);
                    return true;
                case CellKind.Object:
                    b.objects.RemoveAt(index);
                    return true;
                default:
                    return false;
            }
        }

        /// <summary>
        /// Bắt đầu vẽ một tắc kè mới 1 ô tại ô trống (<paramref name="r"/>, <paramref name="c"/>)
        /// với 1 đoạn màu <paramref name="colorKey"/>, giá trị <paramref name="value"/> (tối thiểu 1), độ dài 1.
        /// Trả về chỉ số tắc kè vừa thêm, hoặc -1 nếu không thể tạo.
        /// </summary>
        public static int BeginGecko(BoardData b, int r, int c, string colorKey, int value)
        {
            if (!IsInBounds(b, r, c) || string.IsNullOrEmpty(colorKey))
            {
                return -1;
            }

            EnsureLists(b);
            if (GetCell(b, r, c, out _) != CellKind.Empty)
            {
                return -1;
            }

            int safeValue = value < 1 ? 1 : value;
            GeckoData gecko = new GeckoData
            {
                cells = new List<CellData>
                {
                    new CellData { r = r, c = c },
                },
                segs = new List<SegmentData>
                {
                    new SegmentData
                    {
                        color = colorKey,
                        value = safeValue,
                        len = 1,
                    },
                },
            };

            b.geckos.Add(gecko);
            return b.geckos.Count - 1;
        }

        /// <summary>
        /// Nối thêm hoặc lùi bớt ô đuôi của tắc kè tại <paramref name="geckoIndex"/>:
        /// nếu (<paramref name="r"/>, <paramref name="c"/>) là ô kế cuối thân thì bỏ ô đuôi hiện tại;
        /// nếu là ô trống kề 4 hướng với đuôi hiện tại thì thêm vào đuôi;
        /// sau đó cập nhật lại độ dài các đoạn màu sao cho tổng <see cref="SegmentData.len"/> khớp số ô thân.
        /// </summary>
        public static bool ExtendGecko(BoardData b, int geckoIndex, int r, int c)
        {
            if (!IsInBounds(b, r, c) || b.geckos == null || geckoIndex < 0 || geckoIndex >= b.geckos.Count)
            {
                return false;
            }

            GeckoData gecko = b.geckos[geckoIndex];
            if (gecko == null || gecko.cells == null || gecko.cells.Count == 0)
            {
                return false;
            }

            int cellCount = gecko.cells.Count;
            if (cellCount >= 2)
            {
                CellData prevTail = gecko.cells[cellCount - 2];
                if (prevTail != null && prevTail.r == r && prevTail.c == c)
                {
                    gecko.cells.RemoveAt(cellCount - 1);
                    NormalizeSegments(gecko);
                    return true;
                }
            }

            CellData tail = gecko.cells[cellCount - 1];
            if (tail == null || !AreAdjacent4(tail.r, tail.c, r, c))
            {
                return false;
            }

            if (GetCell(b, r, c, out _) != CellKind.Empty)
            {
                return false;
            }

            gecko.cells.Add(new CellData { r = r, c = c });
            NormalizeSegments(gecko);
            return true;
        }

        /// <summary>
        /// Đảo ngược đầu và đuôi của tắc kè (đảo cả chuỗi ô thân lẫn thứ tự các đoạn màu).
        /// </summary>
        public static bool ReverseGecko(GeckoData g)
        {
            if (g == null || g.cells == null || g.cells.Count < 2)
            {
                return false;
            }

            g.cells.Reverse();
            if (g.segs != null && g.segs.Count > 1)
            {
                g.segs.Reverse();
            }

            return true;
        }

        /// <summary>
        /// Đổi kích thước bảng (kẹp trong 1..9), loại bỏ tường / lỗ nằm ngoài biên mới
        /// và xóa toàn bộ tắc kè có bất kỳ ô thân nào vượt ra ngoài bảng.
        /// </summary>
        public static bool ResizeBoard(BoardData b, int rows, int cols)
        {
            if (b == null)
            {
                return false;
            }

            int clampedRows = Math.Max(MinBoardSize, Math.Min(MaxBoardSize, rows));
            int clampedCols = Math.Max(MinBoardSize, Math.Min(MaxBoardCols, cols));

            b.rows = clampedRows;
            b.cols = clampedCols;
            EnsureLists(b);

            for (int i = b.walls.Count - 1; i >= 0; i--)
            {
                CellData wall = b.walls[i];
                if (wall == null || !IsInBounds(b, wall.r, wall.c))
                {
                    b.walls.RemoveAt(i);
                }
            }

            for (int i = b.holes.Count - 1; i >= 0; i--)
            {
                HoleData hole = b.holes[i];
                if (hole == null || !IsInBounds(b, hole.r, hole.c))
                {
                    b.holes.RemoveAt(i);
                }
            }

            for (int i = b.geckos.Count - 1; i >= 0; i--)
            {
                GeckoData gecko = b.geckos[i];
                if (gecko == null || gecko.cells == null || gecko.cells.Count == 0)
                {
                    b.geckos.RemoveAt(i);
                    continue;
                }

                bool outOfBounds = false;
                for (int j = 0; j < gecko.cells.Count; j++)
                {
                    CellData cell = gecko.cells[j];
                    if (cell == null || !IsInBounds(b, cell.r, cell.c))
                    {
                        outOfBounds = true;
                        break;
                    }
                }

                if (outOfBounds)
                {
                    b.geckos.RemoveAt(i);
                }
            }

            for (int i = b.objects.Count - 1; i >= 0; i--)
            {
                ObjectData obj = b.objects[i];
                if (obj == null || obj.cells == null || obj.cells.Count == 0)
                {
                    b.objects.RemoveAt(i);
                    continue;
                }

                bool outOfBounds = false;
                for (int j = 0; j < obj.cells.Count; j++)
                {
                    CellData cell = obj.cells[j];
                    if (cell == null || !IsInBounds(b, cell.r, cell.c))
                    {
                        outOfBounds = true;
                        break;
                    }
                }

                if (outOfBounds)
                {
                    b.objects.RemoveAt(i);
                }
            }

            for (int i = b.floors.Count - 1; i >= 0; i--)
            {
                FloorData floor = b.floors[i];
                if (floor == null || !IsInBounds(b, floor.r, floor.c))
                {
                    b.floors.RemoveAt(i);
                }
            }

            return true;
        }

        /// <summary>
        /// Chuẩn hóa độ dài <see cref="SegmentData.len"/> của các đoạn màu cho khớp tổng số ô thân:
        /// dồn phần thiếu / dư vào đoạn cuối, loại bỏ các đoạn có <c>len &lt;= 0</c> nhưng luôn giữ tối thiểu 1 đoạn.
        /// </summary>
        public static void NormalizeSegments(GeckoData g)
        {
            if (g == null || g.segs == null || g.segs.Count == 0)
            {
                return;
            }

            for (int i = g.segs.Count - 1; i >= 0; i--)
            {
                if (g.segs[i] == null)
                {
                    g.segs.RemoveAt(i);
                }
            }

            if (g.segs.Count == 0)
            {
                return;
            }

            for (int i = g.segs.Count - 1; i >= 0 && g.segs.Count > 1; i--)
            {
                if (g.segs[i].len <= 0)
                {
                    g.segs.RemoveAt(i);
                }
            }

            int cellCount = g.cells != null ? g.cells.Count : 0;
            int totalLen = 0;
            for (int i = 0; i < g.segs.Count; i++)
            {
                totalLen += g.segs[i].len;
            }

            int diff = cellCount - totalLen;
            if (diff > 0)
            {
                g.segs[g.segs.Count - 1].len += diff;
                return;
            }

            int excess = -diff;
            while (excess > 0 && g.segs.Count > 0)
            {
                SegmentData last = g.segs[g.segs.Count - 1];
                if (last.len > excess)
                {
                    last.len -= excess;
                    excess = 0;
                }
                else if (g.segs.Count > 1)
                {
                    excess -= last.len;
                    g.segs.RemoveAt(g.segs.Count - 1);
                }
                else
                {
                    last.len = cellCount > 0 ? cellCount : 0;
                    excess = 0;
                }
            }
        }

        /// <summary>
        /// Tính bảng cân bằng màu cho từng khóa trong bảng màu tranh (giữ nguyên thứ tự palette)
        /// cộng thêm các khóa lạ xuất hiện trên tranh hoặc màn chơi.
        /// </summary>
        public static List<ColorBalance> ComputeBalance(LevelData level, PictureData picture)
        {
            List<ColorBalance> result = new List<ColorBalance>();
            Dictionary<string, int> keyToIndex = new Dictionary<string, int>();

            int GetOrAdd(string key)
            {
                if (!keyToIndex.TryGetValue(key, out int idx))
                {
                    idx = result.Count;
                    keyToIndex[key] = idx;
                    result.Add(new ColorBalance
                    {
                        key = key,
                        picturePixels = 0,
                        geckoValue = 0,
                        geckoCount = 0,
                        holeCount = 0,
                    });
                }

                return idx;
            }

            if (picture != null)
            {
                if (picture.palette != null)
                {
                    for (int i = 0; i < picture.palette.Count; i++)
                    {
                        PaletteEntry entry = picture.palette[i];
                        if (entry != null && !string.IsNullOrEmpty(entry.key))
                        {
                            GetOrAdd(entry.key);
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

                            int idx = GetOrAdd(ch.ToString());
                            ColorBalance balance = result[idx];
                            balance.picturePixels++;
                            result[idx] = balance;
                        }
                    }
                }
            }

            if (level != null && level.board != null)
            {
                HashSet<string> seen = new HashSet<string>();

                if (level.board.geckos != null)
                {
                    for (int i = 0; i < level.board.geckos.Count; i++)
                    {
                        GeckoData gecko = level.board.geckos[i];
                        if (gecko == null)
                        {
                            continue;
                        }

                        seen.Clear();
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
                                int idx = GetOrAdd(key);
                                ColorBalance balance = result[idx];
                                balance.geckoValue += seg.value;
                                if (seen.Add(key))
                                {
                                    balance.geckoCount++;
                                }

                                result[idx] = balance;
                            }
                        }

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
                                int idx = GetOrAdd(key);
                                ColorBalance balance = result[idx];
                                balance.geckoValue += layer.value;
                                if (seen.Add(key))
                                {
                                    balance.geckoCount++;
                                }

                                result[idx] = balance;
                            }
                        }
                    }
                }

                if (level.board.objects != null)
                {
                    for (int i = 0; i < level.board.objects.Count; i++)
                    {
                        ObjectData obj = level.board.objects[i];
                        if (obj == null || obj.type != MechanicKeys.Spawner || obj.spec == null)
                        {
                            continue;
                        }

                        string key = obj.spec.color ?? string.Empty;
                        int idx = GetOrAdd(key);
                        ColorBalance balance = result[idx];
                        balance.geckoValue += obj.spec.value;
                        balance.geckoCount++;
                        result[idx] = balance;
                    }
                }

                if (level.board.holes != null)
                {
                    for (int i = 0; i < level.board.holes.Count; i++)
                    {
                        HoleData hole = level.board.holes[i];
                        if (hole == null || hole.colors == null)
                        {
                            continue;
                        }

                        seen.Clear();
                        for (int j = 0; j < hole.colors.Count; j++)
                        {
                            string key = hole.colors[j] ?? string.Empty;
                            int idx = GetOrAdd(key);
                            if (seen.Add(key))
                            {
                                ColorBalance balance = result[idx];
                                balance.holeCount++;
                                result[idx] = balance;
                            }
                        }
                    }
                }
            }

            return result;
        }

        /// <summary>
        /// Gợi ý giá trị pixel còn thiếu cho màu <paramref name="key"/> (<c>picturePixels - geckoValue</c>, tối thiểu 0).
        /// </summary>
        public static int SuggestValue(LevelData level, PictureData picture, string key)
        {
            if (string.IsNullOrEmpty(key))
            {
                return 0;
            }

            List<ColorBalance> balances = ComputeBalance(level, picture);
            for (int i = 0; i < balances.Count; i++)
            {
                if (balances[i].key == key)
                {
                    int remaining = balances[i].picturePixels - balances[i].geckoValue;
                    return remaining > 0 ? remaining : 0;
                }
            }

            return 0;
        }

        /// <summary>
        /// Tạo bản sao sâu độc lập của <see cref="LevelData"/> thông qua tuần tự hóa JSON (dùng cho ngăn xếp Hoàn tác).
        /// </summary>
        public static LevelData Clone(LevelData src)
        {
            if (src == null)
            {
                return null;
            }

            return LevelData.FromJson(src.ToJson());
        }

        private static bool IsInBounds(BoardData b, int r, int c)
        {
            return b != null && r >= 0 && r < b.rows && c >= 0 && c < b.cols;
        }

        private static bool AreAdjacent4(int r1, int c1, int r2, int c2)
        {
            int dr = r1 - r2;
            int dc = c1 - c2;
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

        private static void EnsureLists(BoardData b)
        {
            if (b.walls == null)
            {
                b.walls = new List<CellData>();
            }

            if (b.holes == null)
            {
                b.holes = new List<HoleData>();
            }

            if (b.geckos == null)
            {
                b.geckos = new List<GeckoData>();
            }

            if (b.objects == null)
            {
                b.objects = new List<ObjectData>();
            }

            if (b.floors == null)
            {
                b.floors = new List<FloorData>();
            }
        }
    }
}
