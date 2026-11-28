using System.Collections.Generic;
using NUnit.Framework;

namespace GeckoGo.Features.Gameplay.Tests
{
    /// <summary>
    /// EditMode: kiểm thử dữ liệu bước tutorial (<see cref="TutorialStepData"/>), JSON round-trip trên <see cref="LevelData"/>,
    /// kiểm tra hợp lệ trong <see cref="LevelValidator.CheckStructure"/>, bộ lọc kéo của <see cref="DragController"/>
    /// và tìm đường ngắn nhất của <see cref="DragPathfinder.TryFindPath"/>.
    /// </summary>
    public class TutorialStepTests
    {
        [Test]
        public void JsonRoundTrip_GiuNguyenDanhSachBuocTutorial()
        {
            LevelData level = CreateValidLevel();
            level.tutorial = new List<TutorialStepData>
            {
                new TutorialStepData
                {
                    kind = TutorialStepKinds.Drag,
                    gecko = 0,
                    message = "Kéo tắc kè đỏ vào lỗ đỏ",
                    highlightColor = "a",
                    duration = 0f
                },
                new TutorialStepData
                {
                    kind = TutorialStepKinds.WaitEat,
                    gecko = 0,
                    message = "Xem tắc kè ăn tranh!",
                    highlightColor = "",
                    duration = 0f
                },
                new TutorialStepData
                {
                    kind = TutorialStepKinds.Info,
                    gecko = 0,
                    message = "Chọn màu đang lộ ra trước nhé!",
                    highlightColor = "b",
                    duration = 2.5f
                }
            };

            string json = level.ToJson();
            LevelData restored = LevelData.FromJson(json);

            Assert.IsNotNull(restored.tutorial);
            Assert.AreEqual(3, restored.tutorial.Count);

            Assert.AreEqual(TutorialStepKinds.Drag, restored.tutorial[0].kind);
            Assert.AreEqual(0, restored.tutorial[0].gecko);
            Assert.AreEqual("Kéo tắc kè đỏ vào lỗ đỏ", restored.tutorial[0].message);
            Assert.AreEqual("a", restored.tutorial[0].highlightColor);
            Assert.AreEqual(0f, restored.tutorial[0].duration);

            Assert.AreEqual(TutorialStepKinds.WaitEat, restored.tutorial[1].kind);
            Assert.AreEqual("Xem tắc kè ăn tranh!", restored.tutorial[1].message);

            Assert.AreEqual(TutorialStepKinds.Info, restored.tutorial[2].kind);
            Assert.AreEqual("b", restored.tutorial[2].highlightColor);
            Assert.AreEqual(2.5f, restored.tutorial[2].duration, 1e-4f);
        }

        [Test]
        public void JsonCuKhongCoTruongTutorial_DeserializesRongVaHopLe()
        {
            const string legacyJson =
                "{\"id\":\"old_01\",\"pictureId\":\"pic\",\"traySlots\":4,"
                + "\"board\":{\"rows\":3,\"cols\":3,"
                + "\"holes\":[{\"r\":0,\"c\":0,\"colors\":[\"a\"],\"kind\":\"normal\"}],"
                + "\"geckos\":[{\"cells\":[{\"r\":1,\"c\":0},{\"r\":2,\"c\":0}],\"segs\":[{\"color\":\"a\",\"value\":4,\"len\":2}]}]}}";

            LevelData level = LevelData.FromJson(legacyJson);
            PictureData picture = CreateValidPicture();
            List<string> errors = new List<string>();

            Assert.IsTrue(level.tutorial == null || level.tutorial.Count == 0);
            Assert.IsTrue(LevelValidator.CheckStructure(level, picture, errors), string.Join("\n", errors));
            Assert.AreEqual(0, errors.Count);
        }

        [Test]
        public void Validator_BuocTutorialHopLe_TraVeTrue()
        {
            LevelData level = CreateValidLevel();
            level.tutorial = new List<TutorialStepData>
            {
                new TutorialStepData { kind = TutorialStepKinds.Drag, gecko = 0, message = "Kéo", highlightColor = "a" },
                new TutorialStepData { kind = TutorialStepKinds.WaitEat, message = "Ăn" },
                new TutorialStepData { kind = TutorialStepKinds.Info, message = "Xong", highlightColor = "b", duration = 1.5f }
            };

            List<string> errors = new List<string>();
            bool ok = LevelValidator.CheckStructure(level, CreateValidPicture(), errors);

            Assert.IsTrue(ok, string.Join("\n", errors));
            Assert.AreEqual(0, errors.Count);
        }

        [Test]
        public void Validator_LoaiBuocKhongHopLe_BaoLoi()
        {
            LevelData level = CreateValidLevel();
            level.tutorial = new List<TutorialStepData>
            {
                new TutorialStepData { kind = "swipe", message = "Sai loại" }
            };

            List<string> errors = new List<string>();
            bool ok = LevelValidator.CheckStructure(level, CreateValidPicture(), errors);

            Assert.IsFalse(ok);
            Assert.IsTrue(errors.Count > 0);
        }

