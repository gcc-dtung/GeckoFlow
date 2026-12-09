using System.Collections.Generic;
using SnackyGo.Core.Foundation;
using NUnit.Framework;
using UnityEngine;

namespace SnackyGo.Features.Gameplay.Tests
{
    /// <summary>
    /// EditMode: kiểm thử luật và model cho 3 booster (Chui lỗ, Xóa màu, Búa) – T-028.
    /// Chạy: Window → General → Test Runner → EditMode (lọc assembly SnackyGo.Tests).
    /// </summary>
    public class BoosterTests
    {
        private static PictureModel BuildPicture(params string[] rows)
        {
            int height = rows.Length;
            int width = rows[0].Length;
            int[] colors = new int[width * height];

            for (int r = 0; r < height; r++)
            {
                string row = rows[r];
                for (int c = 0; c < width; c++)
                {
                    char ch = row[c];
                    colors[r * width + c] = ch == '.' ? PictureModel.Empty : ch - 'A';
                }
            }

            return new PictureModel(width, height, colors);
        }

        [Test]
        public void BoosterRules_MoKhoaVaGiaDungTheoGDD()
        {
            Assert.AreEqual(2, BoosterRules.UnlockGift);

            // Chỉ số màn mở khóa (0-based): Màn 1 = 0, Màn 7 = 6, Màn 9 = 8.
            Assert.AreEqual(0, BoosterRules.UnlockLevelIndex(BoosterType.Pull));
            Assert.AreEqual(6, BoosterRules.UnlockLevelIndex(BoosterType.ClearColor));
            Assert.AreEqual(8, BoosterRules.UnlockLevelIndex(BoosterType.Hammer));

            // Giá coin khi hết lượt: 100 / 200 / 120.
            Assert.AreEqual(100, BoosterRules.CoinPrice(BoosterType.Pull));
            Assert.AreEqual(200, BoosterRules.CoinPrice(BoosterType.ClearColor));
            Assert.AreEqual(120, BoosterRules.CoinPrice(BoosterType.Hammer));

            // Kiểm tra biên mở khóa.
            Assert.IsTrue(BoosterRules.IsUnlocked(BoosterType.Pull, 0));
            Assert.IsFalse(BoosterRules.IsUnlocked(BoosterType.ClearColor, 5));
            Assert.IsTrue(BoosterRules.IsUnlocked(BoosterType.ClearColor, 6));
            Assert.IsFalse(BoosterRules.IsUnlocked(BoosterType.Hammer, 7));
            Assert.IsTrue(BoosterRules.IsUnlocked(BoosterType.Hammer, 8));
        }

        [Test]
        public void TryFindPullTarget_ChonLoGanNhatCungMau_VaBoQuaDaChanDuong()
        {
            BoardModel board = new BoardModel(5, 5);
            Gecko gecko = board.AddGecko(0, 10, new[] { new Cell(2, 2), new Cell(2, 3) });

            // Đặt đá chắn hoàn toàn xung quanh đầu tắc kè (Chui lỗ phải bỏ qua đường đi).
            RockMechanic rocks = new RockMechanic();
            rocks.AddRock(new Cell(1, 2), 3);
            rocks.AddRock(new Cell(3, 2), 3);
            rocks.AddRock(new Cell(2, 1), 3);
            board.AddMechanic(rocks);

            Hole farHole = board.AddHole(new Cell(0, 0), 0);   // Manhattan tới Head(2,2) = 4
            Hole nearHole = board.AddHole(new Cell(0, 2), 0);  // Manhattan tới Head(2,2) = 2
            board.AddHole(new Cell(2, 4), 1);                  // Khác màu, bỏ qua

            bool ok = BoosterRules.TryFindPullTarget(board, gecko, out GeckoEnd end, out int holeId, out StepBlock reason);
            Assert.IsTrue(ok);
            Assert.AreEqual(StepBlock.None, reason);
            Assert.AreEqual(GeckoEnd.Head, end);
            Assert.AreEqual(nearHole.Id, holeId);
            Assert.AreNotEqual(farHole.Id, holeId);
        }

