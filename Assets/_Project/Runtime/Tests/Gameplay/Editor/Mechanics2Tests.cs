using System.Collections.Generic;
using NUnit.Framework;

namespace SnackyGo.Features.Gameplay.Tests
{
    /// <summary>
    /// EditMode: kiểm thử 4 cơ chế màn 7–10 (giấu màu, lồng nhau, sàn màu, dính nối đuôi nhiều đoạn),
    /// dựng màn bằng <see cref="LevelBuilder"/>, kiểm hợp lệ bằng <see cref="LevelValidator"/>,
    /// tìm nước đi bằng <see cref="MoveFinder"/> / <see cref="GameRules"/> và nhân bản sâu <see cref="BoardModel.Clone"/>.
    /// Chạy: Window → General → Test Runner → EditMode (lọc assembly SnackyGo.Tests).
    /// </summary>
    public class Mechanics2Tests
    {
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
                id = "mech2_pic_21x14",
                name = "Tranh test cơ chế đợt 2",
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

        private static PictureModel BuildSmallPicture(params string[] rows)
        {
            int height = rows.Length;
            int width = rows[0].Length;
            int[] colors = new int[width * height];

            for (int r = 0; r < height; r++)
            {
                for (int c = 0; c < width; c++)
                {
                    char ch = rows[r][c];
                    colors[r * width + c] = ch == '.' ? PictureModel.Empty : ch - 'A';
                }
            }

            return new PictureModel(width, height, colors);
        }

        [Test]
        public void HiddenColor_KeoDuocKhongVaoLoDungMau_SauNLuotLoMauVaVaoDuoc()
        {
            BoardModel board = new BoardModel(5, 5);
            Gecko hiddenGecko = board.AddGecko(0, 10, new[] { new Cell(0, 1), new Cell(0, 2) });
            Gecko helper1 = board.AddGecko(1, 5, new[] { new Cell(2, 1), new Cell(2, 2) });
            Gecko helper2 = board.AddGecko(1, 5, new[] { new Cell(3, 1), new Cell(3, 2) });
            Hole redHole = board.AddHole(new Cell(0, 0), 0);
            board.AddHole(new Cell(1, 1), 1); // Lỗ khác màu (xanh) cạnh đầu tắc kè giấu màu (đỏ).
            board.AddHole(new Cell(2, 0), 1);
            board.AddHole(new Cell(3, 0), 1);

            HiddenColorMechanic hidden = new HiddenColorMechanic();
            hidden.SetHidden(hiddenGecko.Id, 2);
            board.AddMechanic(hidden);

            List<(int Id, int Count)> changes = new List<(int, int)>();
            hidden.CountChanged += (id, count) =>
            {
                changes.Add((id, count));
            };

            // Đang giấu N = 2: kéo bình thường được, nhưng không vào được lỗ đúng màu (GeckoHidden).
            Assert.IsTrue(hidden.IsHidden(hiddenGecko.Id));
            Assert.AreEqual(2, hidden.GetCount(hiddenGecko.Id));
            Assert.IsTrue(board.CanMove(hiddenGecko));
            Assert.IsFalse(board.CanExit(hiddenGecko, GeckoEnd.Head));
            Assert.AreEqual(StepBlock.GeckoHidden, board.GetExitBlock(hiddenGecko, GeckoEnd.Head));

            // Lỗ khác màu vẫn chặn bằng HoleWrongColor (model biết màu thật).
            StepResult wrongHole = board.CheckStep(hiddenGecko, GeckoEnd.Head, new Cell(1, 1));
            Assert.IsFalse(wrongHole.Ok);
            Assert.AreEqual(StepBlock.HoleWrongColor, wrongHole.Block);

            // Lỗ cùng màu bị chặn bằng GeckoHidden.
            StepResult sameHole = board.CheckStep(hiddenGecko, GeckoEnd.Head, new Cell(0, 0));
            Assert.IsFalse(sameHole.Ok);
            Assert.AreEqual(StepBlock.GeckoHidden, sameHole.Block);
            Assert.AreEqual(redHole.Id, sameHole.HoleId);

            // MoveFinder không tính hiddenGecko là nước ra (chỉ tìm thấy 2 helper).
            List<ExitMove> exits = new List<ExitMove>();
            MoveFinder.FindExits(board, exits, true);
            for (int i = 0; i < exits.Count; i++)
            {
                Assert.AreNotEqual(hiddenGecko.Id, exits[i].GeckoId);
            }

            // Kéo đuôi xuống (1,2) vẫn đi bình thường.
            Assert.IsTrue(board.TryStep(hiddenGecko, GeckoEnd.Tail, new Cell(1, 2)).Ok);
            Assert.AreEqual(new Cell(0, 2), hiddenGecko.Cells[0]);
            Assert.AreEqual(new Cell(1, 2), hiddenGecko.Cells[1]);

            // Kéo đầu lại (0,1) để đứng cạnh lỗ đỏ (0,0).
            Assert.IsTrue(board.TryStep(hiddenGecko, GeckoEnd.Head, new Cell(0, 1)).Ok);

            // Lượt 1: helper1 vào lỗ -> N giảm còn 1, vẫn chưa vào được.
            Assert.IsTrue(board.TryStep(helper1, GeckoEnd.Head, new Cell(2, 0)).Ok);
            Assert.AreEqual(1, hidden.GetCount(hiddenGecko.Id));
            Assert.AreEqual(StepBlock.GeckoHidden, board.CheckStep(hiddenGecko, GeckoEnd.Head, new Cell(0, 0)).Block);

            // Lượt 2: helper2 vào lỗ -> N về 0, lộ màu, MoveFinder tìm thấy nước ra và vào lỗ thành công.
            Assert.IsTrue(board.TryStep(helper2, GeckoEnd.Head, new Cell(3, 0)).Ok);
            Assert.AreEqual(0, hidden.GetCount(hiddenGecko.Id));
            Assert.IsFalse(hidden.IsHidden(hiddenGecko.Id));
            Assert.IsTrue(board.CanExit(hiddenGecko, GeckoEnd.Head));
            Assert.AreEqual(StepBlock.None, board.GetExitBlock(hiddenGecko, GeckoEnd.Head));
            Assert.IsTrue(MoveFinder.HasAnyExit(board));

            StepResult enter = board.TryStep(hiddenGecko, GeckoEnd.Head, new Cell(0, 0));
            Assert.IsTrue(enter.Ok);
            Assert.IsTrue(enter.EntersHole);
            Assert.IsTrue(hiddenGecko.IsGone);

            Assert.AreEqual(2, changes.Count);
            Assert.AreEqual((hiddenGecko.Id, 1), changes[0]);
            Assert.AreEqual((hiddenGecko.Id, 0), changes[1]);
        }

