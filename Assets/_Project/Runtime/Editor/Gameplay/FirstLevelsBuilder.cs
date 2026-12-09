using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEngine;
using Random = System.Random;

namespace SnackyGo.Features.Gameplay
{
    /// <summary>
    /// Dựng 10 màn đầu (T-024, GDD 6.1 + 6.2) bằng Level Lab: mỗi màn thử nhiều seed, giữ bản giải được (Verify)
    /// có tỉ lệ thắng của bot chơi bừa gần dải mục tiêu nhất, gắn cơ chế theo lộ trình, ghi JSON vào <c>Data/Levels</c>.
    /// Chạy lại được bất cứ lúc nào (tất định theo seed); tinh chỉnh tay sau bằng Level Editor.
    /// </summary>
    public static class FirstLevelsBuilder
    {
        private const string LevelsFolder = "Assets/_Project/Data/Levels";
        private const string DatabasePath = "Assets/_Project/Data/Config/LevelDatabase.asset";
        private const int BotRuns = 60;

        /// <summary>Mô tả 1 màn: tranh, cỡ bảng, số tắc kè, cơ chế gắn thêm, dải tỉ lệ thắng mục tiêu của bot chơi bừa.</summary>
        public sealed class LevelSpec
        {
            public string Id;
            public string PictureId;
            public int Rows;
            public int Cols;
            public int Geckos;
            public int MinLen;
            public int MaxLen;
            public int Walls;
            public float InnerHoleRatio;
            public bool Hard;
            public float TargetMin;
            public float TargetMax;
            public string[] Mechanics = Array.Empty<string>();
            public string[] IntroMechanics = Array.Empty<string>();
            public int SeedFrom = 1;
            public int SeedCount = 30;
        }

        /// <summary>Lộ trình màn 3–10 (màn 1–2 là màn tutorial, dựng riêng trong <see cref="BuildTutorialLevel"/>).</summary>
        public static LevelSpec[] Specs()
        {
            return new[]
            {
                new LevelSpec { Id = "level_03", PictureId = "placeholder_4_27x18", Rows = 7, Cols = 7, Geckos = 9, MinLen = 2, MaxLen = 4, Walls = 2, InnerHoleRatio = 0.45f, TargetMin = 0.6f, TargetMax = 0.85f, Mechanics = new[] { "frozen_gecko", "frozen_gecko" }, IntroMechanics = new[] { "frozen_gecko" } },
                new LevelSpec { Id = "level_04", PictureId = "placeholder_6_27x18", Rows = 8, Cols = 7, Geckos = 9, MinLen = 2, MaxLen = 4, Walls = 3, InnerHoleRatio = 0.45f, TargetMin = 0.55f, TargetMax = 0.8f, Mechanics = new[] { "rock", "frozen_hole" }, IntroMechanics = new[] { MechanicKeys.Rock, "frozen_hole" } },
                new LevelSpec { Id = "level_05", PictureId = "placeholder_8_27x18", Rows = 8, Cols = 8, Geckos = 10, MinLen = 2, MaxLen = 5, Walls = 3, InnerHoleRatio = 0.45f, Hard = true, TargetMin = 0.25f, TargetMax = 0.45f, Mechanics = new[] { "lock_key" }, IntroMechanics = new[] { "lock_key" } },
                new LevelSpec { Id = "level_06", PictureId = "placeholder_7_27x18", Rows = 8, Cols = 7, Geckos = 9, MinLen = 2, MaxLen = 4, Walls = 2, InnerHoleRatio = 0.45f, TargetMin = 0.6f, TargetMax = 0.85f, Mechanics = new[] { "spawner", "frozen_gecko" }, IntroMechanics = new[] { MechanicKeys.Spawner } },
                new LevelSpec { Id = "level_07", PictureId = "placeholder_5_27x18", Rows = 8, Cols = 7, Geckos = 10, MinLen = 2, MaxLen = 4, Walls = 3, InnerHoleRatio = 0.45f, TargetMin = 0.5f, TargetMax = 0.75f, Mechanics = new[] { "hidden", "rock" }, IntroMechanics = new[] { MechanicKeys.HiddenColor } },
                new LevelSpec { Id = "level_08", PictureId = "placeholder_3_27x18", Rows = 8, Cols = 8, Geckos = 10, MinLen = 2, MaxLen = 4, Walls = 3, InnerHoleRatio = 0.45f, TargetMin = 0.5f, TargetMax = 0.75f, Mechanics = new[] { "nested", "lock_key" }, IntroMechanics = new[] { MechanicKeys.Nested } },
                new LevelSpec { Id = "level_09", PictureId = "placeholder_9_27x18", Rows = 8, Cols = 8, Geckos = 10, MinLen = 2, MaxLen = 4, Walls = 5, SeedFrom = 31, SeedCount = 60, InnerHoleRatio = 0.45f, TargetMin = 0.5f, TargetMax = 0.7f, Mechanics = new[] { "color_floor", "spawner" }, IntroMechanics = new[] { MechanicKeys.ColorFloor } },
                new LevelSpec { Id = "level_10", PictureId = "placeholder_2_27x18", Rows = 9, Cols = 8, Geckos = 11, MinLen = 2, MaxLen = 5, Walls = 4, InnerHoleRatio = 0.45f, Hard = true, TargetMin = 0.25f, TargetMax = 0.45f, Mechanics = new[] { "linked", "frozen_hole", "hidden" }, IntroMechanics = new[] { MechanicKeys.Linked } },
            };
        }

