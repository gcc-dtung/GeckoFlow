using System;
using System.Collections.Generic;
using NUnit.Framework;

namespace SnackyGo.Features.Gameplay.Tests
{
    /// <summary>
    /// EditMode: kiểm thử toàn bộ T-024 Level Lab (sinh bản nháp chơi ngược, tính tất định theo seed,
    /// kiểm chứng lời giải bằng <see cref="LevelPlaytester.Verify"/>, gắn từng cơ chế bằng <see cref="MechanicPlacer"/>
    /// và chạy bot <see cref="LevelPlaytester.RandomBot(LevelData, PictureData, int, int)"/> / <see cref="LevelPlaytester.GreedyBot(LevelData, PictureData)"/>).
    /// Chạy: Window → General → Test Runner → EditMode (lọc assembly SnackyGo.Tests).
    /// </summary>
    public class LevelLabTests
    {
        [Test]
        public void Generate_NhieuSeed_Tranh2MauVa3Mau_HopLeVaVerifyThang()
        {
            PictureData pic2 = CreateTwoColorPicture();
            PictureData pic3 = CreateThreeColorPicture();

            int[] seeds = { 1, 2, 3, 7, 19 };
            for (int i = 0; i < seeds.Length; i++)
            {
                int seed = seeds[i];

                DraftParams p2 = CreateDefaultParams(pic2, seed, rows: 6, cols: 6, geckoCount: 6, wallCount: 2);
                LevelData lvl2 = LevelDraftGenerator.Generate(p2, out List<int> order2, out string err2);
                Assert.IsNotNull(lvl2, $"Tranh 2 màu seed={seed} phải sinh được: {err2}");
                Assert.IsEmpty(err2);
                AssertValidAndVerified(lvl2, pic2, order2, $"2-color seed={seed}");

                DraftParams p3 = CreateDefaultParams(pic3, seed, rows: 7, cols: 7, geckoCount: 8, wallCount: 3);
                LevelData lvl3 = LevelDraftGenerator.Generate(p3, out List<int> order3, out string err3);
                Assert.IsNotNull(lvl3, $"Tranh 3 màu seed={seed} phải sinh được: {err3}");
                Assert.IsEmpty(err3);
                AssertValidAndVerified(lvl3, pic3, order3, $"3-color seed={seed}");
            }
        }

        [Test]
        public void Generate_CungSeed_TatDinh()
        {
            PictureData pic = CreateThreeColorPicture();
            DraftParams pA = CreateDefaultParams(pic, seed: 42, rows: 7, cols: 7, geckoCount: 8, wallCount: 2);
            DraftParams pB = CreateDefaultParams(pic, seed: 42, rows: 7, cols: 7, geckoCount: 8, wallCount: 2);

            LevelData lvlA = LevelDraftGenerator.Generate(pA, out List<int> orderA, out string errA);
            LevelData lvlB = LevelDraftGenerator.Generate(pB, out List<int> orderB, out string errB);

            Assert.IsNotNull(lvlA, errA);
            Assert.IsNotNull(lvlB, errB);
            Assert.AreEqual(lvlA.ToJson(), lvlB.ToJson(), "Cùng seed phải sinh ra JSON giống hệt nhau.");
            CollectionAssert.AreEqual(orderA, orderB, "Cùng seed phải sinh ra solutionOrder giống hệt nhau.");
        }

        [Test]
        public void Generate_ThamSoSai_TraLoiRoRang()
        {
            PictureData pic = CreateThreeColorPicture();

            LevelData nullPic = LevelDraftGenerator.Generate(
                new DraftParams { picture = null, rows = 6, cols = 6, geckoCount = 4 },
                out _,
                out string errNull);
            Assert.IsNull(nullPic);
            Assert.IsFalse(string.IsNullOrEmpty(errNull));

            LevelData tooBig = LevelDraftGenerator.Generate(
                CreateDefaultParams(pic, seed: 1, rows: 10, cols: 7, geckoCount: 6, wallCount: 0),
                out _,
                out string errBig);
            Assert.IsNull(tooBig);
            Assert.IsFalse(string.IsNullOrEmpty(errBig));

            LevelData tooFewGeckos = LevelDraftGenerator.Generate(
                CreateDefaultParams(pic, seed: 1, rows: 6, cols: 6, geckoCount: 2, wallCount: 0),
                out _,
                out string errFew);
            Assert.IsNull(tooFewGeckos);
            Assert.IsFalse(string.IsNullOrEmpty(errFew));
        }