        [Test]
        public void HiddenColor_ChiConTacKeGiauMau_MoveFinderVaGameRulesBaoHetDuongDi()
        {
            BoardModel board = new BoardModel(3, 3);
            Gecko hiddenGecko = board.AddGecko(0, 4, new[] { new Cell(1, 1), new Cell(1, 2) });
            board.AddHole(new Cell(1, 0), 0);

            HiddenColorMechanic hidden = new HiddenColorMechanic();
            hidden.SetHidden(hiddenGecko.Id, 1);
            board.AddMechanic(hidden);

            Assert.IsTrue(board.CanMove(hiddenGecko));
            Assert.IsFalse(MoveFinder.HasAnyExit(board));

            PictureModel picture = BuildSmallPicture("AA", "AA");
            TrayModel tray = new TrayModel();
            Assert.AreEqual(GameOutcome.NoMoves, GameRules.Evaluate(board, picture, tray, false));
        }

        [Test]
        public void Nested_HaiLopVaoLoR_KhayNhanR_TacKeHoiTaiChoMauB_VaoLoBThiHet()
        {
            BoardModel board = new BoardModel(4, 5);
            Gecko nestedGecko = board.AddGecko(0, 12, new[] { new Cell(1, 1), new Cell(1, 2), new Cell(1, 3) });
            Hole redHole = board.AddHole(new Cell(1, 0), 0);
            Hole blueHole = board.AddHole(new Cell(0, 1), 1);

            NestedMechanic nested = new NestedMechanic();
            nested.AddInner(nestedGecko.Id, new List<(int, int)> { (1, 8) });
            board.AddMechanic(nested);

            TrayModel tray = new TrayModel();
            List<string> eventOrder = new List<string>();
            List<ExitInfo> exits = new List<ExitInfo>();
            List<Gecko> changedGeckos = new List<Gecko>();
            List<(int GeckoId, int Color)> revealed = new List<(int, int)>();

            board.GeckoExited += info =>
            {
                exits.Add(info);
                eventOrder.Add("GeckoExited");
                Assert.IsTrue(tray.TryPush(info.Color, info.Value, info.GeckoId, out _));
            };
            board.GeckoChanged += g =>
            {
                changedGeckos.Add(g);
                eventOrder.Add("GeckoChanged");
            };
            nested.LayerRevealed += (geckoId, color) =>
            {
                revealed.Add((geckoId, color));
                eventOrder.Add("LayerRevealed");
                // Tại thời điểm LayerRevealed, tắc kè đã hồi màu B tại chỗ.
                Assert.IsFalse(board.Geckos[geckoId].IsGone);
                Assert.AreEqual(color, board.Geckos[geckoId].HeadColor);
            };

            Assert.IsTrue(nested.HasInner(nestedGecko.Id));
            Assert.AreEqual(1, nested.GetLayerCount(nestedGecko.Id));
            Assert.AreEqual(1, nested.GetNextColor(nestedGecko.Id));
            Assert.IsTrue(nested.TryPeekNext(nestedGecko.Id, out InnerLayer peeked));
            Assert.AreEqual(1, peeked.Color);
            Assert.AreEqual(8, peeked.Value);

            // Lớp ngoài R vào lỗ R.
            StepResult firstExit = board.TryStep(nestedGecko, GeckoEnd.Head, new Cell(1, 0));
            Assert.IsTrue(firstExit.Ok);
            Assert.IsTrue(firstExit.EntersHole);
            Assert.IsTrue(redHole.IsGone);

            // Khay nhận lớp R (màu 0, value 12).
            Assert.AreEqual(1, exits.Count);
            Assert.AreEqual(0, exits[0].Color);
            Assert.AreEqual(12, exits[0].Value);
            Assert.IsTrue(tray.Slots[0].IsOccupied);
            Assert.AreEqual(0, tray.Slots[0].Color);
            Assert.AreEqual(12, tray.Slots[0].Remaining);

            // Tắc kè KHÔNG biến mất: hồi lại đúng 3 ô cũ, đổi sang 1 đoạn màu B (1), value 8, len 3.
            Assert.IsFalse(nestedGecko.IsGone);
            Assert.AreEqual(3, nestedGecko.Cells.Count);
            Assert.AreEqual(new Cell(1, 1), nestedGecko.Cells[0]);
            Assert.AreEqual(new Cell(1, 2), nestedGecko.Cells[1]);
            Assert.AreEqual(new Cell(1, 3), nestedGecko.Cells[2]);
            Assert.AreEqual(nestedGecko.Id, board.GeckoIdAt(new Cell(1, 1)));
            Assert.AreEqual(nestedGecko.Id, board.GeckoIdAt(new Cell(1, 2)));
            Assert.AreEqual(nestedGecko.Id, board.GeckoIdAt(new Cell(1, 3)));

            Assert.AreEqual(1, nestedGecko.Segments.Count);
            Assert.AreEqual(1, nestedGecko.HeadColor);
            Assert.AreEqual(1, nestedGecko.TailColor);
            Assert.AreEqual(8, nestedGecko.TotalValue);
            Assert.AreEqual(3, nestedGecko.Segments[0].Length);

            Assert.IsFalse(nested.HasInner(nestedGecko.Id));
            Assert.AreEqual(0, nested.GetLayerCount(nestedGecko.Id));
            Assert.AreEqual(-1, nested.GetNextColor(nestedGecko.Id));

            Assert.AreEqual(1, changedGeckos.Count);
            Assert.AreSame(nestedGecko, changedGeckos[0]);
            Assert.AreEqual(1, revealed.Count);
            Assert.AreEqual((nestedGecko.Id, 1), revealed[0]);
            Assert.AreEqual(new[] { "GeckoExited", "GeckoChanged", "LayerRevealed" }, eventOrder.ToArray());

            // Lớp trong B vào lỗ B -> hết lớp, tắc kè rời hẳn bảng.
            StepResult secondExit = board.TryStep(nestedGecko, GeckoEnd.Head, new Cell(0, 1));
            Assert.IsTrue(secondExit.Ok);
            Assert.IsTrue(secondExit.EntersHole);
            Assert.IsTrue(blueHole.IsGone);
            Assert.IsTrue(nestedGecko.IsGone);
            Assert.AreEqual(0, nestedGecko.Cells.Count);
            Assert.AreEqual(-1, board.GeckoIdAt(new Cell(1, 1)));
            Assert.AreEqual(-1, board.GeckoIdAt(new Cell(1, 2)));
            Assert.AreEqual(-1, board.GeckoIdAt(new Cell(1, 3)));

            // Khay nhận thêm B ở ô 1; không phát thêm GeckoChanged / LayerRevealed.
            Assert.AreEqual(2, exits.Count);
            Assert.AreEqual(1, exits[1].Color);
            Assert.AreEqual(8, exits[1].Value);
            Assert.AreEqual(1, tray.Slots[1].Color);
            Assert.AreEqual(8, tray.Slots[1].Remaining);
            Assert.AreEqual(1, changedGeckos.Count);
            Assert.AreEqual(1, revealed.Count);
        }

