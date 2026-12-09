using System.Collections.Generic;
using UnityEngine;

namespace SnackyGo.Features.Gameplay
{
    /// <summary>
    /// Nới tranh sang 2 bên bằng pixel thật (cần ăn) cho tranh lấp kín khung rộng của bố cục SnakyLayout.
    /// Số pixel thêm được cộng vào các đoạn tắc kè cùng màu nên tổng màu tranh / tắc kè vẫn khớp.
    /// </summary>
    public static class PictureWiden
    {
        /// <summary>Giá trị <c>fillKey</c> nghĩa là soi gương các cột mép (mặc định): tranh kéo dài tự nhiên, ô trống giữ trống.</summary>
        public const char MirrorFill = '|';

        /// <summary>Tỉ lệ rộng / cao khung tranh (gồm hành lang) muốn đạt: khung ~500 px × tranh ~350 px trên màn 16:9.</summary>
        public const float TargetAspect = 1.4f;

        /// <summary>Số cột thêm mỗi bên để tranh gần <see cref="TargetAspect"/> (không vượt <see cref="PictureData.MaxWidth"/>).</summary>
        public static int SuggestColumnsPerSide(int width, int height)
        {
            float rows = height + PictureModel.BottomCorridorRows - PictureModel.TopCorridorRow;
            float wantedColumns = (TargetAspect * rows) - (2 * PictureModel.SideCorridorWidth);
            int perSide = Mathf.Max(0, Mathf.RoundToInt((wantedColumns - width) * 0.5f));
            return Mathf.Min(perSide, Mathf.Max(0, (PictureData.MaxWidth - width) / 2));
        }

        /// <summary>Màu tô gợi ý: màu gặp nhiều nhất ở 2 cột ngoài cùng (bỏ ô trống '.'), không có thì màu nhiều nhất cả tranh.</summary>
        public static char SuggestFillKey(PictureData picture)
        {
            var edge = new Dictionary<char, int>();
            var all = new Dictionary<char, int>();
            foreach (string row in picture.rows)
            {
                for (int x = 0; x < row.Length; x++)
                {
                    char c = row[x];
                    if (c == '.')
                    {
                        continue;
                    }

                    all[c] = all.TryGetValue(c, out int a) ? a + 1 : 1;
                    if (x == 0 || x == row.Length - 1)
                    {
                        edge[c] = edge.TryGetValue(c, out int e) ? e + 1 : 1;
                    }
                }
            }

            return MostCommon(edge.Count > 0 ? edge : all);
        }

        /// <summary>
        /// Thêm <paramref name="perSide"/> cột vào mỗi bên tranh: soi gương cột mép (<see cref="MirrorFill"/>) hoặc tô 1 màu
        /// <paramref name="fillKey"/>. Pixel thêm của mỗi màu chia đều cho các đoạn tắc kè màu đó.
        /// Không sửa gì và trả false (kèm lỗi) khi không làm được.
        /// </summary>
        public static bool TryWiden(PictureData picture, LevelData level, int perSide, char fillKey, out string error)
        {
            error = null;
            if (perSide <= 0)
            {
                error = "Số cột thêm phải > 0.";
                return false;
            }

            if (picture.width + (2 * perSide) > PictureData.MaxWidth)
            {
                error = $"Tranh sẽ rộng {picture.width + (2 * perSide)} > {PictureData.MaxWidth} cột.";
                return false;
            }

            bool mirror = fillKey == MirrorFill;
            if (mirror && perSide > picture.width)
            {
                error = $"Soi gương cần tranh rộng ≥ {perSide} cột.";
                return false;
            }

            if (!mirror && !picture.palette.Exists(p => p.key == fillKey.ToString()))
            {
                error = $"Màu '{fillKey}' không có trong bảng màu tranh.";
                return false;
            }

            var newRows = new List<string>(picture.rows.Count);
            var added = new Dictionary<string, int>();
            foreach (string row in picture.rows)
            {
                string left = mirror ? Reverse(row.Substring(0, perSide)) : new string(fillKey, perSide);
                string right = mirror ? Reverse(row.Substring(row.Length - perSide)) : new string(fillKey, perSide);
                Count(left, added);
                Count(right, added);
                newRows.Add(left + row + right);
            }

            var segsByColor = new Dictionary<string, List<SegmentData>>();
            if (level?.board?.geckos != null)
            {
                foreach (GeckoData gecko in level.board.geckos)
                {
                    foreach (SegmentData seg in gecko.segs)
                    {
                        if (!segsByColor.TryGetValue(seg.color, out List<SegmentData> list))
                        {
                            segsByColor[seg.color] = list = new List<SegmentData>();
                        }

                        list.Add(seg);
                    }
                }
            }

            foreach (string color in added.Keys)
            {
                if (!segsByColor.ContainsKey(color))
                {
                    error = $"Không có tắc kè màu '{color}' để nhận thêm pixel.";
                    return false;
                }
            }

            picture.rows = newRows;
            picture.width += 2 * perSide;
            foreach (KeyValuePair<string, int> pair in added)
            {
                List<SegmentData> segs = segsByColor[pair.Key];
                for (int i = 0; i < segs.Count; i++)
                {
                    segs[i].value += (pair.Value / segs.Count) + (i < pair.Value % segs.Count ? 1 : 0);
                }
            }

            return true;
        }

        private static string Reverse(string text)
        {
            char[] chars = text.ToCharArray();
            System.Array.Reverse(chars);
            return new string(chars);
        }

        private static void Count(string cells, Dictionary<string, int> counts)
        {
            foreach (char c in cells)
            {
                if (c != '.')
                {
                    string key = c.ToString();
                    counts[key] = counts.TryGetValue(key, out int n) ? n + 1 : 1;
                }
            }
        }

        private static char MostCommon(Dictionary<char, int> counts)
        {
            char best = '.';
            int bestCount = -1;
            foreach (KeyValuePair<char, int> pair in counts)
            {
                if (pair.Value > bestCount)
                {
                    best = pair.Key;
                    bestCount = pair.Value;
                }
            }

            return best;
        }
    }
}
