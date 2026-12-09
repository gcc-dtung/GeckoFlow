using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEngine;

namespace SnackyGo.Features.Gameplay
{
    /// <summary>
    /// Công cụ Editor sinh 2 màn chơi mẫu (<c>sample_01.json</c>, <c>sample_02.json</c>)
    /// từ 2 tranh placeholder 21x14 đã xuất, bảo đảm bất biến màu đúng theo cấu tạo và giải được ngay.
    /// </summary>
    public static class SampleLevelMaker
    {
        /// <summary>Thư mục lưu các file JSON màn chơi.</summary>
        public const string OutputDirectory = "Assets/_Project/Data/Levels";

        private const int BoardSize = 7;

        private readonly struct ColorCount
        {
            public readonly string Key;
            public readonly int Count;

            public ColorCount(string key, int count)
            {
                Key = key;
                Count = count;
            }
        }

        /// <summary>
        /// Đọc 2 tranh placeholder 21x14 (tự xuất nếu chưa có), đếm pixel từng màu,
        /// tạo <c>sample_01.json</c> và <c>sample_02.json</c>, kiểm tra bằng <see cref="LevelValidator"/> rồi ghi ra đĩa.
        /// </summary>
        [MenuItem("Tools/SnackyGo/Gameplay/Make Sample Levels", priority = 101)]
        public static void MakeSampleLevels()
        {
            string pic1Path = Path.Combine(PlaceholderPictureBaker.OutputDirectory, "placeholder_1_21x14.json");
            string pic2Path = Path.Combine(PlaceholderPictureBaker.OutputDirectory, "placeholder_2_21x14.json");

            if (!File.Exists(pic1Path) || !File.Exists(pic2Path))
            {
                PlaceholderPictureBaker.BakeAll();
            }

            PictureData pic1 = PictureData.FromJson(File.ReadAllText(pic1Path));
            PictureData pic2 = PictureData.FromJson(File.ReadAllText(pic2Path));

            LevelData level1 = BuildSampleLevel("sample_01", pic1, splitLargestColor: false);
            LevelData level2 = BuildSampleLevel("sample_02", pic2, splitLargestColor: true);

            ValidateOrThrow(level1, pic1);
            ValidateOrThrow(level2, pic2);

            Directory.CreateDirectory(OutputDirectory);
            UTF8Encoding utf8NoBom = new UTF8Encoding(false);
            File.WriteAllText(Path.Combine(OutputDirectory, "sample_01.json"), level1.ToJson(), utf8NoBom);
            File.WriteAllText(Path.Combine(OutputDirectory, "sample_02.json"), level2.ToJson(), utf8NoBom);

            AssetDatabase.Refresh();
            Debug.Log(
                $"[SampleLevelMaker] Đã tạo sample_01.json ({level1.board.geckos.Count} tắc kè) " +
                $"và sample_02.json ({level2.board.geckos.Count} tắc kè) trong {OutputDirectory}.");
        }

        /// <summary>
        /// Dựng một màn chơi mẫu 7x7 giải được trực tiếp từ <paramref name="picture"/>:
        /// mỗi màu 1 tắc kè thẳng dài 2–3 nằm cạnh lỗ ở đầu hàng; khi <paramref name="splitLargestColor"/> bật thì
        /// tách màu nhiều pixel nhất thành 2 tắc kè riêng.
        /// </summary>
        public static LevelData BuildSampleLevel(string levelId, PictureData picture, bool splitLargestColor)
        {
            if (picture == null)
            {
                throw new ArgumentNullException(nameof(picture));
            }

            List<ColorCount> counts = CollectColorCounts(picture);
            List<ColorCount> geckoSpecs = BuildGeckoSpecs(counts, splitLargestColor);

            if (geckoSpecs.Count > BoardSize * 2)
            {
                throw new InvalidOperationException(
                    $"Số tắc kè ({geckoSpecs.Count}) vượt quá sức chứa tối đa ({BoardSize * 2}) của bảng {BoardSize}x{BoardSize}.");
            }

            BoardData board = new BoardData
            {
                rows = BoardSize,
                cols = BoardSize,
                walls = new List<CellData>(),
                holes = new List<HoleData>(),
                geckos = new List<GeckoData>(),
            };

            // Nếu số tắc kè <= số hàng (7): mỗi tắc kè nằm một hàng riêng, dài 3 (lỗ ở cột 0, thân ở cột 1..3).
            // Nếu số tắc kè > số hàng (ví dụ 8 ở sample_02 do Cầu vồng có 7 màu và tách màu lớn nhất):
            // các hàng dưới cùng chứa 2 tắc kè thẳng dài 2 đối xứng ở hai đầu hàng (cột 0..2 và cột 4..6, chừa cột 3 trống).
            int pairedRows = geckoSpecs.Count > BoardSize ? geckoSpecs.Count - BoardSize : 0;
            int singleRows = geckoSpecs.Count - pairedRows * 2;
            bool[,] used = new bool[BoardSize, BoardSize];

            int specIndex = 0;
            for (int r = 0; r < singleRows; r++)
            {
                ColorCount spec = geckoSpecs[specIndex++];
                AddLeftRowGecko(board, used, r, spec.Key, spec.Count, bodyLength: 3);
            }

            for (int p = 0; p < pairedRows; p++)
            {
                int r = singleRows + p;
                ColorCount leftSpec = geckoSpecs[specIndex++];
                ColorCount rightSpec = geckoSpecs[specIndex++];
                AddLeftRowGecko(board, used, r, leftSpec.Key, leftSpec.Count, bodyLength: 2);
                AddRightRowGecko(board, used, r, rightSpec.Key, rightSpec.Count, bodyLength: 2);
            }

            AddNonBlockingWalls(board, used, maxWalls: 3);

            return new LevelData
            {
                id = levelId,
                pictureId = picture.id,
                hard = false,
                introMechanics = new List<string>(),
                traySlots = 4,
                board = board,
            };
        }