        [Test]
        public void TryFindPullTarget_KhongCoLoCungMauHoacBiChan_TraVeFalse()
        {
            BoardModel board = new BoardModel(4, 4);
            Gecko g1 = board.AddGecko(0, 6, new[] { new Cell(1, 1), new Cell(1, 2) });
            board.AddHole(new Cell(0, 0), 1); // Sai màu

            Assert.IsFalse(BoosterRules.TryFindPullTarget(board, g1, out _, out _, out StepBlock noMatchReason));
            Assert.AreEqual(StepBlock.HoleClosed, noMatchReason);

            // Thêm lỗ cùng màu nhưng bị đóng băng -> trả về HoleFrozen.
            Hole frozenHole = board.AddHole(new Cell(0, 3), 0);
            FrozenHoleMechanic frozenHoles = new FrozenHoleMechanic();
            frozenHoles.SetFrozen(frozenHole.Id, 2);
            board.AddMechanic(frozenHoles);

            Assert.IsFalse(BoosterRules.TryFindPullTarget(board, g1, out _, out _, out StepBlock frozenHoleReason));
            Assert.AreEqual(StepBlock.HoleFrozen, frozenHoleReason);

            // Mở băng lỗ nhưng đóng băng tắc kè -> trả về GeckoFrozen.
            frozenHoles.SetFrozen(frozenHole.Id, 0);
            FrozenGeckoMechanic frozenGeckos = new FrozenGeckoMechanic();
            frozenGeckos.SetFrozen(g1.Id, 2);
            board.AddMechanic(frozenGeckos);

            Assert.IsFalse(BoosterRules.TryFindPullTarget(board, g1, out _, out _, out StepBlock frozenGeckoReason));
            Assert.AreEqual(StepBlock.GeckoFrozen, frozenGeckoReason);
        }

        [Test]
        public void TryFindPullTarget_RanNhieuDoan_ChonDauKhopMauVaUuTienDauKhiHoa()
        {
            BoardModel board = new BoardModel(5, 5);
            Gecko linked = board.AddGecko(
                new[] { new Cell(2, 1), new Cell(2, 2), new Cell(2, 3) },
                new[]
                {
                    new GeckoSegment(0, 5, 1),
                    new GeckoSegment(1, 5, 2),
                });

            // Khoảng cách từ Head(2,1) tới holeHead(0,1) = 2; từ Tail(2,3) tới holeTail(0,3) = 2 -> hòa ưu tiên Head.
            Hole holeHead = board.AddHole(new Cell(0, 1), 0);
            Hole holeTail = board.AddHole(new Cell(0, 3), 1);

            Assert.IsTrue(BoosterRules.TryFindPullTarget(board, linked, out GeckoEnd tieEnd, out int tieHole, out _));
            Assert.AreEqual(GeckoEnd.Head, tieEnd);
            Assert.AreEqual(holeHead.Id, tieHole);

            // Nếu chỉ có lỗ khớp màu đuôi gần hơn (đóng lỗ đầu): chọn Tail.
            FrozenHoleMechanic fh = new FrozenHoleMechanic();
            fh.SetFrozen(holeHead.Id, 2);
            board.AddMechanic(fh);

            Assert.IsTrue(BoosterRules.TryFindPullTarget(board, linked, out GeckoEnd tailEnd, out int tailHole, out _));
            Assert.AreEqual(GeckoEnd.Tail, tailEnd);
            Assert.AreEqual(holeTail.Id, tailHole);
        }

