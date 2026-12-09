using System.Collections.Generic;
using NUnit.Framework;

namespace SnackyGo.Features.Gameplay.Tests
{
    public class BoardWidenTests
    {
        private static LevelData MakeLevel(int cols)
        {
            var level = new LevelData { board = new BoardData { rows = 5, cols = cols } };
            level.board.walls.Add(new CellData { r = 0, c = 0 });
            level.board.holes.Add(new HoleData { r = 1, c = cols - 1 });
            level.board.geckos.Add(new GeckoData { cells = new List<CellData> { new CellData { r = 2, c = 1 }, new CellData { r = 2, c = 2 } } });
            return level;
        }

        [Test]
        public void TryWiden_DoiMoiThuSangPhai_TangSoCot()
        {
            LevelData level = MakeLevel(7);
            Assert.IsTrue(BoardWiden.TryWiden(level, 2, out _));
            Assert.AreEqual(11, level.board.cols);
            Assert.AreEqual(2, level.board.walls[0].c);
            Assert.AreEqual(8, level.board.holes[0].c);
            Assert.AreEqual(3, level.board.geckos[0].cells[0].c);
            Assert.AreEqual(4, level.board.geckos[0].cells[1].c);
        }

        [Test]
        public void TryWiden_VuotMaxCot_ThatBaiKhongDoi()
        {
            LevelData level = MakeLevel(9);
            Assert.IsFalse(BoardWiden.TryWiden(level, 2, out string error));
            Assert.IsNotEmpty(error);
            Assert.AreEqual(9, level.board.cols);
            Assert.AreEqual(0, level.board.walls[0].c);
        }

        [Test]
        public void SuggestColumnsPerSide_KhongVuotMaxVaKhongLamOBeDi()
        {
            var picture = new PictureData { width = 40, height = 26 };
            LevelData level = MakeLevel(7);
            int k = BoardWiden.SuggestColumnsPerSide(level, picture);
            Assert.LessOrEqual(7 + 2 * k, LevelEditOps.MaxBoardCols);
            Assert.GreaterOrEqual(BoardWiden.CellSize(picture, 5, 7 + 2 * k), BoardWiden.CellSize(picture, 5, 7) * BoardWiden.MaxCellShrink);
        }
    }
}
