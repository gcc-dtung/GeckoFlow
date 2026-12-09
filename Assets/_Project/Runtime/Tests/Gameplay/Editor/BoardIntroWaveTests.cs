using NUnit.Framework;

namespace SnackyGo.Features.Gameplay.Tests
{
    /// <summary>EditMode: độ trễ sóng intro vào màn (<see cref="BoardView.WaveDelay"/>) lan đều từ tâm lưới (tranh và bảng rắn).</summary>
    public class BoardIntroWaveTests
    {
        private const float Step = 0.05f;

        [Test]
        public void OddGrid_CenterFirst_SymmetricAndCornerLast()
        {
            float center = BoardView.WaveDelay(new Cell(2, 2), 5, 5, Step);
            float top = BoardView.WaveDelay(new Cell(0, 2), 5, 5, Step);
            float bottom = BoardView.WaveDelay(new Cell(4, 2), 5, 5, Step);
            float corner = BoardView.WaveDelay(new Cell(0, 0), 5, 5, Step);

            Assert.AreEqual(0f, center, 1e-5f);
            Assert.AreEqual(top, bottom, 1e-5f);
            Assert.AreEqual(2f * Step, top, 1e-5f);
            Assert.Greater(corner, top);
        }

        [Test]
        public void EvenGrid_FourCenterCellsStartTogether()
        {
            float a = BoardView.WaveDelay(new Cell(1, 1), 4, 4, Step);
            Assert.AreEqual(a, BoardView.WaveDelay(new Cell(2, 2), 4, 4, Step), 1e-5f);
            Assert.AreEqual(a, BoardView.WaveDelay(new Cell(1, 2), 4, 4, Step), 1e-5f);
        }

        [Test]
        public void CornerIsLatest_OnWideGrid()
        {
            float corner = BoardView.WaveDelay(new Cell(0, 0), 20, 30, Step);
            Assert.AreEqual(corner, BoardView.WaveDelay(new Cell(19, 29), 20, 30, Step), 1e-5f);
            Assert.Greater(corner, BoardView.WaveDelay(new Cell(0, 15), 20, 30, Step));
        }
    }
}