        [Test]
        public void TryForceExit_RanKhongKeLo_VaoDuocTangLuotLoBienMatVaPhatGeckoExited()
        {
            BoardModel board = new BoardModel(5, 5);
            Gecko gecko = board.AddGecko(2, 12, new[] { new Cell(4, 3), new Cell(4, 4) });
            Hole hole = board.AddHole(new Cell(0, 0), 2); // Xa tắc kè, không kề

            RockMechanic rocks = new RockMechanic();
            rocks.AddRock(new Cell(2, 2), 2);
            board.AddMechanic(rocks);

            List<ExitInfo> exits = new List<ExitInfo>();
            board.GeckoExited += info => exits.Add(info);

            bool ok = board.TryForceExit(gecko, GeckoEnd.Head, hole.Id, out StepBlock reason);
            Assert.IsTrue(ok);
            Assert.AreEqual(StepBlock.None, reason);
            Assert.IsTrue(gecko.IsGone);
            Assert.IsTrue(hole.IsGone);
            Assert.AreEqual(-1, board.HoleIdAt(new Cell(0, 0)));
            Assert.AreEqual(-1, board.GeckoIdAt(new Cell(4, 3)));
            Assert.AreEqual(-1, board.GeckoIdAt(new Cell(4, 4)));
            Assert.AreEqual(1, board.Turns);

            // Cơ chế OnTurn phải chạy như exit thường (đá giảm từ 2 xuống 1).
            Assert.AreEqual(1, rocks.Rocks[0].Count);

            // GeckoExited phát đúng 1 lần.
            Assert.AreEqual(1, exits.Count);
            Assert.AreEqual(gecko.Id, exits[0].GeckoId);
            Assert.AreEqual(hole.Id, exits[0].HoleId);
            Assert.AreEqual(2, exits[0].Color);
            Assert.AreEqual(12, exits[0].Value);
        }

        [Test]
        public void RemoveGecko_TieuMauCuaLo_HetMauThiLoBienMat()
        {
            BoardModel board = new BoardModel(4, 4);
            Gecko a = board.AddGecko(1, 9, new[] { new Cell(1, 1), new Cell(1, 2) });
            Gecko b = board.AddGecko(2, 9, new[] { new Cell(2, 1), new Cell(2, 2) });
            Hole single = board.AddHole(new Cell(0, 0), 1);
            Hole queue = board.AddHole(new Cell(3, 3), new List<int> { 2, 1 }, HoleKind.Normal);

            // Lỗ đang nhận đúng màu 1 bị tiêu trước, lỗ hàng đợi (2, 1) giữ nguyên.
            Assert.IsTrue(board.RemoveGecko(a));
            Assert.IsTrue(single.IsGone);
            Assert.AreEqual(2, queue.Colors.Count);

            Assert.IsTrue(board.RemoveGecko(b));
            Assert.IsFalse(queue.IsGone);
            Assert.AreEqual(1, queue.CurrentColor);
        }

        [Test]
        public void RemoveGecko_GiaiPhongOKhongTangLuotVaPhatGeckoRemoved()
        {
            BoardModel board = new BoardModel(4, 4);
            Gecko g = board.AddGecko(1, 9, new[] { new Cell(1, 1), new Cell(1, 2), new Cell(2, 2) });

            List<Gecko> removed = new List<Gecko>();
            board.GeckoRemoved += gecko => removed.Add(gecko);

            Assert.IsTrue(board.RemoveGecko(g));
            Assert.IsTrue(g.IsGone);
            Assert.AreEqual(0, g.Cells.Count);
            Assert.AreEqual(0, g.Segments.Count);
            Assert.AreEqual(-1, board.GeckoIdAt(new Cell(1, 1)));
            Assert.AreEqual(-1, board.GeckoIdAt(new Cell(1, 2)));
            Assert.AreEqual(-1, board.GeckoIdAt(new Cell(2, 2)));
            Assert.AreEqual(0, board.Turns);
            Assert.AreEqual(1, removed.Count);
            Assert.AreSame(g, removed[0]);

            // Gọi lại trên rắn đã rời bảng trả về false và không phát thêm sự kiện.
            Assert.IsFalse(board.RemoveGecko(g));
            Assert.AreEqual(1, removed.Count);
        }