        private static List<ColorCount> CollectColorCounts(PictureData picture)
        {
            List<ColorCount> result = new List<ColorCount>();
            if (picture.palette == null)
            {
                return result;
            }

            for (int i = 0; i < picture.palette.Count; i++)
            {
                PaletteEntry entry = picture.palette[i];
                if (entry == null || string.IsNullOrEmpty(entry.key))
                {
                    continue;
                }

                int count = picture.CountColor(i);
                if (count > 0)
                {
                    result.Add(new ColorCount(entry.key, count));
                }
            }

            return result;
        }

        private static List<ColorCount> BuildGeckoSpecs(List<ColorCount> counts, bool splitLargestColor)
        {
            if (!splitLargestColor || counts.Count == 0)
            {
                return new List<ColorCount>(counts);
            }

            int largestIndex = 0;
            for (int i = 1; i < counts.Count; i++)
            {
                if (counts[i].Count > counts[largestIndex].Count)
                {
                    largestIndex = i;
                }
            }

            ColorCount largest = counts[largestIndex];
            if (largest.Count < 2)
            {
                return new List<ColorCount>(counts);
            }

            // Đưa các màu còn lại lên trước, đặt 2 nửa của màu lớn nhất ở cuối để nằm chung cặp đối xứng đẹp mắt khi vượt 7 con.
            List<ColorCount> specs = new List<ColorCount>(counts.Count + 1);
            for (int i = 0; i < counts.Count; i++)
            {
                if (i != largestIndex)
                {
                    specs.Add(counts[i]);
                }
            }

            int firstHalf = largest.Count / 2;
            int secondHalf = largest.Count - firstHalf;
            specs.Add(new ColorCount(largest.Key, firstHalf));
            specs.Add(new ColorCount(largest.Key, secondHalf));
            return specs;
        }

        private static void AddLeftRowGecko(
            BoardData board,
            bool[,] used,
            int row,
            string colorKey,
            int value,
            int bodyLength)
        {
            board.holes.Add(new HoleData
            {
                r = row,
                c = 0,
                colors = new List<string> { colorKey },
                kind = "normal",
            });
            used[row, 0] = true;

            List<CellData> cells = new List<CellData>(bodyLength);
            for (int i = 0; i < bodyLength; i++)
            {
                int col = 1 + i;
                cells.Add(new CellData { r = row, c = col });
                used[row, col] = true;
            }

            board.geckos.Add(new GeckoData
            {
                cells = cells,
                segs = new List<SegmentData>
                {
                    new SegmentData
                    {
                        color = colorKey,
                        value = value,
                        len = bodyLength,
                    },
                },
            });
        }

        private static void AddRightRowGecko(
            BoardData board,
            bool[,] used,
            int row,
            string colorKey,
            int value,
            int bodyLength)
        {
            int holeCol = BoardSize - 1;
            board.holes.Add(new HoleData
            {
                r = row,
                c = holeCol,
                colors = new List<string> { colorKey },
                kind = "normal",
            });
            used[row, holeCol] = true;

            List<CellData> cells = new List<CellData>(bodyLength);
            for (int i = 0; i < bodyLength; i++)
            {
                int col = holeCol - 1 - i;
                cells.Add(new CellData { r = row, c = col });
                used[row, col] = true;
            }

            board.geckos.Add(new GeckoData
            {
                cells = cells,
                segs = new List<SegmentData>
                {
                    new SegmentData
                    {
                        color = colorKey,
                        value = value,
                        len = bodyLength,
                    },
                },
            });
        }

        private static void AddNonBlockingWalls(BoardData board, bool[,] used, int maxWalls)
        {
            // Đặt vài ô tường ở mép phải (cột cuối) của các hàng không có lỗ bên phải để trang trí, không cản bất kỳ đường nào.
            int[,] candidates =
            {
                { 0, BoardSize - 1 },
                { 2, BoardSize - 1 },
                { BoardSize - 1, BoardSize - 1 },
                { BoardSize - 1, BoardSize - 2 },
                { 4, BoardSize - 1 },
            };

            int added = 0;
            for (int i = 0; i < candidates.GetLength(0) && added < maxWalls; i++)
            {
                int r = candidates[i, 0];
                int c = candidates[i, 1];
                if (!used[r, c])
                {
                    used[r, c] = true;
                    board.walls.Add(new CellData { r = r, c = c });
                    added++;
                }
            }
        }

        private static void ValidateOrThrow(LevelData level, PictureData picture)
        {
            List<string> errors = new List<string>();
            bool structureOk = LevelValidator.CheckStructure(level, picture, errors);
            bool colorOk = LevelValidator.CheckColorInvariant(level, picture, errors);

            if (!structureOk || !colorOk)
            {
                throw new InvalidOperationException(
                    $"Màn mẫu '{level.id}' không hợp lệ:\n- " + string.Join("\n- ", errors));
            }
        }
    }
}
