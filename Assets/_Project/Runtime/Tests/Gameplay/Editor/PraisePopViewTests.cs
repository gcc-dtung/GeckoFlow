using NUnit.Framework;

namespace SnackyGo.Features.Gameplay.Tests
{
    /// <summary>
    /// EditMode: kiểm thử các hàm thuần <see cref="PraisePopView.NormalizeWord"/> và <see cref="PraisePopView.ClampTier"/>.
    /// Chạy: Window → General → Test Runner → EditMode (lọc assembly SnackyGo.Tests).
    /// </summary>
    public class PraisePopViewTests
    {
        [TestCase("Perfect!", "perfect")]
        [TestCase("  Wow!! ", "wow")]
        [TestCase(null, "")]
        [TestCase("", "")]
        [TestCase("   ", "")]
        [TestCase("!!!", "")]
        [TestCase("NICE", "nice")]
        [TestCase("Amazing 123!?", "amazing")]
        public void NormalizeWord_BoKyTuKhongPhaiChuCaiVaThuongHoa(string input, string expected)
        {
            Assert.AreEqual(expected, PraisePopView.NormalizeWord(input));
        }

        [TestCase(-10, 0)]
        [TestCase(-1, 0)]
        [TestCase(0, 0)]
        [TestCase(1, 1)]
        [TestCase(2, 2)]
        [TestCase(3, 3)]
        [TestCase(4, 3)]
        [TestCase(9, 3)]
        public void ClampTier_KepDungPhamViBacKhen(int tier, int expected)
        {
            Assert.AreEqual(expected, PraisePopView.ClampTier(tier));
        }

        // Khoảng [-500, 500], nửa bề rộng 280 → tâm hợp lệ trong [-220, 220].
        [TestCase(0f, 0f)]
        [TestCase(-480f, -220f)]
        [TestCase(400f, 220f)]
        public void ClampCenter_GiuAnhTrongMan(float x, float expected)
        {
            Assert.AreEqual(expected, PraisePopView.ClampCenter(x, -500f, 500f, 280f), 0.001f);
        }

        [Test]
        public void ClampCenter_KhoangHepThiLayGiua()
        {
            Assert.AreEqual(10f, PraisePopView.ClampCenter(90f, 0f, 20f, 100f), 0.001f);
        }
    }
}