        [Test]
        public void ForceEatColor_AnDungSoPixel_UuTienLoVaAnDuocPixelBiBoc()
        {
            // Hàng đáy là A, bên trong có B bị bọc kín bởi A, hàng trên cũng có B.
            PictureModel pic = BuildPicture(
                "ABA",
                "ABA",
                "AAA"
            );

            List<(Cell Cell, int Color)> eatenEvents = new List<(Cell, int)>();
            pic.PixelEaten += (cell, color) => eatenEvents.Add((cell, color));

            // Ban đầu không có pixel màu B (1) nào đang lộ, nhưng ForceEatColor vẫn ăn được 2 pixel B bị bọc.
            Assert.AreEqual(0, pic.CountExposed(1));
            int eatenB = pic.ForceEatColor(1, 2);
            Assert.AreEqual(2, eatenB);
            Assert.AreEqual(7, pic.PixelsLeft);
            Assert.AreEqual(PictureModel.Empty, pic.ColorAt(0, 1));
            Assert.AreEqual(PictureModel.Empty, pic.ColorAt(1, 1));
            Assert.AreEqual(2, eatenEvents.Count);
            // Vì bị bọc kín bởi hàng đáy A, hai ô trống này chưa thông xuống đáy.
            Assert.IsFalse(pic.IsOpen(1, 1));
            Assert.IsFalse(pic.IsOpen(0, 1));

            // Ăn 3 pixel màu A (0): phải ưu tiên 3 pixel đang lộ ở hàng đáy trước, mở thông toàn bộ cột giữa.
            int eatenA = pic.ForceEatColor(0, 3);
            Assert.AreEqual(3, eatenA);
            Assert.AreEqual(4, pic.PixelsLeft);
            Assert.AreEqual(PictureModel.Empty, pic.ColorAt(2, 0));
            Assert.AreEqual(PictureModel.Empty, pic.ColorAt(2, 1));
            Assert.AreEqual(PictureModel.Empty, pic.ColorAt(2, 2));
            Assert.IsTrue(pic.IsOpen(1, 1), "Khi vách đáy vỡ, túi trống bên trên phải thông xuống đáy");
            Assert.IsTrue(pic.IsOpen(0, 1));

            // Yêu cầu ăn nhiều hơn số pixel còn lại -> chỉ ăn hết số hiện có (4 pixel A).
            int restA = pic.ForceEatColor(0, 10);
            Assert.AreEqual(4, restA);
            Assert.AreEqual(0, pic.PixelsLeft);
            Assert.AreEqual(9, eatenEvents.Count);
        }

        [Test]
        public void TryHammer_VoiRockFrozenVaLockKey_PhaDungVaOTrongTraVeFalse()
        {
            BoardModel board = new BoardModel(5, 5);
            Gecko frozenGecko = board.AddGecko(0, 5, new[] { new Cell(0, 0), new Cell(0, 1) });
            Gecko lockedGecko = board.AddGecko(1, 5, new[] { new Cell(2, 0), new Cell(2, 1) });
            Gecko keyGecko = board.AddGecko(2, 5, new[] { new Cell(4, 0), new Cell(4, 1) });
            Hole frozenHole = board.AddHole(new Cell(0, 4), 0);

            RockMechanic rocks = new RockMechanic();
            Cell rockCell = new Cell(1, 2);
            rocks.AddRock(rockCell, 3);
            board.AddMechanic(rocks);

            FrozenGeckoMechanic frozenGeckos = new FrozenGeckoMechanic();
            frozenGeckos.SetFrozen(frozenGecko.Id, 3);
            board.AddMechanic(frozenGeckos);

            FrozenHoleMechanic frozenHoles = new FrozenHoleMechanic();
            frozenHoles.SetFrozen(frozenHole.Id, 2);
            board.AddMechanic(frozenHoles);

            LockKeyMechanic lockKeys = new LockKeyMechanic();
            lockKeys.AddLock(lockedGecko.Id, MechanicKeys.LockGold);
            lockKeys.AddKey(keyGecko.Id, MechanicKeys.LockGold);
            lockKeys.FinalizeNeeds();
            board.AddMechanic(lockKeys);

            int rockEvents = 0;
            int frozenGeckoEvents = 0;
            int frozenHoleEvents = 0;
            int lockEvents = 0;
            rocks.Changed += _ => rockEvents++;
            frozenGeckos.CountChanged += (id, count) => frozenGeckoEvents++;
            frozenHoles.CountChanged += (id, count) => frozenHoleEvents++;
            lockKeys.Changed += () => lockEvents++;

            // 1. Đập đá -> ô đi được.
            Assert.IsTrue(rocks.IsCellBlocked(board, rockCell));
            Assert.IsTrue(board.TryHammer(rockCell));
            Assert.IsFalse(rocks.IsCellBlocked(board, rockCell));
            Assert.IsTrue(rocks.Rocks[0].IsBroken);
            Assert.AreEqual(1, rockEvents);

            // Đập lại ô đá đã vỡ -> false.
            Assert.IsFalse(board.TryHammer(rockCell));

            // 2. Đập rắn đóng băng -> tan băng hẳn.
            Assert.IsFalse(board.CanMove(frozenGecko));
            Assert.IsTrue(board.TryHammer(new Cell(0, 1)));
            Assert.IsTrue(board.CanMove(frozenGecko));
            Assert.AreEqual(0, frozenGeckos.GetCount(frozenGecko.Id));
            Assert.AreEqual(1, frozenGeckoEvents);

            // 3. Đập lỗ đóng băng -> lỗ mở.
            Assert.IsFalse(board.IsHoleOpen(frozenHole));
            Assert.IsTrue(board.TryHammer(frozenHole.Cell));
            Assert.IsTrue(board.IsHoleOpen(frozenHole));
            Assert.AreEqual(0, frozenHoles.GetCount(frozenHole.Id));
            Assert.AreEqual(1, frozenHoleEvents);

            // 4. Đập rắn bị khóa -> mở khóa.
            Assert.IsFalse(board.CanMove(lockedGecko));
            Assert.IsTrue(board.TryHammer(new Cell(2, 0)));
            Assert.IsTrue(board.CanMove(lockedGecko));
            Assert.AreEqual(1, lockEvents);

            // 5. Đập ô trống / rắn thường -> false và không tăng Turns.
            Assert.IsFalse(board.TryHammer(new Cell(3, 3)));
            Assert.IsFalse(board.TryHammer(new Cell(4, 0)));
            Assert.AreEqual(0, board.Turns);
        }