        [MenuItem("Tools/SnackyGo/Gameplay/Build First 10 Levels", priority = 105)]
        public static void BuildAllMenu()
        {
            Debug.Log("[FirstLevelsBuilder]\n" + BuildAll(true));
        }

        /// <summary>Dựng 2 màn tutorial + 8 màn 3–10, ghi JSON; <paramref name="writeDatabase"/> thì đặt đúng 10 màn vào LevelDatabase.</summary>
        public static string BuildAll(bool writeDatabase)
        {
            StringBuilder report = new StringBuilder();
            List<string> ids = new List<string>();

            report.AppendLine(BuildTutorialLevel(1, out string t1));
            ids.Add(t1);
            report.AppendLine(BuildTutorialLevel(2, out string t2));
            ids.Add(t2);

            foreach (LevelSpec spec in Specs())
            {
                report.AppendLine(BuildLevel(spec, out bool ok));
                if (ok)
                {
                    ids.Add(spec.Id);
                }
            }

            AssetDatabase.Refresh();
            if (writeDatabase)
            {
                report.AppendLine(WriteDatabase(ids));
            }

            return report.ToString();
        }

        /// <summary>Dựng 1 màn theo <paramref name="spec"/>; trả 1 dòng báo cáo.</summary>
        public static string BuildLevel(LevelSpec spec, out bool ok)
        {
            ok = false;
            PictureData picture = LoadPicture(spec.PictureId);
            if (picture == null)
            {
                return $"{spec.Id}: không tìm thấy tranh {spec.PictureId}";
            }

            LevelData best = null;
            float bestScore = float.MaxValue;
            string bestInfo = null;
            string lastError = null;

            for (int seed = spec.SeedFrom; seed < spec.SeedFrom + spec.SeedCount; seed++)
            {
                DraftParams p = new DraftParams
                {
                    levelId = spec.Id,
                    pictureId = spec.PictureId,
                    picture = picture,
                    rows = spec.Rows,
                    cols = spec.Cols,
                    geckoCount = spec.Geckos,
                    minLen = spec.MinLen,
                    maxLen = spec.MaxLen,
                    wallCount = spec.Walls,
                    innerHoleRatio = spec.InnerHoleRatio,
                    traySlots = TrayModel.DefaultUnlocked,
                    seed = seed,
                    hard = spec.Hard,
                };

                LevelData level = LevelDraftGenerator.Generate(p, out List<int> order, out string error);
                if (level == null)
                {
                    lastError = error;
                    continue;
                }

                if (!ApplyMechanics(level, picture, order, spec.Mechanics, seed, out string mechError))
                {
                    lastError = mechError;
                    continue;
                }

                VerifyResult verify = LevelPlaytester.Verify(level, picture, order);
                if (!verify.Won)
                {
                    lastError = "Verify: " + verify;
                    continue;
                }

                BotResult bot = LevelPlaytester.RandomBot(level, picture, BotRuns, seed * 31 + 7);
                float target = (spec.TargetMin + spec.TargetMax) * 0.5f;
                bool inBand = bot.WinRate >= spec.TargetMin && bot.WinRate <= spec.TargetMax;
                float score = Mathf.Abs(bot.WinRate - target) - (inBand ? 1f : 0f);
                if (score < bestScore)
                {
                    bestScore = score;
                    best = level;
                    bestInfo = $"seed {seed}, bot {bot.WinRate:P0} ({bot.Wins}/{bot.Runs}), {verify}";
                }

                if (inBand && Mathf.Abs(bot.WinRate - target) < 0.05f)
                {
                    break;
                }
            }

            if (best == null)
            {
                return $"{spec.Id}: KHÔNG dựng được ({lastError})";
            }

            best.id = spec.Id;
            best.hard = spec.Hard;
            best.introMechanics = new List<string>(spec.IntroMechanics);
            WriteLevel(best);
            ok = true;
            return $"{spec.Id} [{spec.PictureId}{(spec.Hard ? ", ☠" : string.Empty)}]: {bestInfo}";
        }