        [Test]
        public void Nested_VaoLoBangDuoi_VanHoiDungThuTuODauToiDuoi()
        {
            BoardModel board = new BoardModel(3, 5);
            Gecko nestedGecko = board.AddGecko(0, 5, new[] { new Cell(1, 1), new Cell(1, 2), new Cell(1, 3) });
            board.AddHole(new Cell(1, 4), 0);

            NestedMechanic nested = new NestedMechanic();
            nested.AddInnerLayer(nestedGecko.Id, color: 1, value: 7);
            board.AddMechanic(nested);

            Assert.IsTrue(board.TryStep(nestedGecko, GeckoEnd.Tail, new Cell(1, 4)).Ok);
            Assert.IsFalse(nestedGecko.IsGone);
            Assert.AreEqual(1, nestedGecko.HeadColor);
            Assert.AreEqual(7, nestedGecko.TotalValue);
            Assert.AreEqual(new Cell(1, 1), nestedGecko.Cells[0]);
            Assert.AreEqual(new Cell(1, 2), nestedGecko.Cells[1]);
            Assert.AreEqual(new Cell(1, 3), nestedGecko.Cells[2]);
        }

        [Test]
        public void ColorFloor_DauKhacMauBiChanColorFloor_DauCungMauVaoDuoc_DotThanTruotTheoKhongBiChan()
        {
            BoardModel board = new BoardModel(4, 5);
            // Tắc kè đỏ đơn đoạn đứng ở (0,1)-(0,2), ô sàn xanh đặt ở (0,0).
            Gecko redGecko = board.AddGecko(0, 5, new[] { new Cell(0, 1), new Cell(0, 2) });
            // Tắc kè xanh đơn đoạn đứng ở (1,1)-(1,2), kề ô sàn xanh (1,0).
            Gecko blueGecko = board.AddGecko(1, 5, new[] { new Cell(1, 1), new Cell(1, 2) });
            // Tắc kè 2 đoạn [R len 2, B len 2] ở hàng 2: đầu đỏ (2,2)-(2,3), đuôi xanh (2,4)-(3,4).
            // Sàn đỏ ở (2,1): đầu đỏ đi vào (2,1) rồi bước tiếp sang (2,0) để các đốt thân xanh trượt qua (2,1).
            Gecko linkedGecko = board.AddGecko(
                new[] { new Cell(2, 2), new Cell(2, 3), new Cell(2, 4), new Cell(3, 4) },
                new[]
                {
                    new GeckoSegment(0, 6, 2),
                    new GeckoSegment(1, 6, 2),
                });

            ColorFloorMechanic floors = new ColorFloorMechanic();
            floors.AddFloor(new Cell(0, 0), 1); // sàn xanh
            floors.AddFloor(new Cell(1, 0), 1); // sàn xanh
            floors.AddFloor(new Cell(2, 1), 0); // sàn đỏ
            floors.AddFloor(new Cell(3, 3), 0); // sàn đỏ ngay cạnh đuôi xanh (3,4)
            board.AddMechanic(floors);

            // Đầu đỏ vào sàn xanh -> ColorFloor.
            StepResult redBlocked = board.TryStep(redGecko, GeckoEnd.Head, new Cell(0, 0));
            Assert.IsFalse(redBlocked.Ok);
            Assert.AreEqual(StepBlock.ColorFloor, redBlocked.Block);

            // Đầu xanh vào sàn xanh -> hợp lệ.
            StepResult blueOk = board.TryStep(blueGecko, GeckoEnd.Head, new Cell(1, 0));
            Assert.IsTrue(blueOk.Ok);
            Assert.AreEqual(new Cell(1, 0), blueGecko.Cells[0]);

            // Đuôi xanh của linkedGecko bước sang sàn đỏ (3,3) -> bị chặn ColorFloor.
            StepResult tailWrongFloor = board.TryStep(linkedGecko, GeckoEnd.Tail, new Cell(3, 3));
            Assert.IsFalse(tailWrongFloor.Ok);
            Assert.AreEqual(StepBlock.ColorFloor, tailWrongFloor.Block);

            // Đầu đỏ đi vào sàn đỏ (2,1) -> được; tiếp tục đi sang (2,0) rồi (3,0) để đoạn đuôi xanh trượt qua sàn đỏ (2,1) -> không bị chặn!
            Assert.IsTrue(board.TryStep(linkedGecko, GeckoEnd.Head, new Cell(2, 1)).Ok);
            Assert.IsTrue(board.TryStep(linkedGecko, GeckoEnd.Head, new Cell(2, 0)).Ok);
            Assert.IsTrue(board.TryStep(linkedGecko, GeckoEnd.Head, new Cell(3, 0)).Ok);
            // Lúc này đốt thứ 3 (chỉ số 2, thuộc đoạn xanh B) đang nằm ngay trên ô sàn đỏ (2,1).
            Assert.AreEqual(new Cell(2, 1), linkedGecko.Cells[2]);
        }