        [Test]
        public void RemoveGecko_ConMangChiaBiXoa_OKhoaVanMo()
        {
            BoardModel board = new BoardModel(5, 5);
            Gecko lockedGecko = board.AddGecko(1, 5, new[] { new Cell(2, 0), new Cell(2, 1) });
            Gecko keyGecko = board.AddGecko(2, 5, new[] { new Cell(4, 0), new Cell(4, 1) });
            LockKeyMechanic lockKeys = new LockKeyMechanic();
            lockKeys.AddLock(lockedGecko.Id, MechanicKeys.LockGold);
            lockKeys.AddKey(keyGecko.Id, MechanicKeys.LockGold);
            lockKeys.FinalizeNeeds();
            board.AddMechanic(lockKeys);

            Assert.IsFalse(board.CanMove(lockedGecko));
            Assert.IsTrue(board.RemoveGecko(keyGecko));
            Assert.IsTrue(board.CanMove(lockedGecko));
        }

        [Test]
        public void BoosterSave_DocGhiTrongBoNhoKhongDungFileThat()
        {
            JsonFileSaveService save = new JsonFileSaveService(null);
            BoosterSave data = save.Get<BoosterSave>(BoosterSave.Key);

            Assert.AreEqual(0, data.GetCount(BoosterType.Pull));
            Assert.IsFalse(data.IsGifted(BoosterType.Pull));

            data.AddCount(BoosterType.Pull, BoosterRules.UnlockGift);
            data.MarkGifted(BoosterType.Pull);
            save.MarkDirty();

            BoosterSave same = save.Get<BoosterSave>(BoosterSave.Key);
            Assert.AreSame(data, same);
            Assert.AreEqual(2, same.GetCount(BoosterType.Pull));
            Assert.IsTrue(same.IsGifted(BoosterType.Pull));

            same.AddCount(BoosterType.Pull, -5);
            Assert.AreEqual(0, same.GetCount(BoosterType.Pull), "Số lượt không được âm");
        }

