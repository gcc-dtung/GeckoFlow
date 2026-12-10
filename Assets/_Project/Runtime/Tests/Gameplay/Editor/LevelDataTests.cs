using System;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace SnackyGo.Features.Gameplay.Tests
{
    /// <summary>
    /// EditMode: kiểm thử tầng dữ liệu màn chơi và tranh pixel
    /// (<see cref="PictureData"/>, <see cref="LevelData"/>, <see cref="LevelBuilder"/>,
    /// <see cref="LevelValidator"/> và <see cref="LevelDatabase"/>).
    /// Chạy: Window → General → Test Runner → EditMode (lọc assembly SnackyGo.Tests).
    /// </summary>
    public class LevelDataTests
    {
        [TestCase(20, 20, true)]
        [TestCase(30, 32, true)]
        [TestCase(20, 32, true)]
        [TestCase(30, 20, true)]
        [TestCase(23, 27, true)]
        [TestCase(21, 14, true)]
        [TestCase(15, 15, true)]
        [TestCase(14, 15, false)]
        [TestCase(15, 14, false)]
        [TestCase(31, 20, false)]
        [TestCase(30, 33, false)]
        public void CheckStructure_PictureDimensions_RespectNewRangeAndLegacy(int width, int height, bool expected)
        {
            PictureData picture = CreateValid21x14Picture();
            picture.width = width;
            picture.height = height;
            picture.rows.Clear();
            for (int row = 0; row < height; row++)
            {
                picture.rows.Add(new string('R', width));
            }

            var errors = new List<string>();
            Assert.AreEqual(expected, LevelValidator.CheckStructure(CreateValidLevelFor21x14(), picture, errors), string.Join("; ", errors));
        }

        private static PictureData CreateSmallPicture()
        {
            return new PictureData
            {
                id = "small_pic",
                name = "Tranh nhỏ",
                theme = "Test",
                source = "https://example.com/level/1",
                width = 3,
                height = 2,
                palette = new List<PaletteEntry>
                {
                    new PaletteEntry { key = "R", color = "#f23a46" },
                    new PaletteEntry { key = "B", color = "#2fc4f2" },
                },
                rows = new List<string>
                {
                    "RR.",
                    "RBB",
                },
            };
        }

        private static PictureData CreateValid21x14Picture()
        {
            // 21x14 = 294 pixel: 10 hàng trên màu R (210), 4 hàng dưới màu B (84).
            List<string> rows = new List<string>(14);
            string redRow = new string('R', 21);
            string blueRow = new string('B', 21);
            for (int r = 0; r < 10; r++)
            {
                rows.Add(redRow);
            }

            for (int r = 0; r < 4; r++)
            {
                rows.Add(blueRow);
            }

            return new PictureData
            {
                id = "valid_21x14",
                name = "Tranh hợp lệ",
                theme = "Test",
                source = string.Empty,
                width = 21,
                height = 14,
                palette = new List<PaletteEntry>
                {
                    new PaletteEntry { key = "R", color = "#f23a46" },
                    new PaletteEntry { key = "B", color = "#2fc4f2" },
                },
                rows = rows,
            };
        }

        private static LevelData CreateValidLevelFor21x14()
        {
            return new LevelData
            {
                id = "lvl_valid",
                pictureId = "valid_21x14",
                hard = false,
                introMechanics = new List<string> { "frozen_gecko" },
                traySlots = 4,
                board = new BoardData
                {
                    rows = 5,
                    cols = 5,
                    walls = new List<CellData>
                    {
                        new CellData { r = 4, c = 4 },
                    },
                    holes = new List<HoleData>
                    {
                        new HoleData { r = 0, c = 0, colors = new List<string> { "R" }, kind = "normal" },
                        new HoleData { r = 2, c = 0, colors = new List<string> { "B" }, kind = "perm" },
                    },
                    geckos = new List<GeckoData>
                    {
                        new GeckoData
                        {
                            cells = new List<CellData>
                            {
                                new CellData { r = 0, c = 1 },
                                new CellData { r = 0, c = 2 },
                                new CellData { r = 0, c = 3 },
                            },
                            segs = new List<SegmentData>
                            {
                                new SegmentData { color = "R", value = 210, len = 3 },
                            },
                        },
                        new GeckoData
                        {
                            cells = new List<CellData>
                            {
                                new CellData { r = 2, c = 1 },
                                new CellData { r = 2, c = 2 },
                            },
                            segs = new List<SegmentData>
                            {
                                new SegmentData { color = "B", value = 84, len = 2 },
                            },
                        },
                    },
                },
            };
        }

        [Test]
        public void PictureData_RoundTripJson_GiuNguyenDuLieuVaDemMauDung()
        {
            PictureData original = CreateSmallPicture();
            string json = original.ToJson();
            PictureData restored = PictureData.FromJson(json);

            Assert.AreEqual(original.id, restored.id);
            Assert.AreEqual(original.name, restored.name);
            Assert.AreEqual(original.theme, restored.theme);
            Assert.AreEqual(original.source, restored.source);
            Assert.AreEqual(original.width, restored.width);
            Assert.AreEqual(original.height, restored.height);
            Assert.AreEqual(2, restored.palette.Count);
            Assert.AreEqual("R", restored.palette[0].key);
            Assert.AreEqual("#f23a46", restored.palette[0].color);
            Assert.AreEqual("B", restored.palette[1].key);
            Assert.AreEqual("#2fc4f2", restored.palette[1].color);
            Assert.AreEqual(2, restored.rows.Count);
            Assert.AreEqual("RR.", restored.rows[0]);
            Assert.AreEqual("RBB", restored.rows[1]);

            Assert.AreEqual(0, restored.PaletteIndexOf('R'));
            Assert.AreEqual(1, restored.PaletteIndexOf('B'));
            Assert.AreEqual(-1, restored.PaletteIndexOf('Z'));
            Assert.AreEqual(3, restored.CountColor(0));
            Assert.AreEqual(2, restored.CountColor(1));
            Assert.AreEqual(0, restored.CountColor(99));
        }

        [Test]
        public void LevelData_RoundTripJson_GiuNguyenBangTuongLoVaTacKe()
        {
            LevelData original = CreateValidLevelFor21x14();
            original.hard = true;
            original.board.holes[0].colors.Add("B");

            string json = original.ToJson();
            LevelData restored = LevelData.FromJson(json);

            Assert.AreEqual(original.id, restored.id);
            Assert.AreEqual(original.pictureId, restored.pictureId);
            Assert.IsTrue(restored.hard);
            Assert.AreEqual(1, restored.introMechanics.Count);
            Assert.AreEqual("frozen_gecko", restored.introMechanics[0]);
            Assert.AreEqual(4, restored.traySlots);

            Assert.IsNotNull(restored.board);
            Assert.AreEqual(5, restored.board.rows);
            Assert.AreEqual(5, restored.board.cols);
            Assert.AreEqual(1, restored.board.walls.Count);
            Assert.AreEqual(4, restored.board.walls[0].r);
            Assert.AreEqual(4, restored.board.walls[0].c);

            Assert.AreEqual(2, restored.board.holes.Count);
            Assert.AreEqual("normal", restored.board.holes[0].kind);
            Assert.AreEqual(2, restored.board.holes[0].colors.Count);
            Assert.AreEqual("R", restored.board.holes[0].colors[0]);
            Assert.AreEqual("B", restored.board.holes[0].colors[1]);
            Assert.AreEqual("perm", restored.board.holes[1].kind);

            Assert.AreEqual(2, restored.board.geckos.Count);
            Assert.AreEqual(3, restored.board.geckos[0].cells.Count);
            Assert.AreEqual(210, restored.board.geckos[0].segs[0].value);
            Assert.AreEqual(3, restored.board.geckos[0].segs[0].len);
        }

        [Test]
        public void LevelBuilder_BuildPictureVaBuildBoard_DungModelChinhXac()
        {
            PictureData picture = CreateSmallPicture();
            LevelData level = new LevelData
            {
                id = "mini",
                pictureId = picture.id,
                traySlots = 4,
                board = new BoardData
                {
                    rows = 4,
                    cols = 4,
                    walls = new List<CellData> { new CellData { r = 3, c = 3 } },
                    holes = new List<HoleData>
                    {
                        new HoleData { r = 0, c = 0, colors = new List<string> { "R", "B" }, kind = "normal" },
                        new HoleData { r = 2, c = 0, colors = new List<string> { "B" }, kind = "perm" },
                    },
                    geckos = new List<GeckoData>
                    {
                        new GeckoData
                        {
                            cells = new List<CellData>
                            {
                                new CellData { r = 0, c = 1 },
                                new CellData { r = 0, c = 2 },
                                new CellData { r = 0, c = 3 },
                            },
                            segs = new List<SegmentData>
                            {
                                new SegmentData { color = "R", value = 3, len = 2 },
                                new SegmentData { color = "B", value = 2, len = 1 },
                            },
                        },
                    },
                },
            };

            PictureModel picModel = LevelBuilder.BuildPicture(picture);
            Assert.AreEqual(3, picModel.Width);
            Assert.AreEqual(2, picModel.Height);
            Assert.AreEqual(5, picModel.PixelsLeft);
            Assert.AreEqual(0, picModel.ColorAt(0, 0));
            Assert.AreEqual(PictureModel.Empty, picModel.ColorAt(0, 2));
            Assert.AreEqual(1, picModel.ColorAt(1, 2));

            BoardModel board = LevelBuilder.BuildBoard(level, picture);
            Assert.AreEqual(4, board.Rows);
            Assert.AreEqual(4, board.Cols);
            Assert.IsTrue(board.IsWall(new Cell(3, 3)));
            Assert.IsFalse(board.IsWall(new Cell(0, 0)));

            Assert.AreEqual(2, board.Holes.Count);
            Assert.AreEqual(HoleKind.Normal, board.Holes[0].Kind);
            Assert.AreEqual(2, board.Holes[0].Colors.Count);
            Assert.AreEqual(0, board.Holes[0].Colors[0]);
            Assert.AreEqual(1, board.Holes[0].Colors[1]);
            Assert.AreEqual(HoleKind.Permanent, board.Holes[1].Kind);

            Assert.AreEqual(1, board.Geckos.Count);
            Gecko gecko = board.Geckos[0];
            Assert.AreEqual(3, gecko.Cells.Count);
            Assert.AreEqual(new Cell(0, 1), gecko.Cells[0]);
            Assert.AreEqual(2, gecko.Segments.Count);
            Assert.AreEqual(0, gecko.Segments[0].Color);
            Assert.AreEqual(3, gecko.Segments[0].Value);
            Assert.AreEqual(2, gecko.Segments[0].Length);
            Assert.AreEqual(1, gecko.Segments[1].Color);
            Assert.AreEqual(2, gecko.Segments[1].Value);
            Assert.AreEqual(1, gecko.Segments[1].Length);

            // Kiểm tra tắc kè dựng ra hoạt động được ngay trên BoardModel.
            StepResult step = board.TryStep(gecko, GeckoEnd.Head, new Cell(0, 0));
            Assert.IsTrue(step.Ok);
            Assert.IsTrue(step.EntersHole);
        }

        [Test]
        public void LevelBuilder_KhoaMauKhongTonTai_NemInvalidOperationException()
        {
            PictureData picture = CreateSmallPicture();
            LevelData badGeckoColor = new LevelData
            {
                id = "bad_color",
                pictureId = picture.id,
                board = new BoardData
                {
                    rows = 3,
                    cols = 3,
                    geckos = new List<GeckoData>
                    {
                        new GeckoData
                        {
                            cells = new List<CellData>
                            {
                                new CellData { r = 0, c = 0 },
                                new CellData { r = 0, c = 1 },
                            },
                            segs = new List<SegmentData>
                            {
                                new SegmentData { color = "Z", value = 5, len = 2 },
                            },
                        },
                    },
                },
            };

            Assert.Throws<InvalidOperationException>(() => LevelBuilder.BuildBoard(badGeckoColor, picture));

            PictureData badPic = CreateSmallPicture();
            badPic.rows[0] = "RX.";
            Assert.Throws<InvalidOperationException>(() => LevelBuilder.BuildPicture(badPic));
        }

        [Test]
        public void CheckColorInvariant_TongMauKhop_TraVeTrue()
        {
            PictureData picture = CreateValid21x14Picture();
            LevelData level = CreateValidLevelFor21x14();
            List<string> errors = new List<string>();

            bool ok = LevelValidator.CheckColorInvariant(level, picture, errors);

            Assert.IsTrue(ok);
            Assert.AreEqual(0, errors.Count);
        }

        [Test]
        public void CheckColorInvariant_LechMau_TraVeFalseVaBaoDungThongDiep()
        {
            PictureData picture = new PictureData
            {
                id = "inv_test",
                width = 5,
                height = 4,
                palette = new List<PaletteEntry>
                {
                    new PaletteEntry { key = "X", color = "#f23a46" },
                    new PaletteEntry { key = "B", color = "#2fc4f2" },
                },
                rows = new List<string>
                {
                    "XXXXX",
                    "XXXXX",
                    "XXXXX",
                    "BBBBB",
                },
            };

            // Tranh có 15 pixel X và 5 pixel B; tắc kè chỉ có 12 X (lệch) và 5 B (khớp).
            LevelData level = new LevelData
            {
                id = "inv_lvl",
                pictureId = picture.id,
                board = new BoardData
                {
                    rows = 4,
                    cols = 4,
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
                                new SegmentData { color = "X", value = 12, len = 2 },
                            },
                        },
                        new GeckoData
                        {
                            cells = new List<CellData>
                            {
                                new CellData { r = 1, c = 1 },
                                new CellData { r = 1, c = 2 },
                            },
                            segs = new List<SegmentData>
                            {
                                new SegmentData { color = "B", value = 5, len = 2 },
                            },
                        },
                    },
                },
            };

            List<string> errors = new List<string>();
            bool ok = LevelValidator.CheckColorInvariant(level, picture, errors);

            Assert.IsFalse(ok);
            Assert.AreEqual(1, errors.Count);
            Assert.AreEqual("Màu X: tắc kè 12, tranh 15", errors[0]);
        }

        [Test]
        public void CheckStructure_ManHopLe_TraVeTrue()
        {
            PictureData picture = CreateValid21x14Picture();
            LevelData level = CreateValidLevelFor21x14();
            List<string> errors = new List<string>();

            bool ok = LevelValidator.CheckStructure(level, picture, errors);

            Assert.IsTrue(ok, string.Join("; ", errors));
            Assert.AreEqual(0, errors.Count);
        }

        [Test]
        public void CheckStructure_TacKeKhongKe4Huong_TraVeFalse()
        {
            PictureData picture = CreateValid21x14Picture();
            LevelData level = CreateValidLevelFor21x14();
            // Cho ô thứ 2 nhảy chéo sang (1, 2) so với đầu (0, 1).
            level.board.geckos[0].cells[1] = new CellData { r = 1, c = 2 };

            List<string> errors = new List<string>();
            bool ok = LevelValidator.CheckStructure(level, picture, errors);

            Assert.IsFalse(ok);
            Assert.Greater(errors.Count, 0);
        }

        [Test]
        public void CheckStructure_ONgoaiBien_TraVeFalse()
        {
            PictureData picture = CreateValid21x14Picture();
            LevelData level = CreateValidLevelFor21x14();
            // Đẩy ô tường ra ngoài biên 5x5.
            level.board.walls[0] = new CellData { r = 5, c = 0 };

            List<string> errors = new List<string>();
            bool ok = LevelValidator.CheckStructure(level, picture, errors);

            Assert.IsFalse(ok);
            Assert.Greater(errors.Count, 0);
        }

        [Test]
        public void CheckStructure_KhoaMauKhongCoTrongBangMau_TraVeFalse()
        {
            PictureData picture = CreateValid21x14Picture();
            LevelData level = CreateValidLevelFor21x14();
            level.board.holes[0].colors[0] = "Q";

            List<string> errors = new List<string>();
            bool ok = LevelValidator.CheckStructure(level, picture, errors);

            Assert.IsFalse(ok);
            Assert.Greater(errors.Count, 0);
        }

        [Test]
        public void CheckStructure_ChongLanDoDaiDoanSaiVaKichThuocTranhSai_TraVeFalse()
        {
            PictureData picture = CreateValid21x14Picture();
            LevelData overlapLevel = CreateValidLevelFor21x14();
            // Đặt tường chồng lên ô đầu tắc kè (0,1).
            overlapLevel.board.walls.Add(new CellData { r = 0, c = 1 });

            List<string> overlapErrors = new List<string>();
            Assert.IsFalse(LevelValidator.CheckStructure(overlapLevel, picture, overlapErrors));
            Assert.Greater(overlapErrors.Count, 0);

            LevelData badSegLenLevel = CreateValidLevelFor21x14();
            badSegLenLevel.board.geckos[0].segs[0].len = 2; // thân có 3 ô
            List<string> segErrors = new List<string>();
            Assert.IsFalse(LevelValidator.CheckStructure(badSegLenLevel, picture, segErrors));
            Assert.Greater(segErrors.Count, 0);

            PictureData badSizePic = CreateSmallPicture(); // 3x2 không thuộc 21x14 / 27x18 / 30x20
            List<string> sizeErrors = new List<string>();
            Assert.IsFalse(LevelValidator.CheckStructure(CreateValidLevelFor21x14(), badSizePic, sizeErrors));
            Assert.Greater(sizeErrors.Count, 0);
        }

        [Test]
        public void CheckStructure_SoOKhayVuotMaxSlotsHoacKhongDuong_TraVeFalse()
        {
            PictureData picture = CreateValid21x14Picture();

            // Mặc định LevelData khởi tạo với 4 ô khay mở.
            LevelData defaultLevel = new LevelData();
            Assert.AreEqual(TrayModel.DefaultUnlocked, defaultLevel.traySlots);

            // traySlots = 5 (bằng TrayModel.MaxSlots) vẫn hợp lệ.
            LevelData maxSlotsLevel = CreateValidLevelFor21x14();
            maxSlotsLevel.traySlots = TrayModel.MaxSlots;
            List<string> maxErrors = new List<string>();
            Assert.IsTrue(LevelValidator.CheckStructure(maxSlotsLevel, picture, maxErrors), string.Join("; ", maxErrors));
            Assert.AreEqual(0, maxErrors.Count);

            // traySlots = 6 (> TrayModel.MaxSlots = 5) bị từ chối.
            LevelData overMaxLevel = CreateValidLevelFor21x14();
            overMaxLevel.traySlots = 6;
            List<string> overErrors = new List<string>();
            Assert.IsFalse(LevelValidator.CheckStructure(overMaxLevel, picture, overErrors));
            Assert.Greater(overErrors.Count, 0);

            // traySlots = 0 bị từ chối.
            LevelData zeroSlotsLevel = CreateValidLevelFor21x14();
            zeroSlotsLevel.traySlots = 0;
            List<string> zeroErrors = new List<string>();
            Assert.IsFalse(LevelValidator.CheckStructure(zeroSlotsLevel, picture, zeroErrors));
            Assert.Greater(zeroErrors.Count, 0);
        }

        [Test]
        public void LevelDatabase_DocLazyVaCache_TraVeDungLevelVaPicture()
        {
            PictureData picture = CreateValid21x14Picture();
            LevelData level = CreateValidLevelFor21x14();

            TextAsset picAsset = new TextAsset(picture.ToJson());
            TextAsset levelAsset = new TextAsset(level.ToJson());
            LevelDatabase database = ScriptableObject.CreateInstance<LevelDatabase>();

            try
            {
                SerializedObject so = new SerializedObject(database);
                SerializedProperty levelsProp = so.FindProperty("levels");
                levelsProp.arraySize = 1;
                levelsProp.GetArrayElementAtIndex(0).objectReferenceValue = levelAsset;

                SerializedProperty picturesProp = so.FindProperty("pictures");
                picturesProp.arraySize = 1;
                picturesProp.GetArrayElementAtIndex(0).objectReferenceValue = picAsset;
                so.ApplyModifiedPropertiesWithoutUndo();

                Assert.AreEqual(1, database.LevelCount);

                LevelData loadedLevel1 = database.GetLevel(0);
                LevelData loadedLevel2 = database.GetLevel(0);
                Assert.AreEqual("lvl_valid", loadedLevel1.id);
                Assert.AreSame(loadedLevel1, loadedLevel2, "GetLevel phải trả về bản đã cache");

                PictureData loadedPic1 = database.GetPicture("valid_21x14");
                PictureData loadedPic2 = database.GetPicture("valid_21x14");
                Assert.IsNotNull(loadedPic1);
                Assert.AreEqual("valid_21x14", loadedPic1.id);
                Assert.AreSame(loadedPic1, loadedPic2, "GetPicture phải trả về bản đã cache");
                Assert.IsNull(database.GetPicture("khong_ton_tai"));
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(database);
                UnityEngine.Object.DestroyImmediate(picAsset);
                UnityEngine.Object.DestroyImmediate(levelAsset);
            }
        }
    }
}
