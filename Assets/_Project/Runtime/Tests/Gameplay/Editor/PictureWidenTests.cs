using System.Collections.Generic;
using NUnit.Framework;

namespace SnackyGo.Features.Gameplay.Tests
{
    /// <summary>Kiểm thử <see cref="PictureWiden"/>: nới tranh 2 bên bằng pixel thật, tổng màu tắc kè vẫn khớp.</summary>
    public class PictureWidenTests
    {
        private static PictureData MakePicture()
        {
            var picture = new PictureData { id = "p", width = 2, height = 2 };
            picture.palette.Add(new PaletteEntry { key = "A", color = "#ff0000" });
            picture.palette.Add(new PaletteEntry { key = "B", color = "#00ff00" });
            picture.rows = new List<string> { "AB", ".B" };
            return picture;
        }

        private static LevelData MakeLevel()
        {
            var level = new LevelData { board = new BoardData() };
            var g1 = new GeckoData();
            g1.segs.Add(new SegmentData { color = "A", value = 1 });
            var g2 = new GeckoData();
            g2.segs.Add(new SegmentData { color = "A", value = 0 });
            g2.segs.Add(new SegmentData { color = "B", value = 3 });
            level.board.geckos.Add(g1);
            level.board.geckos.Add(g2);
            return level;
        }

        [Test]
        public void TryWiden_ThemCotHaiBen_ChiaPixelChoTacKeCungMau()
        {
            PictureData picture = MakePicture();
            LevelData level = MakeLevel();

            Assert.IsTrue(PictureWiden.TryWiden(picture, level, 2, 'A', out string error), error);

            Assert.AreEqual(6, picture.width);
            CollectionAssert.AreEqual(new[] { "AAABAA", "AA.BAA" }, picture.rows);
            // Thêm 2 × 2 × 2 = 8 pixel A, chia đều 2 đoạn A.
            Assert.AreEqual(5, level.board.geckos[0].segs[0].value);
            Assert.AreEqual(4, level.board.geckos[1].segs[0].value);
            Assert.AreEqual(3, level.board.geckos[1].segs[1].value);
        }

        [Test]
        public void TryWiden_SoiGuong_KeoDaiCotMepVaChiaTheoTungMau()
        {
            PictureData picture = MakePicture();
            LevelData level = MakeLevel();

            Assert.IsTrue(PictureWiden.TryWiden(picture, level, 1, PictureWiden.MirrorFill, out string error), error);

            CollectionAssert.AreEqual(new[] { "AABB", "..BB" }, picture.rows);
            Assert.AreEqual(2, level.board.geckos[0].segs[0].value); // +1 A
            Assert.AreEqual(0, level.board.geckos[1].segs[0].value);
            Assert.AreEqual(5, level.board.geckos[1].segs[1].value); // +2 B
        }

        [Test]
        public void TryWiden_KhongCoTacKeMauDo_KhongSuaGi()
        {
            PictureData picture = MakePicture();
            LevelData level = MakeLevel();
            level.board.geckos.RemoveAt(0);
            level.board.geckos[0].segs.RemoveAt(0);

            Assert.IsFalse(PictureWiden.TryWiden(picture, level, 1, 'A', out _));
            Assert.AreEqual(2, picture.width);
            CollectionAssert.AreEqual(new[] { "AB", ".B" }, picture.rows);
        }

        [Test]
        public void SuggestFillKey_LayMauNhieuNhatO2CotNgoai()
        {
            Assert.AreEqual('B', PictureWiden.SuggestFillKey(MakePicture()));
        }

        [Test]
        public void SuggestColumnsPerSide_TranhVuong20_DatGanTiLeMucTieu()
        {
            int perSide = PictureWiden.SuggestColumnsPerSide(20, 20);
            float rows = 20 + PictureModel.BottomCorridorRows - PictureModel.TopCorridorRow;
            float aspect = (20 + (2 * perSide) + (2 * PictureModel.SideCorridorWidth)) / rows;
            Assert.AreEqual(PictureWiden.TargetAspect, aspect, 0.1f);
            Assert.LessOrEqual(40 + (2 * PictureWiden.SuggestColumnsPerSide(40, 32)), PictureData.MaxWidth);
        }
    }
}