        [Test]
        public void ColorFloor_TacKeGiauMauDungMauThat_VaKhongChanTacKeDungSanLucDungMan()
        {
            BoardModel board = new BoardModel(3, 4);
            // Tắc kè đỏ đứng sẵn trên ô sàn xanh (0,2), nhưng vẫn kéo đầu sang sàn đỏ (0,0) được và bị chặn ở sàn xanh (1,1).
            Gecko hiddenRed = board.AddGecko(0, 5, new[] { new Cell(0, 1), new Cell(0, 2) });

            HiddenColorMechanic hidden = new HiddenColorMechanic();
            hidden.SetHidden(hiddenRed.Id, 2);
            ColorFloorMechanic floors = new ColorFloorMechanic();
            floors.AddFloor(new Cell(0, 2), 1); // ô đuôi đang đứng sẵn: khác màu nhưng không chặn lúc dựng màn
            floors.AddFloor(new Cell(0, 0), 0); // sàn đỏ = màu thật của hiddenRed
            floors.AddFloor(new Cell(1, 1), 1); // sàn xanh != màu thật của hiddenRed
            board.AddMechanic(hidden);
            board.AddMechanic(floors);

            Assert.AreEqual(StepBlock.ColorFloor, board.CheckStep(hiddenRed, GeckoEnd.Head, new Cell(1, 1)).Block);
            Assert.IsTrue(board.TryStep(hiddenRed, GeckoEnd.Head, new Cell(0, 0)).Ok);
            Assert.AreEqual(new Cell(0, 0), hiddenRed.Cells[0]);
        }