        [Test]
        public void PictureGeometry_TryWorldToCell_NguocDungCellToWorldVaTraFalseNgoaiTranh()
        {
            Rect pictureRect = new Rect(-4f, 1f, 8f, 6f);
            PictureGeometry.FitResult fit = PictureGeometry.Fit(pictureRect, width: 21, height: 14);

            Cell[] samples =
            {
                new Cell(0, 0),
                new Cell(0, 20),
                new Cell(13, 0),
                new Cell(13, 20),
                new Cell(6, 10),
                new Cell(3, 17),
            };

            for (int i = 0; i < samples.Length; i++)
            {
                Cell expected = samples[i];
                Vector3 world = PictureGeometry.CellToWorld(fit, expected.R, expected.C);
                Assert.IsTrue(
                    PictureGeometry.TryWorldToCell(fit, world, out int r, out int c),
                    $"Ô {expected} phải đổi ngược thành công");
                Assert.AreEqual(expected.R, r);
                Assert.AreEqual(expected.C, c);
            }

            // Điểm ngoài 4 mép tranh (trên, dưới, trái, phải) đều phải trả về false.
            Vector3 aboveTop = PictureGeometry.CellToWorld(fit, -1, 5);
            Vector3 belowBottom = PictureGeometry.CellToWorld(fit, 14, 5);
            Vector3 leftOutside = PictureGeometry.CellToWorld(fit, 5, -1);
            Vector3 rightOutside = PictureGeometry.CellToWorld(fit, 5, 21);

            Assert.IsFalse(PictureGeometry.TryWorldToCell(fit, aboveTop, out _, out _));
            Assert.IsFalse(PictureGeometry.TryWorldToCell(fit, belowBottom, out _, out _));
            Assert.IsFalse(PictureGeometry.TryWorldToCell(fit, leftOutside, out _, out _));
            Assert.IsFalse(PictureGeometry.TryWorldToCell(fit, rightOutside, out _, out _));
        }

        [Test]
        public void PictureModel_ForceEatPixel_AnOBiBocGiamPixelsLeftVaOLoRaAnTiepDuoc()
        {
            // B ở (1,1) bị bọc kín bởi A; hàng đáy (2,1) là A.
            PictureModel pic = BuildPicture(
                "AAA",
                "ABA",
                "AAA"
            );

            List<(Cell Cell, int Color)> eaten = new List<(Cell, int)>();
            pic.PixelEaten += (cell, color) => eaten.Add((cell, color));

            Assert.IsFalse(pic.IsExposed(1, 1));
            Assert.IsTrue(pic.ForceEatPixel(1, 1));
            Assert.AreEqual(8, pic.PixelsLeft);
            Assert.AreEqual(PictureModel.Empty, pic.ColorAt(1, 1));
            Assert.IsFalse(pic.IsOpen(1, 1), "Ô bị bọc sau khi ăn vẫn chưa thông xuống đáy");
            Assert.AreEqual(1, eaten.Count);
            Assert.AreEqual(new Cell(1, 1), eaten[0].Cell);
            Assert.AreEqual(1, eaten[0].Color);

            // Gọi lại trên ô đã trống trả về false.
            Assert.IsFalse(pic.ForceEatPixel(1, 1));
            Assert.AreEqual(8, pic.PixelsLeft);

            // Ăn ô (2,1) ở hàng đáy bằng ForceEatPixel -> thông vào túi (1,1) và làm lộ (0,1), (1,0), (1,2).
            Assert.IsTrue(pic.ForceEatPixel(2, 1));
            Assert.AreEqual(7, pic.PixelsLeft);
            Assert.IsTrue(pic.IsOpen(1, 1));
            Assert.IsTrue(pic.IsExposed(0, 1));
            Assert.IsTrue(pic.IsExposed(1, 0));
            Assert.IsTrue(pic.IsExposed(1, 2));

            // Các ô vừa lộ ra phải ăn tiếp được bằng EatPixel bình thường không lỗi.
            Assert.IsTrue(pic.EatPixel(0, 1));
            Assert.IsTrue(pic.EatPixel(1, 0));
            Assert.IsTrue(pic.EatPixel(1, 2));
            Assert.AreEqual(4, pic.PixelsLeft);
        }