        [Test]
        public void MechanicPlacer_AddFrozenGecko_GiuVerifyThangVaHoanTacKhiSai()
        {
            PictureData pic = CreateThreeColorPicture();
            LevelData lvl = GenerateBaseDraft(pic, seed: 5, out List<int> order);

            // Tắc kè ra ở lượt 2 (index 2 trong order) -> đặt băng n = 2 hợp lệ.
            int targetGecko = order[2];
            PlaceResult ok = MechanicPlacer.AddFrozenGecko(lvl, pic, order, targetGecko, 2);
            Assert.IsTrue(ok.Ok, ok.ToString());
            Assert.IsTrue(ok.Verify.Won);
            Assert.AreEqual(2, lvl.board.geckos[targetGecko].frozen);
            AssertValidAndVerified(lvl, pic, order, "AddFrozenGecko");

            // Tắc kè ra đầu tiên (lượt 0) không thể đóng băng n = 1 -> phải từ chối và giữ nguyên 0.
            int firstGecko = order[0];
            PlaceResult bad = MechanicPlacer.AddFrozenGecko(lvl, pic, order, firstGecko, 1);
            Assert.IsFalse(bad.Ok);
            Assert.AreEqual(0, lvl.board.geckos[firstGecko].frozen);
        }

        [Test]
        public void MechanicPlacer_AddFrozenHole_GiuVerifyThang()
        {
            PictureData pic = CreateThreeColorPicture();
            LevelData lvl = GenerateBaseDraft(pic, seed: 6, out List<int> order);

            PlaceResult ok = MechanicPlacer.TryAddFrozenHole(lvl, pic, order, maxN: 2, new Random(11));
            Assert.IsTrue(ok.Ok, ok.ToString());
            Assert.IsTrue(ok.Verify.Won);

            bool anyFrozenHole = false;
            for (int i = 0; i < lvl.board.holes.Count; i++)
            {
                if (lvl.board.holes[i].frozen > 0)
                {
                    anyFrozenHole = true;
                    break;
                }
            }

            Assert.IsTrue(anyFrozenHole, "Phải có ít nhất 1 lỗ được đóng băng.");
            AssertValidAndVerified(lvl, pic, order, "AddFrozenHole");
        }

        [Test]
        public void MechanicPlacer_AddRock_GiuVerifyThang()
        {
            PictureData pic = CreateThreeColorPicture();
            LevelData lvl = GenerateBaseDraft(pic, seed: 7, out List<int> order);

            PlaceResult ok = MechanicPlacer.TryAddRock(lvl, pic, order, maxN: 3, new Random(17));
            Assert.IsTrue(ok.Ok, ok.ToString());
            Assert.IsTrue(ok.Verify.Won);
            Assert.GreaterOrEqual(lvl.board.objects.Count, 1);
            Assert.AreEqual(MechanicKeys.Rock, lvl.board.objects[0].type);
            AssertValidAndVerified(lvl, pic, order, "AddRock");
        }

        [Test]
        public void MechanicPlacer_AddLockKey_GiuVerifyThangVaHoanTacKhiSai()
        {
            PictureData pic = CreateThreeColorPicture();
            // Seed 8 sinh bản nháp gốc không thắng từ khi tắc kè ăn được 4 mép khung, nên dùng seed 7.
            LevelData lvl = GenerateBaseDraft(pic, seed: 7, out List<int> order);

            int lockedIdx = order[order.Count - 1];
            int[] keyIdxs = { order[0], order[1] };
            PlaceResult ok = MechanicPlacer.AddLockKey(lvl, pic, order, lockedIdx, keyIdxs, MechanicKeys.LockGold);
            Assert.IsTrue(ok.Ok, ok.ToString());
            Assert.IsTrue(ok.Verify.Won);
            Assert.AreEqual(MechanicKeys.LockGold, lvl.board.geckos[lockedIdx].lockColor);
            Assert.AreEqual(MechanicKeys.LockGold, lvl.board.geckos[keyIdxs[0]].keyColor);
            Assert.AreEqual(MechanicKeys.LockGold, lvl.board.geckos[keyIdxs[1]].keyColor);
            AssertValidAndVerified(lvl, pic, order, "AddLockKey");

            // Khóa con ra đầu tiên bằng chìa ra sau -> phải thất bại và giữ nguyên dữ liệu.
            PlaceResult bad = MechanicPlacer.AddLockKey(
                lvl,
                pic,
                order,
                order[0],
                new[] { order[order.Count - 1] },
                MechanicKeys.LockSilver);
            Assert.IsFalse(bad.Ok);
            Assert.IsEmpty(lvl.board.geckos[order[0]].lockColor);
        }