        [Test]
        public void Linked_NhieuDoan_KeoDauVaoLoRConBKeoTiepVaoLoB_VaVaoBangDuoiSoMauDuoi()
        {
            // Kịch bản 1: [R len 2, B len 2] kéo đầu (R) vào lỗ R -> 1 đoạn R lên khay, còn B 2 ô; kéo đầu B vào lỗ B -> hết.
            BoardModel board = new BoardModel(4, 6);
            Gecko linked = board.AddGecko(
                new[] { new Cell(1, 1), new Cell(1, 2), new Cell(1, 3), new Cell(1, 4) },
                new[]
                {
                    new GeckoSegment(0, 10, 2),
                    new GeckoSegment(1, 8, 2),
                });
            Hole redHole = board.AddHole(new Cell(1, 0), 0);
            Hole blueHole = board.AddHole(new Cell(0, 1), 1);

            TrayModel tray = new TrayModel();
            List<ExitInfo> exits = new List<ExitInfo>();
            board.GeckoExited += info =>
            {
                exits.Add(info);
                Assert.IsTrue(tray.TryPush(info.Color, info.Value, info.GeckoId, out _));
            };

            StepResult headExit = board.TryStep(linked, GeckoEnd.Head, new Cell(1, 0));
            Assert.IsTrue(headExit.Ok);
            Assert.IsTrue(headExit.EntersHole);
            Assert.IsTrue(redHole.IsGone);
            Assert.IsFalse(linked.IsGone);

            Assert.AreEqual(1, exits.Count);
            Assert.AreEqual(0, exits[0].Color);
            Assert.AreEqual(10, exits[0].Value);
            Assert.AreEqual(2, exits[0].Cells.Length);
            Assert.AreEqual(0, tray.Slots[0].Color);
            Assert.AreEqual(10, tray.Slots[0].Remaining);

            // Còn lại tắc kè B dài 2 ô ở [(1,1), (1,2)], kéo tiếp vào lỗ B (0,1) -> rời hẳn bảng.
            Assert.AreEqual(1, linked.Segments.Count);
            Assert.AreEqual(1, linked.HeadColor);
            Assert.AreEqual(1, linked.TailColor);
            Assert.AreEqual(2, linked.Cells.Count);
            Assert.AreEqual(new Cell(1, 1), linked.Cells[0]);
            Assert.AreEqual(new Cell(1, 2), linked.Cells[1]);

            StepResult secondExit = board.TryStep(linked, GeckoEnd.Head, new Cell(0, 1));
            Assert.IsTrue(secondExit.Ok);
            Assert.IsTrue(secondExit.EntersHole);
            Assert.IsTrue(blueHole.IsGone);
            Assert.IsTrue(linked.IsGone);
            Assert.AreEqual(2, exits.Count);
            Assert.AreEqual(1, exits[1].Color);
            Assert.AreEqual(8, exits[1].Value);
            Assert.AreEqual(1, tray.Slots[1].Color);
            Assert.AreEqual(8, tray.Slots[1].Remaining);

            // Kịch bản 2: vào bằng đuôi phải so màu đoạn đuôi (B), không so màu đầu (R).
            BoardModel tailBoard = new BoardModel(4, 6);
            Gecko linkedTail = tailBoard.AddGecko(
                new[] { new Cell(1, 1), new Cell(1, 2), new Cell(1, 3), new Cell(1, 4) },
                new[]
                {
                    new GeckoSegment(0, 10, 2),
                    new GeckoSegment(1, 8, 2),
                });
            tailBoard.AddHole(new Cell(0, 4), 0); // lỗ R ngay cạnh đuôi B -> phải chặn
            Hole tailBlueHole = tailBoard.AddHole(new Cell(1, 5), 1); // lỗ B ngay cạnh đuôi B -> vào được

            StepResult wrongTail = tailBoard.CheckStep(linkedTail, GeckoEnd.Tail, new Cell(0, 4));
            Assert.IsFalse(wrongTail.Ok);
            Assert.AreEqual(StepBlock.HoleWrongColor, wrongTail.Block);

            StepResult okTail = tailBoard.TryStep(linkedTail, GeckoEnd.Tail, new Cell(1, 5));
            Assert.IsTrue(okTail.Ok);
            Assert.IsTrue(okTail.EntersHole);
            Assert.IsTrue(tailBlueHole.IsGone);
            Assert.IsFalse(linkedTail.IsGone);
            Assert.AreEqual(1, linkedTail.Segments.Count);
            Assert.AreEqual(0, linkedTail.HeadColor);
            Assert.AreEqual(2, linkedTail.Cells.Count);
            Assert.AreEqual(new Cell(1, 3), linkedTail.Cells[0]);
            Assert.AreEqual(new Cell(1, 4), linkedTail.Cells[1]);

            // Đoạn R còn lại kéo được vào lỗ R (0,4) bằng đuôi (1,4).
            StepResult finishRed = tailBoard.TryStep(linkedTail, GeckoEnd.Tail, new Cell(0, 4));
            Assert.IsTrue(finishRed.Ok);
            Assert.IsTrue(finishRed.EntersHole);
            Assert.IsTrue(linkedTail.IsGone);
        }

