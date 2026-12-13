using NUnit.Framework;

namespace SnackyGo.Features.Gameplay.Tests
{
    public class HoleQueuePreviewTests
    {
        [Test]
        public void NextColor_ReturnsSecondColor_WhenQueueHasTwoOrMore()
        {
            BoardModel board = new BoardModel(3, 3);
            Hole hole = board.AddHole(new Cell(0, 0), new[] { 1, 2, 3 }, HoleKind.Normal);
            Assert.AreEqual(2, HoleQueuePreview.NextColor(hole));
        }

        [Test]
        public void NextColor_ReturnsMinusOne_WhenNoNextColor()
        {
            BoardModel board = new BoardModel(3, 3);
            Assert.AreEqual(-1, HoleQueuePreview.NextColor(null));
            Assert.AreEqual(-1, HoleQueuePreview.NextColor(board.AddHole(new Cell(0, 0), 1)));
        }
    }
}
