using System.Collections.Generic;
using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace SnackyGo.Features.Gameplay.Tests
{
    /// <summary>
    /// EditMode: kiểm thử các thao tác chỉnh sửa màn chơi thuần trong <see cref="LevelEditOps"/>
    /// và cầu nối <see cref="PlayTestLevel"/> (không đụng asset trên đĩa).
    /// Chạy: Window → General → Test Runner → EditMode (lọc assembly SnackyGo.Tests).
    /// </summary>
    public class LevelEditOpsTests
    {
        private static BoardData CreateEmptyBoard(int rows = 5, int cols = 5)
        {
            return new BoardData
            {
                rows = rows,
                cols = cols,
                walls = new List<CellData>(),
                holes = new List<HoleData>(),
                geckos = new List<GeckoData>(),
                objects = new List<ObjectData>(),
            };
        }

        private static PictureData CreateSmallPicture()
        {
            // 5 pixel R, 3 pixel B, 1 ô trống '.'.
            return new PictureData
            {
                id = "test_pic",
                name = "Tranh test",
                width = 3,
                height = 3,
                palette = new List<PaletteEntry>
                {
                    new PaletteEntry { key = "R", color = "#f23a46" },
                    new PaletteEntry { key = "B", color = "#2fc4f2" },
                    new PaletteEntry { key = "G", color = "#5cd63c" },
                },
                rows = new List<string>
                {
                    "RRR",
                    "R.R",
                    "BBB",
                },
            };
        }

        [Test]
        public void ToggleWall_BatTatTrenOTrongVaKhongGhiDeDoiTuongKhac()
        {
            BoardData board = CreateEmptyBoard();

            Assert.AreEqual(CellKind.Empty, LevelEditOps.GetCell(board, 1, 2, out int idx));
            Assert.AreEqual(-1, idx);

            Assert.IsTrue(LevelEditOps.ToggleWall(board, 1, 2));
            Assert.AreEqual(CellKind.Wall, LevelEditOps.GetCell(board, 1, 2, out idx));
            Assert.AreEqual(0, idx);
            Assert.AreEqual(1, board.walls.Count);

            Assert.IsTrue(LevelEditOps.ToggleWall(board, 1, 2));
            Assert.AreEqual(CellKind.Empty, LevelEditOps.GetCell(board, 1, 2, out _));
            Assert.AreEqual(0, board.walls.Count);

            // Không toggle được lên ô đang có lỗ hoặc tắc kè.
            Assert.IsTrue(LevelEditOps.PlaceHole(board, 0, 0, "R", "normal"));
            Assert.IsFalse(LevelEditOps.ToggleWall(board, 0, 0));

            Assert.AreEqual(0, LevelEditOps.BeginGecko(board, 2, 2, "B", 5));
            Assert.IsFalse(LevelEditOps.ToggleWall(board, 2, 2));
        }

        [Test]
        public void PlaceHole_KhongDatLenTuongLoHoacTacKe()
        {
            BoardData board = CreateEmptyBoard();
            Assert.IsTrue(LevelEditOps.ToggleWall(board, 0, 0));
            Assert.AreEqual(0, LevelEditOps.BeginGecko(board, 1, 1, "R", 4));
            Assert.IsTrue(LevelEditOps.PlaceHole(board, 2, 2, "B", "perm"));

            Assert.IsFalse(LevelEditOps.PlaceHole(board, 0, 0, "R", "normal"));
            Assert.IsFalse(LevelEditOps.PlaceHole(board, 1, 1, "R", "normal"));
            Assert.IsFalse(LevelEditOps.PlaceHole(board, 2, 2, "R", "normal"));
            Assert.AreEqual(1, board.holes.Count);
            Assert.AreEqual("perm", board.holes[0].kind);
        }

        [Test]
        public void BeginVaExtendGecko_Ve3ORoiLui1O_CapNhatDungCellVaSegLen()
        {
            BoardData board = CreateEmptyBoard();

            int geckoIdx = LevelEditOps.BeginGecko(board, 1, 1, "R", 10);
            Assert.AreEqual(0, geckoIdx);
            Assert.AreEqual(1, board.geckos[0].cells.Count);
            Assert.AreEqual(1, board.geckos[0].segs[0].len);

            Assert.IsTrue(LevelEditOps.ExtendGecko(board, geckoIdx, 1, 2));
            Assert.IsTrue(LevelEditOps.ExtendGecko(board, geckoIdx, 2, 2));
            Assert.AreEqual(3, board.geckos[0].cells.Count);
            Assert.AreEqual(3, board.geckos[0].segs[0].len);

            // Kéo ngược về ô kế cuối (1, 2) -> bỏ ô đuôi (2, 2).
            Assert.IsTrue(LevelEditOps.ExtendGecko(board, geckoIdx, 1, 2));
            Assert.AreEqual(2, board.geckos[0].cells.Count);
            Assert.AreEqual(2, board.geckos[0].segs[0].len);
            Assert.AreEqual(CellKind.Empty, LevelEditOps.GetCell(board, 2, 2, out _));
        }

        [Test]
        public void ExtendGecko_KhongNoiCheoOBiChiemHoacTuThan()
        {
            BoardData board = CreateEmptyBoard();
            Assert.IsTrue(LevelEditOps.ToggleWall(board, 0, 2));
            Assert.IsTrue(LevelEditOps.PlaceHole(board, 2, 1, "R", "normal"));

            int geckoIdx = LevelEditOps.BeginGecko(board, 0, 0, "R", 5);
            Assert.IsTrue(LevelEditOps.ExtendGecko(board, geckoIdx, 0, 1));
            Assert.IsTrue(LevelEditOps.ExtendGecko(board, geckoIdx, 1, 1));
            Assert.IsTrue(LevelEditOps.ExtendGecko(board, geckoIdx, 1, 0));

            // Ô chéo với đuôi (1, 0) là (2, 1) và (0, 1) — không kề 4 hướng.
            Assert.IsFalse(LevelEditOps.ExtendGecko(board, geckoIdx, 2, 1));

            // Ô (0, 0) kề 4 hướng với đuôi (1, 0) nhưng là đầu của chính nó -> tự thân, từ chối.
            Assert.IsFalse(LevelEditOps.ExtendGecko(board, geckoIdx, 0, 0));

            // Bắt đầu con thứ 2 ở (0, 3), thử nối sang tường (0, 2) -> từ chối.
            int g2 = LevelEditOps.BeginGecko(board, 0, 3, "B", 3);
            Assert.IsFalse(LevelEditOps.ExtendGecko(board, g2, 0, 2));

            // Thử nối sang ô bị chiếm bởi con 1 -> từ chối.
            Assert.IsTrue(LevelEditOps.ExtendGecko(board, g2, 1, 3));
            Assert.IsTrue(LevelEditOps.ExtendGecko(board, g2, 1, 2));
            Assert.IsFalse(LevelEditOps.ExtendGecko(board, g2, 1, 1));
        }

        [Test]
        public void EraseAt_XoaTuongLoVaXoaCaConTacKe()
        {
            BoardData board = CreateEmptyBoard();
            Assert.IsTrue(LevelEditOps.ToggleWall(board, 4, 4));
            Assert.IsTrue(LevelEditOps.PlaceHole(board, 4, 0, "R", "normal"));

            int g = LevelEditOps.BeginGecko(board, 1, 1, "R", 6);
            Assert.IsTrue(LevelEditOps.ExtendGecko(board, g, 1, 2));
            Assert.IsTrue(LevelEditOps.ExtendGecko(board, g, 1, 3));

            // Xóa vào ô giữa (1, 2) phải xóa cả con tắc kè 3 ô.
            Assert.IsTrue(LevelEditOps.EraseAt(board, 1, 2));
            Assert.AreEqual(0, board.geckos.Count);
            Assert.AreEqual(CellKind.Empty, LevelEditOps.GetCell(board, 1, 1, out _));
            Assert.AreEqual(CellKind.Empty, LevelEditOps.GetCell(board, 1, 3, out _));

            Assert.IsTrue(LevelEditOps.EraseAt(board, 4, 4));
            Assert.AreEqual(0, board.walls.Count);

            Assert.IsTrue(LevelEditOps.EraseAt(board, 4, 0));
            Assert.AreEqual(0, board.holes.Count);

            Assert.IsFalse(LevelEditOps.EraseAt(board, 2, 2));
        }

        [Test]
        public void ResizeBoard_KepBienVaBoCacDoiTuongVuotRaNgoai()
        {
            BoardData board = CreateEmptyBoard(6, 6);
            // Tường trong biên (1,1) và ngoài biên (5,5).
            Assert.IsTrue(LevelEditOps.ToggleWall(board, 1, 1));
            Assert.IsTrue(LevelEditOps.ToggleWall(board, 5, 5));

            // Lỗ trong biên (0,0) và ngoài biên (0,4).
            Assert.IsTrue(LevelEditOps.PlaceHole(board, 0, 0, "R", "normal"));
            Assert.IsTrue(LevelEditOps.PlaceHole(board, 0, 4, "B", "normal"));

            // Tắc kè 1 nằm hoàn toàn trong 4x4.
            int gInside = LevelEditOps.BeginGecko(board, 2, 0, "R", 3);
            Assert.IsTrue(LevelEditOps.ExtendGecko(board, gInside, 2, 1));

            // Tắc kè 2 có đầu trong (3,3) nhưng đuôi ra ngoài (3,4) -> phải bị xóa cả con.
            int gPartial = LevelEditOps.BeginGecko(board, 3, 3, "B", 3);
            Assert.IsTrue(LevelEditOps.ExtendGecko(board, gPartial, 3, 4));

            Assert.IsTrue(LevelEditOps.ResizeBoard(board, 4, 4));
            Assert.AreEqual(4, board.rows);
            Assert.AreEqual(4, board.cols);
            Assert.AreEqual(1, board.walls.Count);
            Assert.AreEqual(1, board.holes.Count);
            Assert.AreEqual(1, board.geckos.Count);
            Assert.AreEqual(CellKind.Empty, LevelEditOps.GetCell(board, 3, 3, out _));

            // Kẹp biên 1..9.
            Assert.IsTrue(LevelEditOps.ResizeBoard(board, 0, 15));
            Assert.AreEqual(1, board.rows);
            Assert.AreEqual(LevelEditOps.MaxBoardCols, board.cols);
        }

        [Test]
        public void NormalizeSegments_DonThieuDuVaBoDoanKhongDuong()
        {
            GeckoData gecko = new GeckoData
            {
                cells = new List<CellData>
                {
                    new CellData { r = 0, c = 0 },
                    new CellData { r = 0, c = 1 },
                    new CellData { r = 0, c = 2 },
                },
                segs = new List<SegmentData>
                {
                    new SegmentData { color = "R", value = 5, len = 1 },
                    new SegmentData { color = "B", value = 3, len = 0 },
                },
            };

            // Bỏ đoạn len <= 0 và dồn phần thiếu vào đoạn cuối còn lại.
            LevelEditOps.NormalizeSegments(gecko);
            Assert.AreEqual(1, gecko.segs.Count);
            Assert.AreEqual("R", gecko.segs[0].color);
            Assert.AreEqual(3, gecko.segs[0].len);

            // Dư tổng len (2 + 2 + 1 = 5 > 3) -> cắt từ cuối lên, bỏ đoạn về 0.
            gecko.segs = new List<SegmentData>
            {
                new SegmentData { color = "R", value = 5, len = 2 },
                new SegmentData { color = "B", value = 3, len = 2 },
                new SegmentData { color = "G", value = 2, len = 1 },
            };
            LevelEditOps.NormalizeSegments(gecko);
            Assert.AreEqual(2, gecko.segs.Count);
            Assert.AreEqual(2, gecko.segs[0].len);
            Assert.AreEqual(1, gecko.segs[1].len);
            Assert.AreEqual("B", gecko.segs[1].color);

            // Khi lùi thân còn 2 ô với seg cuối len = 1 -> bỏ seg cuối.
            gecko.cells.RemoveAt(2);
            LevelEditOps.NormalizeSegments(gecko);
            Assert.AreEqual(1, gecko.segs.Count);
            Assert.AreEqual(2, gecko.segs[0].len);
        }

        [Test]
        public void ComputeBalanceVaSuggestValue_TinhDungCanBangVaKhoaLa()
        {
            PictureData picture = CreateSmallPicture();
            LevelData level = new LevelData
            {
                id = "bal_test",
                pictureId = picture.id,
                traySlots = 4,
                board = CreateEmptyBoard(),
            };

            // 1 lỗ chứa cả R và B; 1 lỗ chứa khóa lạ Z.
            Assert.IsTrue(LevelEditOps.PlaceHole(level.board, 0, 0, "R", "normal"));
            level.board.holes[0].colors.Add("B");
            Assert.IsTrue(LevelEditOps.PlaceHole(level.board, 0, 1, "Z", "perm"));

            // Tắc kè 1: R value 3 (tranh có 5 -> thiếu 2).
            int g1 = LevelEditOps.BeginGecko(level.board, 1, 0, "R", 3);
            Assert.IsTrue(LevelEditOps.ExtendGecko(level.board, g1, 1, 1));

            // Tắc kè 2: B value 3 (khớp tranh = 3).
            LevelEditOps.BeginGecko(level.board, 2, 0, "B", 3);

            // Tắc kè 3: khóa lạ Z value 4 (tranh = 0 -> lệch).
            LevelEditOps.BeginGecko(level.board, 3, 0, "Z", 4);

            List<ColorBalance> balances = LevelEditOps.ComputeBalance(level, picture);
            Assert.AreEqual(4, balances.Count);

            // Thứ tự palette trước: R, B, G, sau đó khóa lạ Z.
            Assert.AreEqual("R", balances[0].key);
            Assert.AreEqual(5, balances[0].picturePixels);
            Assert.AreEqual(3, balances[0].geckoValue);
            Assert.AreEqual(1, balances[0].geckoCount);
            Assert.AreEqual(1, balances[0].holeCount);
            Assert.IsFalse(balances[0].IsBalanced);

            Assert.AreEqual("B", balances[1].key);
            Assert.AreEqual(3, balances[1].picturePixels);
            Assert.AreEqual(3, balances[1].geckoValue);
            Assert.AreEqual(1, balances[1].geckoCount);
            Assert.AreEqual(1, balances[1].holeCount);
            Assert.IsTrue(balances[1].IsBalanced);

            Assert.AreEqual("G", balances[2].key);
            Assert.AreEqual(0, balances[2].picturePixels);
            Assert.AreEqual(0, balances[2].geckoValue);
            Assert.IsTrue(balances[2].IsBalanced);

            Assert.AreEqual("Z", balances[3].key);
            Assert.AreEqual(0, balances[3].picturePixels);
            Assert.AreEqual(4, balances[3].geckoValue);
            Assert.AreEqual(1, balances[3].geckoCount);
            Assert.AreEqual(1, balances[3].holeCount);
            Assert.IsFalse(balances[3].IsBalanced);

            Assert.AreEqual(2, LevelEditOps.SuggestValue(level, picture, "R"));
            Assert.AreEqual(0, LevelEditOps.SuggestValue(level, picture, "B"));
            Assert.AreEqual(0, LevelEditOps.SuggestValue(level, picture, "Z"));
        }

        [Test]
        public void Clone_DocLapHoanToanVoiBanGoc()
        {
            LevelData original = new LevelData
            {
                id = "orig",
                pictureId = "pic_1",
                hard = false,
                traySlots = 4,
                board = CreateEmptyBoard(),
            };
            LevelEditOps.ToggleWall(original.board, 0, 0);
            LevelEditOps.PlaceHole(original.board, 0, 1, "R", "normal");
            int g = LevelEditOps.BeginGecko(original.board, 1, 0, "R", 7);
            LevelEditOps.ExtendGecko(original.board, g, 1, 1);

            LevelData copy = LevelEditOps.Clone(original);
            Assert.AreNotSame(original, copy);
            Assert.AreNotSame(original.board, copy.board);

            // Sửa bản sao không ảnh hưởng bản gốc.
            copy.id = "modified";
            copy.hard = true;
            LevelEditOps.ToggleWall(copy.board, 2, 2);
            copy.board.holes[0].colors.Add("B");
            copy.board.geckos[0].segs[0].value = 99;
            LevelEditOps.ReverseGecko(copy.board.geckos[0]);

            Assert.AreEqual("orig", original.id);
            Assert.IsFalse(original.hard);
            Assert.AreEqual(1, original.board.walls.Count);
            Assert.AreEqual(1, original.board.holes[0].colors.Count);
            Assert.AreEqual(7, original.board.geckos[0].segs[0].value);
            Assert.AreEqual(0, original.board.geckos[0].cells[0].c);
        }

        [Test]
        public void RoundTripJson_GiuNguyenSoPhanTuSauKhiToJsonVaFromJson()
        {
            LevelData level = new LevelData
            {
                id = "mini_roundtrip",
                pictureId = "test_pic",
                hard = true,
                introMechanics = new List<string> { "frozen_gecko" },
                traySlots = 5,
                board = CreateEmptyBoard(7, 7),
            };

            LevelEditOps.ToggleWall(level.board, 0, 6);
            LevelEditOps.ToggleWall(level.board, 2, 6);
            LevelEditOps.PlaceHole(level.board, 0, 0, "R", "normal");
            LevelEditOps.PlaceHole(level.board, 1, 0, "B", "perm");
            int g0 = LevelEditOps.BeginGecko(level.board, 0, 1, "R", 5);
            LevelEditOps.ExtendGecko(level.board, g0, 0, 2);
            int g1 = LevelEditOps.BeginGecko(level.board, 1, 1, "B", 3);
            LevelEditOps.ExtendGecko(level.board, g1, 1, 2);
            LevelEditOps.ExtendGecko(level.board, g1, 1, 3);

            string json = level.ToJson();
            LevelData restored = LevelData.FromJson(json);

            Assert.AreEqual(level.id, restored.id);
            Assert.AreEqual(level.pictureId, restored.pictureId);
            Assert.AreEqual(level.hard, restored.hard);
            Assert.AreEqual(level.traySlots, restored.traySlots);
            Assert.AreEqual(level.introMechanics.Count, restored.introMechanics.Count);
            Assert.AreEqual(level.board.rows, restored.board.rows);
            Assert.AreEqual(level.board.cols, restored.board.cols);
            Assert.AreEqual(level.board.walls.Count, restored.board.walls.Count);
            Assert.AreEqual(level.board.holes.Count, restored.board.holes.Count);
            Assert.AreEqual(level.board.geckos.Count, restored.board.geckos.Count);
            Assert.AreEqual(level.board.geckos[0].cells.Count, restored.board.geckos[0].cells.Count);
            Assert.AreEqual(level.board.geckos[1].cells.Count, restored.board.geckos[1].cells.Count);
            Assert.AreEqual(level.board.geckos[1].segs.Count, restored.board.geckos[1].segs.Count);
        }

        [Test]
        public void PlayTestLevel_SetVaTryConsume_DungMotLanVaTuChoiJsonLoi()
        {
            try
            {
                PlayTestLevel.Set(null);
                Assert.IsFalse(PlayTestLevel.HasPending);
                Assert.IsFalse(PlayTestLevel.TryConsume(out LevelData emptyLevel));
                Assert.IsNull(emptyLevel);

                LevelData level = new LevelData
                {
                    id = "playtest_mini",
                    pictureId = "test_pic",
                    traySlots = 4,
                    board = CreateEmptyBoard(4, 4),
                };

                PlayTestLevel.Set(level.ToJson());
                Assert.IsTrue(PlayTestLevel.HasPending);
                Assert.IsTrue(PlayTestLevel.TryConsume(out LevelData consumed));
                Assert.IsNotNull(consumed);
                Assert.AreEqual("playtest_mini", consumed.id);

                // Đọc lần 2 phải trả về false vì key đã bị xóa.
                Assert.IsFalse(PlayTestLevel.HasPending);
                Assert.IsFalse(PlayTestLevel.TryConsume(out _));

                // JSON lỗi -> ghi warning, trả về false và vẫn xóa key.
                PlayTestLevel.Set("{ json khong hop le");
                Assert.IsTrue(PlayTestLevel.HasPending);
                LogAssert.Expect(LogType.Warning, new Regex("PlayTestLevel"));
                Assert.IsFalse(PlayTestLevel.TryConsume(out LevelData broken));
                Assert.IsNull(broken);
                Assert.IsFalse(PlayTestLevel.HasPending);
            }
            finally
            {
                PlayTestLevel.Set(null);
            }
        }

        [Test]
        public void PlaceRockVaSpawner_DatXoaVaResizeDungTrangThai()
        {
            BoardData board = CreateEmptyBoard(5, 5);

            // Tham số không hợp lệ bị từ chối.
            Assert.IsFalse(LevelEditOps.PlaceRock(board, 1, 1, 0));
            Assert.IsFalse(LevelEditOps.PlaceSpawner(board, 2, 2, -1, "R", 3, 2));
            Assert.IsFalse(LevelEditOps.PlaceSpawner(board, 2, 2, 1, "", 3, 2));
            Assert.IsFalse(LevelEditOps.PlaceSpawner(board, 2, 2, 1, "R", 0, 2));
            Assert.IsFalse(LevelEditOps.PlaceSpawner(board, 2, 2, 1, "R", 3, 0));

            // Đặt đá và ổ nhả thành công.
            Assert.IsTrue(LevelEditOps.PlaceRock(board, 1, 1, 3));
            Assert.IsTrue(LevelEditOps.PlaceSpawner(board, 2, 3, 2, "R", 5, 3));
            Assert.IsTrue(LevelEditOps.PlaceRock(board, 4, 4, 2));
            Assert.AreEqual(3, board.objects.Count);

            Assert.AreEqual(CellKind.Object, LevelEditOps.GetCell(board, 1, 1, out int rockIdx));
            Assert.AreEqual(0, rockIdx);
            Assert.AreEqual(MechanicKeys.Rock, board.objects[rockIdx].type);
            Assert.AreEqual(3, board.objects[rockIdx].n);

            Assert.AreEqual(CellKind.Object, LevelEditOps.GetCell(board, 2, 3, out int spawnerIdx));
            Assert.AreEqual(1, spawnerIdx);
            Assert.AreEqual(MechanicKeys.Spawner, board.objects[spawnerIdx].type);
            Assert.AreEqual(2, board.objects[spawnerIdx].n);
            Assert.AreEqual("R", board.objects[spawnerIdx].spec.color);
            Assert.AreEqual(5, board.objects[spawnerIdx].spec.value);
            Assert.AreEqual(3, board.objects[spawnerIdx].spec.len);

            // ResizeBoard bỏ object nằm ngoài biên (4, 4).
            Assert.IsTrue(LevelEditOps.ResizeBoard(board, 4, 4));
            Assert.AreEqual(2, board.objects.Count);

            // EraseAt xóa đá và ổ nhả.
            Assert.IsTrue(LevelEditOps.EraseAt(board, 1, 1));
            Assert.AreEqual(CellKind.Empty, LevelEditOps.GetCell(board, 1, 1, out _));
            Assert.AreEqual(1, board.objects.Count);

            Assert.IsTrue(LevelEditOps.EraseAt(board, 2, 3));
            Assert.AreEqual(CellKind.Empty, LevelEditOps.GetCell(board, 2, 3, out _));
            Assert.AreEqual(0, board.objects.Count);
        }

        [Test]
        public void Object_KhongChoVeTacKeTuongHoacLoDeLen()
        {
            BoardData board = CreateEmptyBoard(5, 5);
            Assert.IsTrue(LevelEditOps.PlaceRock(board, 1, 1, 3));
            Assert.IsTrue(LevelEditOps.PlaceSpawner(board, 1, 2, 2, "B", 3, 2));

            // Không thể đặt tường, lỗ, đá, ổ nhả hoặc bắt đầu tắc kè lên ô có object.
            Assert.IsFalse(LevelEditOps.SetWall(board, 1, 1, true));
            Assert.IsFalse(LevelEditOps.ToggleWall(board, 1, 2));
            Assert.IsFalse(LevelEditOps.PlaceHole(board, 1, 1, "R", "normal"));
            Assert.IsFalse(LevelEditOps.PlaceRock(board, 1, 2, 2));
            Assert.IsFalse(LevelEditOps.PlaceSpawner(board, 1, 1, 1, "R", 2, 2));
            Assert.AreEqual(-1, LevelEditOps.BeginGecko(board, 1, 1, "R", 3));
            Assert.AreEqual(-1, LevelEditOps.BeginGecko(board, 1, 2, "B", 3));

            // Không thể nối thân tắc kè đè lên đá hoặc ổ nhả.
            int g = LevelEditOps.BeginGecko(board, 0, 1, "R", 4);
            Assert.AreEqual(0, g);
            Assert.IsFalse(LevelEditOps.ExtendGecko(board, g, 1, 1));
            Assert.IsTrue(LevelEditOps.ExtendGecko(board, g, 0, 2));
            Assert.IsFalse(LevelEditOps.ExtendGecko(board, g, 1, 2));
        }

        [Test]
        public void ComputeBalanceVaSuggestValue_TinhCaSpawner()
        {
            PictureData picture = CreateSmallPicture(); // 5 pixel R, 3 pixel B, 0 pixel G.
            LevelData level = new LevelData
            {
                id = "bal_spawner",
                pictureId = picture.id,
                traySlots = 4,
                board = CreateEmptyBoard(),
            };

            // Tắc kè R value 2 + spawner R value 3 => tổng R = 5 (khớp), geckoCount = 2.
            LevelEditOps.BeginGecko(level.board, 0, 0, "R", 2);
            Assert.IsTrue(LevelEditOps.PlaceSpawner(level.board, 1, 0, 2, "R", 3, 2));

            // Spawner B value 1 => tổng B = 1 (thiếu 2), geckoCount = 1.
            Assert.IsTrue(LevelEditOps.PlaceSpawner(level.board, 2, 0, 1, "B", 1, 3));

            // Đá không ảnh hưởng cân bằng màu.
            Assert.IsTrue(LevelEditOps.PlaceRock(level.board, 3, 0, 3));

            List<ColorBalance> balances = LevelEditOps.ComputeBalance(level, picture);
            Assert.AreEqual(3, balances.Count);

            Assert.AreEqual("R", balances[0].key);
            Assert.AreEqual(5, balances[0].picturePixels);
            Assert.AreEqual(5, balances[0].geckoValue);
            Assert.AreEqual(2, balances[0].geckoCount);
            Assert.IsTrue(balances[0].IsBalanced);

            Assert.AreEqual("B", balances[1].key);
            Assert.AreEqual(3, balances[1].picturePixels);
            Assert.AreEqual(1, balances[1].geckoValue);
            Assert.AreEqual(1, balances[1].geckoCount);
            Assert.IsFalse(balances[1].IsBalanced);

            Assert.AreEqual(0, LevelEditOps.SuggestValue(level, picture, "R"));
            Assert.AreEqual(2, LevelEditOps.SuggestValue(level, picture, "B"));
        }

        [Test]
        public void SetFloorVaRemoveFloor_DatDuocTrenOTrongVaTacKe_EraseKhongXoaSanVaResizeDonNgoaiBien()
        {
            BoardData board = CreateEmptyBoard(5, 5);
            Assert.IsTrue(LevelEditOps.ToggleWall(board, 0, 0));
            Assert.IsTrue(LevelEditOps.PlaceHole(board, 0, 1, "R", "normal"));
            Assert.IsTrue(LevelEditOps.PlaceRock(board, 0, 2, 2));
            int geckoIdx = LevelEditOps.BeginGecko(board, 1, 1, "R", 4);
            Assert.IsTrue(LevelEditOps.ExtendGecko(board, geckoIdx, 1, 2));

            // Không đặt được lên tường, lỗ, vật thể, ngoài biên hoặc màu rỗng.
            Assert.IsFalse(LevelEditOps.SetFloor(board, 0, 0, "R"));
            Assert.IsFalse(LevelEditOps.SetFloor(board, 0, 1, "R"));
            Assert.IsFalse(LevelEditOps.SetFloor(board, 0, 2, "R"));
            Assert.IsFalse(LevelEditOps.SetFloor(board, 5, 0, "R"));
            Assert.IsFalse(LevelEditOps.SetFloor(board, 2, 2, ""));

            // Đặt được lên ô trống và ô đang có tắc kè.
            Assert.IsTrue(LevelEditOps.SetFloor(board, 2, 2, "R"));
            Assert.IsTrue(LevelEditOps.SetFloor(board, 1, 1, "B"));
            Assert.IsTrue(LevelEditOps.SetFloor(board, 4, 4, "G"));
            Assert.AreEqual(3, board.floors.Count);

            // Đặt lại cùng màu -> false; đổi sang màu khác -> true và cập nhật đúng.
            Assert.IsFalse(LevelEditOps.SetFloor(board, 2, 2, "R"));
            Assert.IsTrue(LevelEditOps.SetFloor(board, 2, 2, "B"));
            Assert.AreEqual("B", board.floors[LevelEditOps.FindFloor(board, 2, 2)].color);

            // EraseAt xóa tắc kè nhưng KHÔNG xóa sàn màu bên dưới; trên ô trống có sàn trả về false và giữ sàn.
            Assert.IsTrue(LevelEditOps.EraseAt(board, 1, 1));
            Assert.AreEqual(0, board.geckos.Count);
            Assert.GreaterOrEqual(LevelEditOps.FindFloor(board, 1, 1), 0);
            Assert.IsFalse(LevelEditOps.EraseAt(board, 2, 2));
            Assert.GreaterOrEqual(LevelEditOps.FindFloor(board, 2, 2), 0);

            // Đặt tường hoặc lỗ lên ô có sàn màu sẽ dọn sàn để dữ liệu luôn hợp lệ.
            Assert.IsTrue(LevelEditOps.ToggleWall(board, 2, 2));
            Assert.AreEqual(-1, LevelEditOps.FindFloor(board, 2, 2));

            // ResizeBoard bỏ sàn ngoài biên (4, 4), giữ sàn trong biên (1, 1).
            Assert.IsTrue(LevelEditOps.ResizeBoard(board, 4, 4));
            Assert.AreEqual(1, board.floors.Count);
            Assert.GreaterOrEqual(LevelEditOps.FindFloor(board, 1, 1), 0);

            // RemoveFloor gỡ sàn và lần thứ 2 trả về false.
            Assert.IsTrue(LevelEditOps.RemoveFloor(board, 1, 1));
            Assert.AreEqual(0, board.floors.Count);
            Assert.IsFalse(LevelEditOps.RemoveFloor(board, 1, 1));
        }

        [Test]
        public void ComputeBalanceVaSuggestValue_CongValueLopTrong()
        {
            PictureData picture = CreateSmallPicture(); // 5 pixel R, 3 pixel B, 0 pixel G.
            LevelData level = new LevelData
            {
                id = "bal_nested",
                pictureId = picture.id,
                traySlots = 4,
                board = CreateEmptyBoard(),
            };

            // Tắc kè 1: ngoài R value 2, lớp trong B value 1 và R value 3 -> tổng R = 5 (khớp), B = 1 (thiếu 2).
            int g0 = LevelEditOps.BeginGecko(level.board, 0, 0, "R", 2);
            level.board.geckos[g0].inner.Add(new InnerLayerData { color = "B", value = 1 });
            level.board.geckos[g0].inner.Add(new InnerLayerData { color = "R", value = 3 });

            List<ColorBalance> balances = LevelEditOps.ComputeBalance(level, picture);
            Assert.AreEqual(3, balances.Count);

            Assert.AreEqual("R", balances[0].key);
            Assert.AreEqual(5, balances[0].picturePixels);
            Assert.AreEqual(5, balances[0].geckoValue);
            Assert.AreEqual(1, balances[0].geckoCount);
            Assert.IsTrue(balances[0].IsBalanced);

            Assert.AreEqual("B", balances[1].key);
            Assert.AreEqual(3, balances[1].picturePixels);
            Assert.AreEqual(1, balances[1].geckoValue);
            Assert.AreEqual(1, balances[1].geckoCount);
            Assert.IsFalse(balances[1].IsBalanced);

            Assert.AreEqual(0, LevelEditOps.SuggestValue(level, picture, "R"));
            Assert.AreEqual(2, LevelEditOps.SuggestValue(level, picture, "B"));
        }
    }
}