        [Test]
        public void LevelBuilderVaValidator_DuCoCheMoiTuJson_BatBienMauTinhLopTrong_VaJsonCuKhongCoCoChe()
        {
            PictureData picture = CreateValid21x14Picture();
            LevelData level = new LevelData
            {
                id = "all_mechanics_2",
                pictureId = picture.id,
                introMechanics = new List<string>
                {
                    MechanicKeys.HiddenColor,
                    MechanicKeys.Nested,
                    MechanicKeys.ColorFloor,
                    MechanicKeys.Linked,
                },
                traySlots = 4,
                board = new BoardData
                {
                    rows = 6,
                    cols = 6,
                    walls = new List<CellData> { new CellData { r = 5, c = 5 } },
                    holes = new List<HoleData>
                    {
                        new HoleData { r = 0, c = 0, colors = new List<string> { "R" }, kind = "normal" },
                        new HoleData { r = 2, c = 0, colors = new List<string> { "B" }, kind = "normal" },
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
                                new SegmentData { color = "R", value = 110, len = 2 },
                            },
                            hidden = 2,
                            inner = new List<InnerLayerData>
                            {
                                new InnerLayerData { color = "B", value = 44 },
                            },
                        },
                        new GeckoData
                        {
                            cells = new List<CellData>
                            {
                                new CellData { r = 2, c = 1 },
                                new CellData { r = 2, c = 2 },
                                new CellData { r = 2, c = 3 },
                                new CellData { r = 2, c = 4 },
                            },
                            segs = new List<SegmentData>
                            {
                                new SegmentData { color = "B", value = 40, len = 2 },
                                new SegmentData { color = "R", value = 100, len = 2 },
                            },
                        },
                    },
                    floors = new List<FloorData>
                    {
                        new FloorData { r = 1, c = 1, color = "R" },
                        new FloorData { r = 2, c = 2, color = "B" }, // sàn dưới thân tắc kè: hợp lệ
                    },
                },
            };