        /// <summary>
        /// Màn tutorial 1–2 theo GDD 6.2 (7–8 tắc kè, 21×14): sinh như màn thường, bước tutorial chỉ con ra đầu tiên / thứ hai theo lời giải.
        /// </summary>
        public static string BuildTutorialLevel(int number, out string id)
        {
            id = number == 1 ? "tut_01" : "tut_02";
            string pictureId = number == 1 ? "tut_flag_21x14" : "tut_box_21x14";
            PictureData picture = LoadPicture(pictureId);
            if (picture == null)
            {
                return $"{id}: không tìm thấy tranh {pictureId}";
            }

            for (int seed = 1; seed < 80; seed++)
            {
                DraftParams p = new DraftParams
                {
                    levelId = id,
                    pictureId = pictureId,
                    picture = picture,
                    rows = 7,
                    cols = 6,
                    geckoCount = number == 1 ? 7 : 8,
                    minLen = 2,
                    maxLen = 3,
                    wallCount = number == 1 ? 0 : 2,
                    innerHoleRatio = 0f,
                    traySlots = TrayModel.DefaultUnlocked,
                    seed = seed,
                };

                LevelData level = LevelDraftGenerator.Generate(p, out List<int> order, out _);
                if (level == null || order.Count < 2)
                {
                    continue;
                }

                // Màn 2 dạy thứ tự màu: con ra đầu tiên phải là màu ngoài (B, bọc màu đỏ).
                GeckoData first = level.board.geckos[order[0]];
                if (number == 2 && first.segs[0].color != "B")
                {
                    continue;
                }

                VerifyResult verify = LevelPlaytester.Verify(level, picture, order);
                if (!verify.Won)
                {
                    continue;
                }

                BotResult bot = LevelPlaytester.RandomBot(level, picture, BotRuns, seed);
                if (bot.WinRate < (number == 1 ? 0.9f : 0.75f))
                {
                    continue;
                }

                level.id = id;
                level.tutorial = number == 1 ? TutorialSteps1(level, order) : TutorialSteps2(level, order);
                WriteLevel(level);
                return $"{id} [{pictureId}]: seed {seed}, bot {bot.WinRate:P0}, {verify}";
            }

            return $"{id}: KHÔNG dựng được (không seed nào đạt)";
        }

        private static List<TutorialStepData> TutorialSteps1(LevelData level, List<int> order)
        {
            string c0 = ColorName(level.board.geckos[order[0]].segs[0].color);
            string c1 = ColorName(level.board.geckos[order[1]].segs[0].color);
            return new List<TutorialStepData>
            {
                new TutorialStepData { kind = "drag", gecko = order[0], message = $"Kéo đầu tắc kè {c0} vào lỗ cùng màu" },
                new TutorialStepData { kind = "info", message = "Tắc kè sẽ bò lên tranh ăn các ô cùng màu với nó", highlightColor = level.board.geckos[order[0]].segs[0].color, duration = 3.5f },
                new TutorialStepData { kind = "drag", gecko = order[1], message = $"Giờ tới tắc kè {c1}" },
                new TutorialStepData { kind = "info", message = "Tự đưa các con còn lại vào lỗ để ăn hết tranh nhé!", duration = 2.5f },
            };
        }