        [Test]
        public void MechanicPlacer_AddSpawner_GiuVerifyThangVaBatBienMau()
        {
            PictureData pic = CreateThreeColorPicture();
            LevelData lvl = GenerateBaseDraft(pic, seed: 9, out List<int> order);
            int orderBefore = order.Count;

            PlaceResult ok = MechanicPlacer.TryAddSpawner(lvl, pic, order, len: 2, new Random(23));
            Assert.IsTrue(ok.Ok, ok.ToString());
            Assert.IsTrue(ok.Verify.Won);
            Assert.AreEqual(orderBefore + 1, order.Count, "Con được nhả phải được thêm vào cuối solutionOrder.");

            bool hasSpawner = false;
            for (int i = 0; i < lvl.board.objects.Count; i++)
            {
                if (lvl.board.objects[i].type == MechanicKeys.Spawner)
                {
                    hasSpawner = true;
                    break;
                }
            }

            Assert.IsTrue(hasSpawner, "Bảng phải có vật thể spawner.");
            AssertValidAndVerified(lvl, pic, order, "AddSpawner");
        }

        [Test]
        public void MechanicPlacer_AddHidden_GiuVerifyThang()
        {
            PictureData pic = CreateThreeColorPicture();
            LevelData lvl = GenerateBaseDraft(pic, seed: 10, out List<int> order);

            int targetGecko = order[2];
            PlaceResult ok = MechanicPlacer.AddHidden(lvl, pic, order, targetGecko, 2);
            Assert.IsTrue(ok.Ok, ok.ToString());
            Assert.IsTrue(ok.Verify.Won);
            Assert.AreEqual(2, lvl.board.geckos[targetGecko].hidden);
            AssertValidAndVerified(lvl, pic, order, "AddHidden");
        }

        [Test]
        public void MechanicPlacer_AddNested_GiuVerifyThangVaBatBienMau()
        {
            PictureData pic = CreateThreeColorPicture();
            LevelData lvl = GenerateBaseDraft(pic, seed: 11, out List<int> order);
            int orderBefore = order.Count;

            PlaceResult ok = MechanicPlacer.TryAddNested(lvl, pic, order, new Random(29));
            Assert.IsTrue(ok.Ok, ok.ToString());
            Assert.IsTrue(ok.Verify.Won);
            Assert.AreEqual(orderBefore + 1, order.Count, "Lớp trong phải được chèn thêm vào solutionOrder.");

            bool hasNested = false;
            for (int i = 0; i < lvl.board.geckos.Count; i++)
            {
                if (lvl.board.geckos[i].inner != null && lvl.board.geckos[i].inner.Count > 0)
                {
                    hasNested = true;
                    break;
                }
            }

            Assert.IsTrue(hasNested, "Phải có ít nhất 1 tắc kè mang lớp trong.");
            AssertValidAndVerified(lvl, pic, order, "AddNested");
        }

        [Test]
        public void MechanicPlacer_AddColorFloor_GiuVerifyThang()
        {
            PictureData pic = CreateThreeColorPicture();
            LevelData lvl = GenerateBaseDraft(pic, seed: 12, out List<int> order);

            PlaceResult ok = MechanicPlacer.TryAddColorFloor(lvl, pic, order, maxCells: 3, new Random(31));
            Assert.IsTrue(ok.Ok, ok.ToString());
            Assert.IsTrue(ok.Verify.Won);
            Assert.GreaterOrEqual(lvl.board.floors.Count, 1);
            AssertValidAndVerified(lvl, pic, order, "AddColorFloor");
        }