            // Bất biến màu: R = 110 + 100 = 210, B = 44 (inner) + 40 = 84 -> khớp tranh 21x14!
            List<string> okErrors = new List<string>();
            Assert.IsTrue(LevelValidator.CheckColorInvariant(level, picture, okErrors), string.Join("; ", okErrors));
            Assert.IsTrue(LevelValidator.CheckStructure(level, picture, okErrors), string.Join("; ", okErrors));

            // Round-trip qua JSON và dựng bằng LevelBuilder.
            LevelData restored = LevelData.FromJson(level.ToJson());
            BoardModel board = LevelBuilder.BuildBoard(restored, picture);

            Assert.AreEqual(3, board.Mechanics.Count);
            HiddenColorMechanic hidden = LevelBuilder.FindMechanic<HiddenColorMechanic>(board);
            NestedMechanic nested = LevelBuilder.FindMechanic<NestedMechanic>(board);
            ColorFloorMechanic floors = LevelBuilder.FindMechanic<ColorFloorMechanic>(board);

            Assert.IsNotNull(hidden);
            Assert.IsNotNull(nested);
            Assert.IsNotNull(floors);

            Assert.AreEqual(2, hidden.GetCount(0));
            Assert.AreEqual(0, hidden.GetCount(1));

            Assert.AreEqual(1, nested.GetLayerCount(0));
            Assert.IsTrue(nested.TryPeekNext(0, out InnerLayer layer));
            Assert.AreEqual(1, layer.Color); // 'B' = 1
            Assert.AreEqual(44, layer.Value);

            Assert.AreEqual(2, floors.Floors.Count);
            Assert.AreEqual(0, floors.GetColor(new Cell(1, 1))); // 'R' = 0
            Assert.AreEqual(1, floors.GetColor(new Cell(2, 2))); // 'B' = 1

            Assert.AreEqual(2, board.Geckos[1].Segments.Count);

            // Kiểm tra Validator bắt lỗi bất biến màu khi sửa value lớp trong.
            level.board.geckos[0].inner[0].value = 40; // B = 80 != 84
            List<string> invErrors = new List<string>();
            Assert.IsFalse(LevelValidator.CheckColorInvariant(level, picture, invErrors));
            Assert.AreEqual(1, invErrors.Count);
            Assert.AreEqual("Màu B: tắc kè 80, tranh 84", invErrors[0]);
            level.board.geckos[0].inner[0].value = 44;

            // Kiểm tra Validator bắt lỗi cấu trúc: hidden > 9, inner sai màu & value < 1, floor đè tường & đè lỗ & ngoài biên.
            level.board.geckos[0].hidden = 10;
            level.board.geckos[0].inner.Add(new InnerLayerData { color = "Z", value = 0 });
            level.board.floors.Add(new FloorData { r = 5, c = 5, color = "R" }); // đè tường
            level.board.floors.Add(new FloorData { r = 0, c = 0, color = "R" }); // đè lỗ
            level.board.floors.Add(new FloorData { r = 6, c = 0, color = "Z" }); // ngoài biên + sai màu
            List<string> structErrors = new List<string>();
            Assert.IsFalse(LevelValidator.CheckStructure(level, picture, structErrors));
            Assert.GreaterOrEqual(structErrors.Count, 6);

