using System.Collections.Generic;
using NUnit.Framework;

namespace SnackyGo.Features.Gameplay.Tests
{
    /// <summary>
    /// EditMode: kiểm thử tìm đường vào lỗ bằng BFS và phát lại nước đi (<see cref="MoveFinder"/>).
    /// Chạy: Window → General → Test Runner → EditMode (lọc assembly SnackyGo.Tests).
    /// </summary>
    public class MoveFinderTests
    {
        [Test]
        public void FindExits_TimDuongVongQuaTuongVaoLoDungMau()
        {
            // Bảng 4x4: tường ngang ở (1,1), (1,2) chắn đường thẳng từ đầu (2,1) lên lỗ (0,1).
            // Đường ngắn nhất cho đầu đi vòng bên trái: (2,0) -> (1,0) -> (0,0) -> (0,1) (4 bước).
            BoardModel board = new BoardModel(4, 4);
            board.SetWall(new Cell(1, 1), true);
            board.SetWall(new Cell(1, 2), true);

            Gecko gecko = board.AddGecko(2, 12, new[] { new Cell(2, 1), new Cell(2, 2) });
            Hole hole = board.AddHole(new Cell(0, 1), 2);

            List<ExitMove> exits = new List<ExitMove>();
            int count = MoveFinder.FindExits(board, exits, false);

            Assert.AreEqual(1, count);
            Assert.AreEqual(1, exits.Count);

            ExitMove move = exits[0];
            Assert.AreEqual(gecko.Id, move.GeckoId);
            Assert.AreEqual(GeckoEnd.Head, move.End);
            Assert.AreEqual(hole.Id, move.HoleId);
            Assert.AreEqual(2, move.Color);
            Assert.AreEqual(12, move.Value);
            Assert.AreEqual(4, move.Path.Count);
            Assert.AreEqual(hole.Cell, move.Path[move.Path.Count - 1].Target);
            Assert.IsTrue(MoveFinder.HasAnyExit(board));
        }

        [Test]
        public void FindExits_BiChanHoanToanHoacKhongCoLoCungMau_KhongTimThayDuongRa()
        {
            // Tắc kè bị tường vây kín không thể tới lỗ cùng màu ở phía bên kia tường.
            BoardModel walled = new BoardModel(3, 4);
            walled.SetWall(new Cell(0, 2), true);
            walled.SetWall(new Cell(1, 2), true);
            walled.SetWall(new Cell(2, 2), true);
            walled.AddGecko(0, 8, new[] { new Cell(1, 0), new Cell(1, 1) });
            walled.AddHole(new Cell(1, 3), 0);

            List<ExitMove> exits = new List<ExitMove>();
            Assert.AreEqual(0, MoveFinder.FindExits(walled, exits, true));
            Assert.AreEqual(0, exits.Count);
            Assert.IsFalse(MoveFinder.HasAnyExit(walled));

            // Lỗ ở ngay cạnh nhưng khác màu -> cũng không có nước đi ra.
            BoardModel wrongColor = new BoardModel(3, 3);
            wrongColor.AddGecko(0, 5, new[] { new Cell(1, 1), new Cell(1, 2) });
            wrongColor.AddHole(new Cell(1, 0), 1);

            Assert.AreEqual(0, MoveFinder.FindExits(wrongColor, exits, true));
            Assert.IsFalse(MoveFinder.HasAnyExit(wrongColor));
        }

        [Test]
        public void Apply_PhatLaiDuongDi_TacKeVaoLoVaTraVeFalseKhiDuongBiChan()
        {
            BoardModel board = new BoardModel(4, 4);
            board.SetWall(new Cell(1, 1), true);
            board.SetWall(new Cell(1, 2), true);

            Gecko gecko = board.AddGecko(0, 14, new[] { new Cell(2, 1), new Cell(2, 2) });
            Hole hole = board.AddHole(new Cell(0, 1), 0);

            List<ExitMove> exits = new List<ExitMove>();
            Assert.AreEqual(1, MoveFinder.FindExits(board, exits, false));
            ExitMove move = exits[0];

            // Bản sao bị đặt thêm tường trên đường đi -> Apply trả về false.
            BoardModel blockedCopy = board.Clone();
            blockedCopy.SetWall(move.Path[0].Target, true);
            Assert.IsFalse(MoveFinder.Apply(blockedCopy, move));
            Assert.IsFalse(blockedCopy.Geckos[0].IsGone);
            Assert.AreEqual(0, blockedCopy.Turns);

            // Trên bảng hợp lệ -> Apply phát lại thành công, tắc kè và lỗ rời bảng.
            Assert.IsTrue(MoveFinder.Apply(board, move));
            Assert.IsTrue(gecko.IsGone);
            Assert.IsTrue(hole.IsGone);
            Assert.AreEqual(1, board.Turns);
        }