        [Test]
        public void Validator_BuocDragChiSoGeckoNgoaiPhamVi_BaoLoi()
        {
            LevelData level = CreateValidLevel();
            level.tutorial = new List<TutorialStepData>
            {
                new TutorialStepData { kind = TutorialStepKinds.Drag, gecko = -1 },
                new TutorialStepData { kind = TutorialStepKinds.Drag, gecko = 5 }
            };

            List<string> errors = new List<string>();
            bool ok = LevelValidator.CheckStructure(level, CreateValidPicture(), errors);

            Assert.IsFalse(ok);
            Assert.AreEqual(2, errors.Count);
        }

        [Test]
        public void Validator_HighlightColorKhongCoTrongPalette_BaoLoi()
        {
            LevelData level = CreateValidLevel();
            level.tutorial = new List<TutorialStepData>
            {
                new TutorialStepData { kind = TutorialStepKinds.Info, message = "Hi", highlightColor = "z" }
            };

            List<string> errors = new List<string>();
            bool ok = LevelValidator.CheckStructure(level, CreateValidPicture(), errors);

            Assert.IsFalse(ok);
            Assert.AreEqual(1, errors.Count);
        }

        [Test]
        public void Validator_DurationAm_BaoLoi()
        {
            LevelData level = CreateValidLevel();
            level.tutorial = new List<TutorialStepData>
            {
                new TutorialStepData { kind = TutorialStepKinds.Info, message = "Hi", duration = -0.5f }
            };

            List<string> errors = new List<string>();
            bool ok = LevelValidator.CheckStructure(level, CreateValidPicture(), errors);

            Assert.IsFalse(ok);
            Assert.AreEqual(1, errors.Count);
        }

        [Test]
        public void DragController_IsGrabAllowed_LocDungConDuocKeo()
        {
            BoardModel board = new BoardModel(4, 4);
            Gecko g0 = board.AddGecko(0, 2, new[] { new Cell(0, 0), new Cell(0, 1) });
            Gecko g1 = board.AddGecko(1, 2, new[] { new Cell(2, 0), new Cell(2, 1) });

            // Không đặt bộ lọc -> mọi con hợp lệ đều kéo được.
            Assert.IsTrue(DragController.IsGrabAllowed(g0, null));
            Assert.IsTrue(DragController.IsGrabAllowed(g1, null));
            Assert.IsFalse(DragController.IsGrabAllowed(null, null));

            // Giới hạn chỉ cho kéo con g1 (Id == 1).
            System.Func<Gecko, bool> onlyG1 = g => g.Id == g1.Id;
            Assert.IsFalse(DragController.IsGrabAllowed(g0, onlyG1));
            Assert.IsTrue(DragController.IsGrabAllowed(g1, onlyG1));
        }

        [Test]
        public void DragPathfinder_TryFindPath_VongQuaTuongToiLo()
        {
            BoardModel board = new BoardModel(3, 3);
            board.SetWall(new Cell(1, 1), true);
            Hole hole = board.AddHole(new Cell(0, 2), 0);
            Gecko gecko = board.AddGecko(0, 2, new[] { new Cell(2, 0), new Cell(2, 1) });

            DragPathfinder pathfinder = new DragPathfinder();
            List<Cell> path = new List<Cell>();
            bool found = pathfinder.TryFindPath(board, gecko, GeckoEnd.Head, hole.Cell, 24, path);

            Assert.IsTrue(found);
            Assert.AreEqual(new Cell(2, 0), path[0]);
            Assert.AreEqual(hole.Cell, path[path.Count - 1]);
            // Đường ngắn nhất từ (2,0) tới (0,2) vòng qua (0,0)-(0,1) dài 4 bước = 5 ô.
            Assert.AreEqual(5, path.Count);
        }

        private static PictureData CreateValidPicture()
        {
            List<string> rows = new List<string>();
            for (int r = 0; r < 13; r++)
            {
                rows.Add(new string('.', 21));
            }

            rows.Add("aaaabbbb" + new string('.', 13));
            return new PictureData
            {
                id = "pic",
                name = "Test",
                width = 21,
                height = 14,
                palette = new List<PaletteEntry>
                {
                    new PaletteEntry { key = "a", color = "#FF0000" },
                    new PaletteEntry { key = "b", color = "#00FF00" }
                },
                rows = rows
            };
        }

        private static LevelData CreateValidLevel()
        {
            return new LevelData
            {
                id = "tut_01",
                pictureId = "pic",
                traySlots = 4,
                board = new BoardData
                {
                    rows = 3,
                    cols = 3,
                    holes = new List<HoleData>
                    {
                        new HoleData { r = 0, c = 0, colors = new List<string> { "a" }, kind = "normal" }
                    },
                    geckos = new List<GeckoData>
                    {
                        new GeckoData
                        {
                            cells = new List<CellData>
                            {
                                new CellData { r = 1, c = 0 },
                                new CellData { r = 2, c = 0 }
                            },
                            segs = new List<SegmentData>
                            {
                                new SegmentData { color = "a", value = 4, len = 2 }
                            }
                        }
                    }
                }
            };
        }
    }
}