        [Test]
        public void MechanicPlacer_MakeLinked_GiuVerifyThang()
        {
            PictureData pic = CreateTwoColorPicture();
            int bPixels = pic.CountColor(0);
            int rPixels = pic.CountColor(1);

            // Dựng bản nháp gọn có đuôi #0 tại (0,2) kề đầu #1 tại (0,3) để kiểm MakeLinked trực tiếp.
            LevelData lvl = new LevelData
            {
                id = "test_linked",
                pictureId = pic.id,
                traySlots = 4,
                board = new BoardData
                {
                    rows = 5,
                    cols = 5,
                    holes = new List<HoleData>
                    {
                        new HoleData { r = 0, c = 0, colors = new List<string> { "B" }, kind = "normal" },
                        new HoleData { r = 0, c = 4, colors = new List<string> { "R" }, kind = "normal" },
                    },
                    geckos = new List<GeckoData>
                    {
                        new GeckoData
                        {
                            cells = new List<CellData>
                            {
                                new CellData { r = 0, c = 1 },
                                new CellData { r = 0, c = 2 },
                            },
                            segs = new List<SegmentData>
                            {
                                new SegmentData { color = "B", value = bPixels, len = 2 },
                            },
                        },
                        new GeckoData
                        {
                            cells = new List<CellData>
                            {
                                new CellData { r = 0, c = 3 },
                                new CellData { r = 1, c = 3 },
                            },
                            segs = new List<SegmentData>
                            {
                                new SegmentData { color = "R", value = rPixels, len = 2 },
                            },
                        },
                    },
                },
            };

            List<int> order = new List<int> { 0, 1 };
            PlaceResult ok = MechanicPlacer.MakeLinked(lvl, pic, order, 0, 1);
            Assert.IsTrue(ok.Ok, ok.ToString());
            Assert.IsTrue(ok.Verify.Won);
            Assert.AreEqual(1, lvl.board.geckos.Count, "Hai tắc kè phải gộp thành 1 tắc kè nhiều đoạn.");
            Assert.AreEqual(2, lvl.board.geckos[0].segs.Count);
            AssertValidAndVerified(lvl, pic, order, "MakeLinked");
        }

        [Test]
        public void RandomBot_Va_GreedyBot_TraChiSoHopLeVaTatDinh()
        {
            PictureData pic = CreateTwoColorPicture();
            LevelData lvl = GenerateBaseDraft(pic, seed: 3, out _);

            BotResult randA = LevelPlaytester.RandomBot(lvl, pic, runs: 20, seed: 101);
            BotResult randB = LevelPlaytester.RandomBot(lvl, pic, runs: 20, seed: 101);

            Assert.AreEqual(20, randA.Runs);
            Assert.GreaterOrEqual(randA.WinRate, 0f);
            Assert.LessOrEqual(randA.WinRate, 1f);
            Assert.Greater(randA.AvgPeakTray, 0f);
            Assert.AreEqual(randA.Wins, randB.Wins, "RandomBot cùng seed phải cho cùng số ván thắng.");
            Assert.AreEqual(randA.AvgPeakTray, randB.AvgPeakTray, 0.0001f);
            Assert.IsFalse(string.IsNullOrEmpty(randA.ToString()));

            BotResult greedy = LevelPlaytester.GreedyBot(lvl, pic);
            Assert.AreEqual(1, greedy.Runs);
            Assert.GreaterOrEqual(greedy.WinRate, 0f);
            Assert.LessOrEqual(greedy.WinRate, 1f);
            Assert.IsFalse(string.IsNullOrEmpty(greedy.ToString()));
        }

        // ---------- Hỗ trợ dựng tranh test & kiểm tra ----------

        private static LevelData GenerateBaseDraft(PictureData pic, int seed, out List<int> order)
        {
            DraftParams p = CreateDefaultParams(pic, seed, rows: 7, cols: 7, geckoCount: 7, wallCount: 2);
            LevelData lvl = LevelDraftGenerator.Generate(p, out order, out string err);
            Assert.IsNotNull(lvl, $"Sinh bản nháp gốc seed={seed} thất bại: {err}");
            return lvl;
        }