            // JSON đời cũ không có trường cơ chế mới vẫn đọc bình thường và không gắn cơ chế nào.
            const string legacyJson = @"{
                ""id"": ""legacy_02"",
                ""pictureId"": ""mech2_pic_21x14"",
                ""hard"": false,
                ""introMechanics"": [],
                ""traySlots"": 4,
                ""board"": {
                    ""rows"": 4,
                    ""cols"": 4,
                    ""walls"": [{ ""r"": 3, ""c"": 3 }],
                    ""holes"": [{ ""r"": 0, ""c"": 0, ""colors"": [""R""], ""kind"": ""normal"" }],
                    ""geckos"": [{
                        ""cells"": [{ ""r"": 0, ""c"": 1 }, { ""r"": 0, ""c"": 2 }],
                        ""segs"": [{ ""color"": ""R"", ""value"": 210, ""len"": 2 }]
                    }]
                }
            }";

            LevelData legacyLevel = LevelData.FromJson(legacyJson);
            BoardModel legacyBoard = LevelBuilder.BuildBoard(legacyLevel, picture);
            Assert.AreEqual(0, legacyBoard.Mechanics.Count);
            Assert.IsNull(LevelBuilder.FindMechanic<HiddenColorMechanic>(legacyBoard));
            Assert.IsNull(LevelBuilder.FindMechanic<NestedMechanic>(legacyBoard));
            Assert.IsNull(LevelBuilder.FindMechanic<ColorFloorMechanic>(legacyBoard));
        }

        [Test]
        public void Clone_DocLapTrangThaiCoCheDot2_KhongAnhHuongBanGoc()
        {
            BoardModel original = new BoardModel(5, 5);
            Gecko nestedGecko = original.AddGecko(0, 10, new[] { new Cell(0, 1), new Cell(0, 2) });
            Gecko hiddenGecko = original.AddGecko(1, 5, new[] { new Cell(2, 1), new Cell(2, 2) });
            original.AddHole(new Cell(0, 0), 0);
            original.AddHole(new Cell(2, 0), 1);

            HiddenColorMechanic origHidden = new HiddenColorMechanic();
            origHidden.SetHidden(hiddenGecko.Id, 1);

            NestedMechanic origNested = new NestedMechanic();
            origNested.AddInner(nestedGecko.Id, new List<(int, int)> { (1, 6), (0, 4) });

            ColorFloorMechanic origFloor = new ColorFloorMechanic();
            origFloor.AddFloor(new Cell(1, 1), 0);

            original.AddMechanic(origHidden);
            original.AddMechanic(origNested);
            original.AddMechanic(origFloor);

            int originalEvents = 0;
            original.GeckoChanged += _ => { originalEvents++; };
            origHidden.CountChanged += (_, __) => { originalEvents++; };
            origNested.LayerRevealed += (_, __) => { originalEvents++; };

            BoardModel clone = original.Clone();
            HiddenColorMechanic cloneHidden = LevelBuilder.FindMechanic<HiddenColorMechanic>(clone);
            NestedMechanic cloneNested = LevelBuilder.FindMechanic<NestedMechanic>(clone);
            ColorFloorMechanic cloneFloor = LevelBuilder.FindMechanic<ColorFloorMechanic>(clone);

            // Biến đổi trên bản sao: nestedGecko vào lỗ -> lộ lớp 1 (B), giảm hiddenGecko về 0; thêm sàn màu trên bản sao.
            Assert.IsTrue(clone.TryStep(clone.Geckos[nestedGecko.Id], GeckoEnd.Head, new Cell(0, 0)).Ok);
            cloneFloor.AddFloor(new Cell(3, 3), 1);

            Assert.AreEqual(1, clone.Geckos[nestedGecko.Id].HeadColor);
            Assert.AreEqual(1, cloneNested.GetLayerCount(nestedGecko.Id));
            Assert.AreEqual(0, cloneHidden.GetCount(hiddenGecko.Id));
            Assert.AreEqual(2, cloneFloor.Floors.Count);

            // Bản gốc hoàn toàn không đổi và không phát sự kiện nào.
            Assert.AreEqual(0, originalEvents);
            Assert.AreEqual(0, nestedGecko.HeadColor);
            Assert.AreEqual(2, origNested.GetLayerCount(nestedGecko.Id));
            Assert.AreEqual(1, origHidden.GetCount(hiddenGecko.Id));
            Assert.AreEqual(1, origFloor.Floors.Count);
            Assert.AreEqual(-1, origFloor.GetColor(new Cell(3, 3)));
        }

        [Test]
        public void Validator_TacKeNamSanTrenSanKhacMau_BaoLoi()
        {
            // Màn 9 cũ: con đỏ nằm sẵn trên sàn trắng lúc vào màn -> sai luật sàn màu.
            LevelData level = new LevelData
            {
                id = "floor_under_gecko",
                board = new BoardData
                {
                    rows = 3,
                    cols = 3,
                    geckos = new List<GeckoData>
                    {
                        new GeckoData
                        {
                            cells = new List<CellData> { new CellData { r = 1, c = 0 }, new CellData { r = 1, c = 1 } },
                            segs = new List<SegmentData> { new SegmentData { color = "R", value = 1, len = 2 } },
                        },
                    },
                    floors = new List<FloorData>
                    {
                        new FloorData { r = 1, c = 0, color = "R" }, // cùng màu: hợp lệ
                        new FloorData { r = 1, c = 1, color = "W" }, // khác màu: lỗi
                    },
                },
            };

            List<string> errors = new List<string>();
            LevelValidator.CheckStructure(level, null, errors);
            Assert.AreEqual(1, errors.FindAll(e => e.Contains("nằm sẵn trên sàn màu")).Count, string.Join("; ", errors));
            Assert.IsTrue(errors.Exists(e => e.Contains("'W' tại (1,1)")), string.Join("; ", errors));
        }
    }
}