        private static List<TutorialStepData> TutorialSteps2(LevelData level, List<int> order)
        {
            return new List<TutorialStepData>
            {
                new TutorialStepData { kind = "info", message = "Màu đỏ đang bị màu xanh bọc kín. Ô đang sáng là ô tắc kè ăn được ngay", highlightColor = "B" },
                new TutorialStepData { kind = "drag", gecko = order[0], message = "Đưa tắc kè xanh vào trước để mở đường" },
                new TutorialStepData { kind = "info", message = "Đưa con đỏ lên sớm, khay sẽ đầy vì nó chưa có gì để ăn. Ăn bớt màu xanh, màu đỏ sẽ lộ ra", duration = 4f },
            };
        }

        private static string ColorName(string key)
        {
            switch (key)
            {
                case "Y": return "vàng";
                case "G": return "xanh lá";
                case "B": return "xanh";
                case "R": return "đỏ";
                default: return key;
            }
        }

        private static bool ApplyMechanics(LevelData level, PictureData picture, List<int> order, string[] mechanics, int seed, out string error)
        {
            error = null;
            Random rng = new Random(seed * 977 + 13);
            foreach (string m in mechanics)
            {
                PlaceResult r;
                switch (m)
                {
                    case "frozen_gecko": r = MechanicPlacer.TryAddFrozenGecko(level, picture, order, 3, rng); break;
                    case "frozen_hole": r = MechanicPlacer.TryAddFrozenHole(level, picture, order, 3, rng); break;
                    case "rock": r = MechanicPlacer.TryAddRock(level, picture, order, 3, rng); break;
                    case "lock_key": r = MechanicPlacer.TryAddLockKey(level, picture, order, 2, MechanicKeys.LockGold, rng); break;
                    case "spawner": r = MechanicPlacer.TryAddSpawner(level, picture, order, 3, rng); break;
                    case "hidden": r = MechanicPlacer.TryAddHidden(level, picture, order, 3, rng); break;
                    case "nested": r = MechanicPlacer.TryAddNested(level, picture, order, rng); break;
                    case "color_floor": r = MechanicPlacer.TryAddColorFloor(level, picture, order, 4, rng); break;
                    case "linked": r = MechanicPlacer.TryMakeLinked(level, picture, order, rng); break;
                    default: error = "Cơ chế lạ: " + m; return false;
                }

                if (!r.Ok)
                {
                    error = m + ": " + r.Message;
                    return false;
                }
            }

            return true;
        }

        private static PictureData LoadPicture(string id)
        {
            LevelDatabase db = AssetDatabase.LoadAssetAtPath<LevelDatabase>(DatabasePath);
            return db != null ? db.GetPicture(id) : null;
        }

        private static void WriteLevel(LevelData level)
        {
            string path = $"{LevelsFolder}/{level.id}.json";
            File.WriteAllText(path, level.ToJson(), new UTF8Encoding(false));
            AssetDatabase.ImportAsset(path);
        }

        private static string WriteDatabase(List<string> ids)
        {
            LevelDatabase db = AssetDatabase.LoadAssetAtPath<LevelDatabase>(DatabasePath);
            SerializedObject so = new SerializedObject(db);
            SerializedProperty levels = so.FindProperty("levels");
            levels.ClearArray();
            for (int i = 0; i < ids.Count; i++)
            {
                TextAsset asset = AssetDatabase.LoadAssetAtPath<TextAsset>($"{LevelsFolder}/{ids[i]}.json");
                levels.InsertArrayElementAtIndex(i);
                levels.GetArrayElementAtIndex(i).objectReferenceValue = asset;
            }

            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(db);
            AssetDatabase.SaveAssets();
            return "LevelDatabase: " + string.Join(", ", ids);
        }
    }
}
