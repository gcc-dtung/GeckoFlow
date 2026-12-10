using NUnit.Framework;
using UnityEngine;

namespace SnackyGo.Features.Gameplay.Tests
{
    /// <summary>
    /// Kiểm thử đơn vị cho <see cref="BoardGeometry"/>: căn khung 9×9 / 3×7, chặn trần kích thước ô,
    /// căn giữa trong vùng bảng và chuyển đổi khứ hồi <c>CellToWorld</c> ↔ <c>TryWorldToCell</c>.
    /// </summary>
    public class BoardViewMathTests
    {
        private const float Epsilon = 1e-4f;

        [Test]
        public void Compute_Bang9x9TrongVungChuan_VuaChuaLeVaBamMepTren()
        {
            float designAspect = LayoutMath.DesignWidth / LayoutMath.DesignHeight;
            Rect boardRect = LayoutMath.Compute(designAspect).Board;

            BoardGeometry.Metrics metrics = BoardGeometry.Compute(boardRect, 9, 9);

            // Vùng bảng chuẩn rộng hơn cao (24–516 × 594–890 px) nên 9×9 bị giới hạn theo chiều nào nhỏ hơn.
            float expectedCellSize = Mathf.Min(
                (boardRect.width - (BoardGeometry.DefaultMargin * 2f)) / 9f,
                (boardRect.height - (BoardGeometry.DefaultMargin * 2f)) / 9f);
            Assert.AreEqual(expectedCellSize, metrics.CellSize, Epsilon);
            Assert.LessOrEqual(metrics.CellSize, BoardGeometry.MaxCellSize + Epsilon);
            Assert.AreEqual(boardRect.center.x, metrics.GridRect.center.x, Epsilon);
            Assert.AreEqual(boardRect.yMax - BoardGeometry.DefaultMargin, metrics.GridRect.yMax, Epsilon);
            AssertFitsInsideWithMargin(metrics.GridRect, boardRect, BoardGeometry.DefaultMargin);
        }

        [Test]
        public void Compute_Bang9x9TrongVungNho_CoCellSizeChuaLeVaBamMepTren()
        {
            Rect smallRect = new Rect(-4f, -6f, 8f, 8f);

            BoardGeometry.Metrics metrics = BoardGeometry.Compute(smallRect, 9, 9);

            float expectedCellSize = (8f - (BoardGeometry.DefaultMargin * 2f)) / 9f;
            Assert.AreEqual(expectedCellSize, metrics.CellSize, Epsilon);
            Assert.Less(metrics.CellSize, 1f);
            Assert.AreEqual(smallRect.center.x, metrics.GridRect.center.x, Epsilon);
            Assert.AreEqual(smallRect.yMax - BoardGeometry.DefaultMargin, metrics.GridRect.yMax, Epsilon);
            AssertFitsInsideWithMargin(metrics.GridRect, smallRect, BoardGeometry.DefaultMargin);
        }

        [Test]
        public void Compute_Bang3x7TrongVungRongVaVungHep_FitDungChanTranMaxCellSizeVaBamMepTren()
        {
            // Trường hợp 1: vùng đủ rộng -> chặn trần ở MaxCellSize (2.2) và căn giữa.
            Rect largeRect = new Rect(-9f, -5f, 18f, 10f);
            BoardGeometry.Metrics largeMetrics = BoardGeometry.Compute(largeRect, 3, 7);

            Assert.AreEqual(BoardGeometry.MaxCellSize, largeMetrics.CellSize, Epsilon);
            Assert.AreEqual(7f * BoardGeometry.MaxCellSize, largeMetrics.GridRect.width, Epsilon);
            Assert.AreEqual(3f * BoardGeometry.MaxCellSize, largeMetrics.GridRect.height, Epsilon);
            Assert.AreEqual(largeRect.center.x, largeMetrics.GridRect.center.x, Epsilon);
            Assert.AreEqual(largeRect.yMax - BoardGeometry.DefaultMargin, largeMetrics.GridRect.yMax, Epsilon);
            AssertFitsInsideWithMargin(largeMetrics.GridRect, largeRect, BoardGeometry.DefaultMargin);

            // Trường hợp 2: vùng hẹp theo bề ngang -> co theo 7 cột và chừa lề mặc định (0.45) mỗi bên.
            Rect narrowRect = new Rect(-3f, -4f, 6f, 8f);
            BoardGeometry.Metrics narrowMetrics = BoardGeometry.Compute(narrowRect, 3, 7);

            float expectedCellSize = (6f - (BoardGeometry.DefaultMargin * 2f)) / 7f;
            Assert.AreEqual(expectedCellSize, narrowMetrics.CellSize, Epsilon);
            Assert.AreEqual(narrowRect.center.x, narrowMetrics.GridRect.center.x, Epsilon);
            Assert.AreEqual(narrowRect.yMax - BoardGeometry.DefaultMargin, narrowMetrics.GridRect.yMax, Epsilon);
            AssertFitsInsideWithMargin(narrowMetrics.GridRect, narrowRect, BoardGeometry.DefaultMargin);
        }