        [Test]
        public void BoosterRules_SortByDistance_LanTuOGocGanTruoc()
        {
            Cell origin = new Cell(2, 2);
            List<Cell> cells = new List<Cell>
            {
                new Cell(0, 0), // distSq = 8
                new Cell(2, 3), // distSq = 1
                new Cell(4, 5), // distSq = 13
                new Cell(2, 2), // distSq = 0
                new Cell(1, 3), // distSq = 2
                new Cell(2, 0), // distSq = 4
            };

            BoosterRules.SortByDistance(cells, origin);

            Assert.AreEqual(new Cell(2, 2), cells[0]);
            Assert.AreEqual(new Cell(2, 3), cells[1]);
            Assert.AreEqual(new Cell(1, 3), cells[2]);
            Assert.AreEqual(new Cell(2, 0), cells[3]);
            Assert.AreEqual(new Cell(0, 0), cells[4]);
            Assert.AreEqual(new Cell(4, 5), cells[5]);

            for (int i = 1; i < cells.Count; i++)
            {
                Assert.LessOrEqual(
                    BoosterRules.DistanceSquared(cells[i - 1], origin),
                    BoosterRules.DistanceSquared(cells[i], origin));
            }
        }

        [Test]
        public void BoosterSave_EnsureArrays_TaoTutorialDoneKhiSaveCuThieu()
        {
            BoosterSave legacy = new BoosterSave
            {
                counts = new[] { 3 },
                gifted = new[] { true },
                tutorialDone = null,
            };

            legacy.EnsureArrays();

            Assert.IsNotNull(legacy.counts);
            Assert.AreEqual(BoosterRules.Count, legacy.counts.Length);
            Assert.AreEqual(3, legacy.counts[0]);

            Assert.IsNotNull(legacy.gifted);
            Assert.AreEqual(BoosterRules.Count, legacy.gifted.Length);
            Assert.IsTrue(legacy.gifted[0]);

            Assert.IsNotNull(legacy.tutorialDone);
            Assert.AreEqual(BoosterRules.Count, legacy.tutorialDone.Length);
            for (int i = 0; i < BoosterRules.Count; i++)
            {
                Assert.IsFalse(legacy.tutorialDone[i]);
            }

            legacy.MarkTutorialDone(BoosterType.Pull);
            Assert.IsTrue(legacy.IsTutorialDone(BoosterType.Pull));
            legacy.ResetTutorials();
            Assert.IsFalse(legacy.IsTutorialDone(BoosterType.Pull));
        }

        [Test]
        public void BoosterTutorial_TryPickNextBooster_DungThuTuVaBoQuaMan1Den2ChoChuiLo()
        {
            BoosterSave save = new BoosterSave();
            save.EnsureArrays();

            // Màn 1–2 (index 0, 1): không chạy tutorial Chui lỗ.
            Assert.IsFalse(BoosterTutorial.TryPickNextBooster(save, 0, isPlayTest: false, out _));
            Assert.IsFalse(BoosterTutorial.TryPickNextBooster(save, 1, isPlayTest: false, out _));

            // Play-test không chạy.
            Assert.IsFalse(BoosterTutorial.TryPickNextBooster(save, 2, isPlayTest: true, out _));

            // Màn 3 (index 2): chạy Chui lỗ.
            Assert.IsTrue(BoosterTutorial.TryPickNextBooster(save, 2, isPlayTest: false, out BoosterType first));
            Assert.AreEqual(BoosterType.Pull, first);

            // Ở màn 9 khi cả 3 chưa xong: vẫn ưu tiên booster mở sớm nhất (Pull).
            Assert.IsTrue(BoosterTutorial.TryPickNextBooster(save, 8, isPlayTest: false, out BoosterType earliest));
            Assert.AreEqual(BoosterType.Pull, earliest);

            save.MarkTutorialDone(BoosterType.Pull);
            Assert.IsFalse(BoosterTutorial.TryPickNextBooster(save, 5, isPlayTest: false, out _));

            // Màn 7 (index 6): Xóa màu.
            Assert.IsTrue(BoosterTutorial.TryPickNextBooster(save, 6, isPlayTest: false, out BoosterType second));
            Assert.AreEqual(BoosterType.ClearColor, second);

            save.MarkTutorialDone(BoosterType.ClearColor);

            // Màn 9 (index 8): Búa.
            Assert.IsTrue(BoosterTutorial.TryPickNextBooster(save, 8, isPlayTest: false, out BoosterType third));
            Assert.AreEqual(BoosterType.Hammer, third);

            save.MarkTutorialDone(BoosterType.Hammer);
            Assert.IsFalse(BoosterTutorial.TryPickNextBooster(save, 8, isPlayTest: false, out _));
        }
    }
}
