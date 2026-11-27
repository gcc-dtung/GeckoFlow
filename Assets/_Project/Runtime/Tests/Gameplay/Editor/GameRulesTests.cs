using NUnit.Framework;

namespace GeckoGo.Features.Gameplay.Tests
{
    /// <summary>
    /// EditMode: kiểm thử luật đánh giá thắng / thua (<see cref="GameRules"/>).
    /// Chạy: Window → General → Test Runner → EditMode (lọc assembly GeckoGo.Tests).
    /// </summary>
    public class GameRulesTests
    {
        private static PictureModel BuildPicture(params string[] rows)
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

        private static BoardModel BuildBoardWithExit()
        {
            BoardModel board = new BoardModel(3, 3);
            board.AddGecko(0, 5, new[] { new Cell(1, 1), new Cell(1, 2) });
            board.AddHole(new Cell(1, 0), 0);
            return board;
        }

        private static BoardModel BuildBlockedBoard()
        {
            BoardModel board = new BoardModel(3, 4);
            board.SetWall(new Cell(0, 2), true);
            board.SetWall(new Cell(1, 2), true);
            board.SetWall(new Cell(2, 2), true);
            board.AddGecko(0, 5, new[] { new Cell(1, 0), new Cell(1, 1) });
            board.AddHole(new Cell(1, 3), 0);
            return board;
        }

        [Test]
        public void Evaluate_TranhSachVaKhayTrong_TraVeWon()
        {
            BoardModel board = new BoardModel(3, 3);
            PictureModel picture = BuildPicture("..", "..");
            TrayModel tray = new TrayModel();

            Assert.AreEqual(GameOutcome.Won, GameRules.Evaluate(board, picture, tray, false));
        }

        [Test]
        public void Evaluate_KhayDay5OKhongCoMauLo_TraVeTrayFull()
        {
            // Hàng đáy toàn màu A (0); cả 5 ô khay chứa màu B (1) và C (2) đều không lộ.
            BoardModel board = BuildBoardWithExit();
            PictureModel picture = BuildPicture(
                "BBB",
                "AAA"
            );
            TrayModel tray = new TrayModel();
            Assert.IsTrue(tray.TryPush(1, 3, 1, out _));
            Assert.IsTrue(tray.TryPush(1, 3, 2, out _));
            Assert.IsTrue(tray.TryPush(2, 3, 3, out _));
            Assert.IsTrue(tray.TryPush(2, 3, 4, out _));
            Assert.IsTrue(tray.TryPush(1, 3, 5, out _));

            Assert.IsTrue(tray.IsFull);
            Assert.AreEqual(GameOutcome.TrayFull, GameRules.Evaluate(board, picture, tray, false));
        }

        [Test]
        public void Evaluate_KhayTrongVaBangBiKet_TraVeNoMoves()
        {
            BoardModel board = BuildBlockedBoard();
            PictureModel picture = BuildPicture("AA", "AA");
            TrayModel tray = new TrayModel();

            Assert.IsTrue(tray.IsEmpty);
            Assert.AreEqual(GameOutcome.NoMoves, GameRules.Evaluate(board, picture, tray, false));
        }

        [Test]
        public void Evaluate_KhayConChoNhungKhongAnDuocVaBangBiKet_TraVeNoMoves()
        {
            // GDD 2.2: báo NoMoves cả khi khay chưa trống, miễn không con nào trên khay ăn được.
            BoardModel board = BuildBlockedBoard();
            PictureModel picture = BuildPicture(
                "BBB",
                "AAA"
            );
            TrayModel tray = new TrayModel();
            Assert.IsTrue(tray.TryPush(1, 3, 10, out _)); // Màu B đang bị bọc bởi hàng A.

            Assert.IsFalse(tray.IsEmpty);
            Assert.IsFalse(tray.IsFull);
            Assert.AreEqual(GameOutcome.NoMoves, GameRules.Evaluate(board, picture, tray, false));
        }

        [Test]
        public void Evaluate_MoPhongDangBan_LuonTraVeNone()
        {
            // Trường hợp đủ điều kiện Won nhưng simBusy = true -> None.
            BoardModel emptyBoard = new BoardModel(3, 3);
            PictureModel clearPic = BuildPicture("..", "..");
            TrayModel emptyTray = new TrayModel();
            Assert.AreEqual(GameOutcome.None, GameRules.Evaluate(emptyBoard, clearPic, emptyTray, true));

            // Trường hợp đủ điều kiện TrayFull nhưng simBusy = true -> None.
            BoardModel blockedBoard = BuildBlockedBoard();
            PictureModel blockedPic = BuildPicture("BB", "AA");
            TrayModel fullTray = new TrayModel();
            for (int i = 0; i < TrayModel.DefaultUnlocked; i++)
            {
                Assert.IsTrue(fullTray.TryPush(1, 2, i, out _));
            }

            Assert.AreEqual(GameOutcome.None, GameRules.Evaluate(blockedBoard, blockedPic, fullTray, true));

            // Trường hợp đủ điều kiện NoMoves nhưng simBusy = true -> None.
            Assert.AreEqual(GameOutcome.None, GameRules.Evaluate(blockedBoard, blockedPic, emptyTray, true));
        }

        [Test]
        public void Evaluate_KhayCoConConAnDuoc_TraVeNoneKeCaKhiKhayDayVaBangKet()
        {
            BoardModel blockedBoard = BuildBlockedBoard();
            PictureModel picture = BuildPicture(
                "BBB",
                "ABA"
            );
            TrayModel tray = new TrayModel();
            Assert.IsTrue(tray.TryPush(2, 3, 1, out _));
            Assert.IsTrue(tray.TryPush(2, 3, 2, out _));
            Assert.IsTrue(tray.TryPush(1, 3, 3, out _)); // Màu B (1) đang lộ ở (1,1).
            Assert.IsTrue(tray.TryPush(2, 3, 4, out _));
            Assert.IsTrue(tray.TryPush(2, 3, 5, out _));

            Assert.IsTrue(tray.IsFull);
            Assert.AreEqual(GameOutcome.None, GameRules.Evaluate(blockedBoard, picture, tray, false));
        }

        [Test]
        public void Evaluate_ConChoKhayVaConDuongRa_TraVeNone()
        {
            BoardModel board = BuildBoardWithExit();
            PictureModel picture = BuildPicture("AA", "AA");
            TrayModel tray = new TrayModel();

            Assert.AreEqual(GameOutcome.None, GameRules.Evaluate(board, picture, tray, false));
        }
    }
}