        [Test]
        public void CellToWorldVaTryWorldToCell_KhuHoiMoiO_ChinhXac()
        {
            Rect boardRect = new Rect(-5f, -8f, 10f, 9f);
            AssertRoundTrip(BoardGeometry.Compute(boardRect, 9, 9));
            AssertRoundTrip(BoardGeometry.Compute(boardRect, 3, 7));
        }

        [Test]
        public void TryWorldToCell_DiemNgoaiBang_TraVeFalse()
        {
            Rect boardRect = new Rect(-5f, -5f, 10f, 10f);
            BoardGeometry.Metrics metrics = BoardGeometry.Compute(boardRect, 3, 7);
            Rect grid = metrics.GridRect;

            Assert.IsFalse(BoardGeometry.TryWorldToCell(metrics, new Vector3(grid.xMin - 0.01f, 0f, grid.center.y), out _));
            Assert.IsFalse(BoardGeometry.TryWorldToCell(metrics, new Vector3(grid.xMax + 0.01f, 0f, grid.center.y), out _));
            Assert.IsFalse(BoardGeometry.TryWorldToCell(metrics, new Vector3(grid.center.x, 0f, grid.yMax + 0.01f), out _));
            Assert.IsFalse(BoardGeometry.TryWorldToCell(metrics, new Vector3(grid.center.x, 0f, grid.yMin - 0.01f), out _));
            Assert.IsFalse(BoardGeometry.TryWorldToCell(metrics, new Vector3(100f, 0f, -100f), out _));
        }

        [Test]
        public void TryWorldToClampedCell_DiemNgoaiBang_EpVeOGocGanNhat()
        {
            Rect boardRect = new Rect(-5f, -5f, 10f, 10f);
            BoardGeometry.Metrics metrics = BoardGeometry.Compute(boardRect, 4, 6);

            Assert.IsTrue(BoardGeometry.TryWorldToClampedCell(metrics, new Vector3(-50f, 0f, 50f), out Cell topLeft));
            Assert.AreEqual(new Cell(0, 0), topLeft);

            Assert.IsTrue(BoardGeometry.TryWorldToClampedCell(metrics, new Vector3(50f, 0f, -50f), out Cell bottomRight));
            Assert.AreEqual(new Cell(3, 5), bottomRight);
        }

        private static void AssertRoundTrip(BoardGeometry.Metrics metrics)
        {
            const float TestY = 0.25f;

            for (int r = 0; r < metrics.Rows; r++)
            {
                for (int c = 0; c < metrics.Cols; c++)
                {
                    Cell original = new Cell(r, c);
                    Vector3 world = BoardGeometry.CellToWorld(metrics, original, TestY);

                    Assert.AreEqual(TestY, world.y, Epsilon);
                    Assert.IsTrue(BoardGeometry.TryWorldToCell(metrics, world, out Cell decoded));
                    Assert.AreEqual(original, decoded);
                }
            }

            // Hàng 0 nằm phía trên (+Z) so với hàng cuối; cột 0 nằm bên trái (-X) so với cột cuối.
            Vector3 topLeft = BoardGeometry.CellToWorld(metrics, new Cell(0, 0));
            Vector3 bottomRight = BoardGeometry.CellToWorld(metrics, new Cell(metrics.Rows - 1, metrics.Cols - 1));
            Assert.Greater(topLeft.z, bottomRight.z);
            Assert.Less(topLeft.x, bottomRight.x);
        }

        private static void AssertFitsInsideWithMargin(Rect gridRect, Rect boardRect, float margin)
        {
            Assert.GreaterOrEqual(gridRect.xMin, boardRect.xMin + margin - Epsilon, "Vượt lề trái");
            Assert.LessOrEqual(gridRect.xMax, boardRect.xMax - margin + Epsilon, "Vượt lề phải");
            Assert.GreaterOrEqual(gridRect.yMin, boardRect.yMin + margin - Epsilon, "Vượt lề dưới");
            Assert.LessOrEqual(gridRect.yMax, boardRect.yMax - margin + Epsilon, "Vượt lề trên");
        }
    }
}