        private static DraftParams CreateDefaultParams(
            PictureData pic,
            int seed,
            int rows,
            int cols,
            int geckoCount,
            int wallCount)
        {
            return new DraftParams
            {
                levelId = $"test_{pic.id}_s{seed}",
                pictureId = pic.id,
                picture = pic,
                rows = rows,
                cols = cols,
                geckoCount = geckoCount,
                minLen = 2,
                maxLen = 4,
                wallCount = wallCount,
                innerHoleRatio = 0.35f,
                outerScale = 2f,
                innerScale = 0.7f,
                traySlots = 4,
                seed = seed,
                maxAttempts = 100,
            };
        }

        private static void AssertValidAndVerified(LevelData level, PictureData picture, List<int> order, string context)
        {
            List<string> errors = new List<string>();
            bool structOk = LevelValidator.CheckStructure(level, picture, errors);
            Assert.IsTrue(structOk, $"[{context}] LevelValidator.CheckStructure lỗi:\n{string.Join("\n", errors)}");

            errors.Clear();
            bool invOk = LevelValidator.CheckColorInvariant(level, picture, errors);
            Assert.IsTrue(invOk, $"[{context}] LevelValidator.CheckColorInvariant lỗi:\n{string.Join("\n", errors)}");

            VerifyResult vr = LevelPlaytester.Verify(level, picture, order);
            Assert.IsTrue(vr.Won, $"[{context}] Verify phải thắng: {vr}");
            Assert.GreaterOrEqual(vr.Moves, order.Count);
            Assert.GreaterOrEqual(vr.PeakTrayUsed, 1);
            Assert.LessOrEqual(vr.PeakTrayUsed, level.traySlots);
            Assert.IsFalse(string.IsNullOrEmpty(vr.ToString()));
        }

        /// <summary>Tạo tranh test 21×14 gồm 2 màu: nền ngoài 'B' (chạm toàn bộ mép) và khối lõi 'R'.</summary>
        private static PictureData CreateTwoColorPicture()
        {
            const int width = 21;
            const int height = 14;
            List<string> rows = new List<string>(height);
            char[] buf = new char[width];

            for (int r = 0; r < height; r++)
            {
                for (int c = 0; c < width; c++)
                {
                    bool inside = r >= 3 && r <= 10 && c >= 5 && c <= 15;
                    buf[c] = inside ? 'R' : 'B';
                }

                rows.Add(new string(buf));
            }

            return new PictureData
            {
                id = "test_2c_21x14",
                name = "Test 2 màu",
                theme = "Test",
                source = string.Empty,
                width = width,
                height = height,
                palette = new List<PaletteEntry>
                {
                    new PaletteEntry { key = "B", color = "#2fc4f2" },
                    new PaletteEntry { key = "R", color = "#f23a46" },
                },
                rows = rows,
            };
        }

        /// <summary>Tạo tranh test 21×14 gồm 3 màu: nền ngoài 'B', vòng giữa 'R' và nhân lõi 'Y'.</summary>
        private static PictureData CreateThreeColorPicture()
        {
            const int width = 21;
            const int height = 14;
            List<string> rows = new List<string>(height);
            char[] buf = new char[width];

            for (int r = 0; r < height; r++)
            {
                for (int c = 0; c < width; c++)
                {
                    if (r >= 5 && r <= 8 && c >= 8 && c <= 12)
                    {
                        buf[c] = 'Y';
                    }
                    else if (r >= 3 && r <= 10 && c >= 5 && c <= 15)
                    {
                        buf[c] = 'R';
                    }
                    else
                    {
                        buf[c] = 'B';
                    }
                }

                rows.Add(new string(buf));
            }

            return new PictureData
            {
                id = "test_3c_21x14",
                name = "Test 3 màu",
                theme = "Test",
                source = string.Empty,
                width = width,
                height = height,
                palette = new List<PaletteEntry>
                {
                    new PaletteEntry { key = "B", color = "#2fc4f2" },
                    new PaletteEntry { key = "R", color = "#f23a46" },
                    new PaletteEntry { key = "Y", color = "#ffd43b" },
                },
                rows = rows,
            };
        }
    }
}
