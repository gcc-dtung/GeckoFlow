using NUnit.Framework;

namespace SnackyGo.Features.Gameplay.Tests
{
    /// <summary>EditMode: tìm đường cho đầu đang kéo tới ô ngón tay chỉ (<see cref="DragPathfinder"/>).</summary>
    public class DragPathfinderTests
    {
        [Test]
        public void TryFirstStep_VatCanThang_VongQuaDuongNganNhat()
        {
            // Đầu (2,0) đi lên, tường ở (2,1) chặn đường thẳng sang (2,2): phải vòng qua hàng 1.
            BoardModel board = new BoardModel(5, 5);
            board.SetWall(new Cell(2, 1), true);
            Gecko g = board.AddGecko(0, 10, new[] { new Cell(2, 0), new Cell(3, 0), new Cell(4, 0) });

            var finder = new DragPathfinder();
            Assert.IsTrue(finder.TryFirstStep(board, g, GeckoEnd.Head, new Cell(2, 2), 24, out Cell next));
            Assert.AreEqual(new Cell(1, 0), next);
        }

        [Test]
        public void TryFirstStep_DichLaThanMinh_HoacKhongToiDuoc_TraVeFalse()
        {
            BoardModel board = new BoardModel(4, 4);
            Gecko g = board.AddGecko(0, 10, new[] { new Cell(0, 0), new Cell(1, 0), new Cell(2, 0) });
            var finder = new DragPathfinder();

            Assert.IsFalse(finder.TryFirstStep(board, g, GeckoEnd.Head, new Cell(1, 0), 24, out _));

            // (3,3) bị tường bao kín.
            board.SetWall(new Cell(2, 3), true);
            board.SetWall(new Cell(3, 2), true);
            Assert.IsFalse(finder.TryFirstStep(board, g, GeckoEnd.Head, new Cell(3, 3), 24, out _));
        }

        [Test]
        public void TryFirstStep_TacKeKhacChan_KhongDiXuyen()
        {
            BoardModel board = new BoardModel(3, 4);
            Gecko g = board.AddGecko(0, 10, new[] { new Cell(1, 0), new Cell(2, 0) });
            board.AddGecko(1, 5, new[] { new Cell(0, 1), new Cell(1, 1), new Cell(2, 1) });

            var finder = new DragPathfinder();
            Assert.IsFalse(finder.TryFirstStep(board, g, GeckoEnd.Head, new Cell(1, 3), 24, out _));
        }

        [Test]
        public void TryFirstStep_KhongBuocVaoODuoiNgayBuocDau_KhopLuatSelf()
        {
            // Thân chữ U: đầu (0,0), thân (1,0),(1,1), đuôi (0,1). Model chặn bước vào ô đuôi ngay bước 1 (StepBlock.Self)
            // và (1,0) là cổ → không có bước đầu tiên hợp lệ.
            BoardModel board = new BoardModel(3, 3);
            Gecko g = board.AddGecko(0, 10, new[] { new Cell(0, 0), new Cell(1, 0), new Cell(1, 1), new Cell(0, 1) });

            var finder = new DragPathfinder();
            Assert.IsFalse(finder.TryFirstStep(board, g, GeckoEnd.Head, new Cell(0, 2), 24, out _));
            Assert.IsFalse(board.CheckStep(g, GeckoEnd.Head, new Cell(0, 1)).Ok);
        }

        [Test]
        public void TryFirstStep_DuongCheo_DiBacThangBamDuongThang()
        {
            // Bảng trống, đầu (4,0), đích chéo (1,3): lần lượt bước theo đường ngắm phải ra bậc thang (xen kẽ 2 trục), không chữ L.
            BoardModel board = new BoardModel(5, 5);
            Gecko g = board.AddGecko(0, 10, new[] { new Cell(4, 0) });
            var finder = new DragPathfinder();
            Cell target = new Cell(1, 3);

            bool lastWasRow = false;
            for (int i = 0; i < 6; i++)
            {
                Cell head = g.EndCell(GeckoEnd.Head);
                Assert.IsTrue(finder.TryFirstStep(board, g, GeckoEnd.Head, target, 24, target.R, target.C, out Cell next));
                bool isRow = next.R != head.R;
                if (i > 0)
                {
                    Assert.AreNotEqual(lastWasRow, isRow, $"Bước {i} đi cùng trục bước trước (chữ L)");
                }

                lastWasRow = isRow;
                Assert.IsTrue(board.TryStep(g, GeckoEnd.Head, next).Ok);
            }

            Assert.AreEqual(target, g.EndCell(GeckoEnd.Head));
        }

        [Test]
        public void TryFirstStep_ODuoiCuDiVaoDuocSauKhiRut()
        {
            // Thân thẳng (0,1)(0,2)(0,3) đầu ở (0,1); đích (0,3) là ô đuôi hiện tại nhưng là thân → false.
            // Đích (1,3): đường (1,1)→(1,2)→(1,3) không cần ô thân; bước đầu là (1,1).
            BoardModel board = new BoardModel(2, 4);
            Gecko g = board.AddGecko(0, 10, new[] { new Cell(0, 1), new Cell(0, 2), new Cell(0, 3) });

            var finder = new DragPathfinder();
            Assert.IsTrue(finder.TryFirstStep(board, g, GeckoEnd.Head, new Cell(1, 3), 24, out Cell next));
            Assert.AreEqual(new Cell(1, 1), next);
        }
    }
}