        [Test]
        public void IgnoreTraySpace_KhayDay_FalseTraVe0_TrueVanTimThayVaHasAnyExitTrue()
        {
            BoardModel board = new BoardModel(3, 4);
            Gecko gecko = board.AddGecko(1, 10, new[] { new Cell(1, 1), new Cell(1, 2) });
            board.AddHole(new Cell(1, 0), 1);
            board.HasTraySpace = () => false;

            List<ExitMove> exits = new List<ExitMove>();
            Assert.AreEqual(0, MoveFinder.FindExits(board, exits, false));
            Assert.AreEqual(0, exits.Count);

            Assert.AreEqual(1, MoveFinder.FindExits(board, exits, true));
            Assert.AreEqual(1, exits.Count);
            Assert.IsTrue(MoveFinder.HasAnyExit(board));

            // Apply vẫn tôn trọng trạng thái khay thực tế của BoardModel.
            Assert.IsFalse(MoveFinder.Apply(board, exits[0]));
            Assert.IsFalse(gecko.IsGone);

            board.HasTraySpace = () => true;
            Assert.IsTrue(MoveFinder.Apply(board, exits[0]));
            Assert.IsTrue(gecko.IsGone);
        }

        [Test]
        public void FindExits_NhieuBuocBangDuoi_TimDuocDuongVaApplyThanhCong()
        {
            // Tắc kè 2 đoạn: đầu màu 0 (value 5, len 2), đuôi màu 1 (value 9, len 2).
            // Chỉ có lỗ màu 1 ở (2,3), cách đuôi (0,3) đúng 2 bước kéo đuôi xuống: (1,3) -> (2,3).
            BoardModel board = new BoardModel(3, 4);
            Gecko gecko = board.AddGecko(
                new[] { new Cell(0, 0), new Cell(0, 1), new Cell(0, 2), new Cell(0, 3) },
                new[]
                {
                    new GeckoSegment(0, 5, 2),
                    new GeckoSegment(1, 9, 2),
                });
            Hole tailHole = board.AddHole(new Cell(2, 3), 1);

            List<ExitMove> exits = new List<ExitMove>();
            int count = MoveFinder.FindExits(board, exits, false);

            Assert.AreEqual(1, count);
            ExitMove move = exits[0];
            Assert.AreEqual(gecko.Id, move.GeckoId);
            Assert.AreEqual(GeckoEnd.Tail, move.End);
            Assert.AreEqual(tailHole.Id, move.HoleId);
            Assert.AreEqual(1, move.Color);
            Assert.AreEqual(9, move.Value);
            Assert.AreEqual(2, move.Path.Count);
            Assert.AreEqual(GeckoEnd.Tail, move.Path[0].End);
            Assert.AreEqual(new Cell(1, 3), move.Path[0].Target);
            Assert.AreEqual(GeckoEnd.Tail, move.Path[1].End);
            Assert.AreEqual(new Cell(2, 3), move.Path[1].Target);

            // Phát lại nước đi: đoạn đuôi rời bảng, đoạn đầu màu 0 trượt theo và còn lại trên bảng.
            Assert.IsTrue(MoveFinder.Apply(board, move));
            Assert.IsFalse(gecko.IsGone);
            Assert.IsTrue(tailHole.IsGone);
            Assert.AreEqual(1, gecko.Segments.Count);
            Assert.AreEqual(0, gecko.HeadColor);
            Assert.AreEqual(1, board.Turns);
        }
    }
}
