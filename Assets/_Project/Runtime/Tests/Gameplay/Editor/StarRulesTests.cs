using NUnit.Framework;

namespace SnackyGo.Features.Gameplay.Tests
{
    /// <summary>
    /// EditMode: kiểm thử mọi tổ hợp của <see cref="StarRules.Compute"/> (thắng/thua, có/không dùng booster,
    /// số ô khay bị chiếm tối đa dưới / đúng / vượt ngưỡng).
    /// Chạy: Window → General → Test Runner → EditMode (lọc assembly SnackyGo.Tests).
    /// </summary>
    public class StarRulesTests
    {
        [TestCase(false, false, 0, 0)]
        [TestCase(false, false, 3, 0)]
        [TestCase(false, false, 4, 0)]
        [TestCase(false, true, 0, 0)]
        [TestCase(false, true, 4, 0)]
        [TestCase(false, true, 5, 0)]
        public void Compute_Thua_LuonTraVe0Sao(bool won, bool usedBooster, int maxTrayOccupied, int expected)
        {
            Assert.AreEqual(expected, StarRules.Compute(won, usedBooster, maxTrayOccupied));
        }

        [TestCase(false, 0, 3)]
        [TestCase(false, 1, 3)]
        [TestCase(false, 2, 3)]
        [TestCase(false, 3, 3)]
        [TestCase(false, 4, 2)]
        [TestCase(false, 5, 2)]
        [TestCase(true, 0, 2)]
        [TestCase(true, 1, 2)]
        [TestCase(true, 2, 2)]
        [TestCase(true, 3, 2)]
        [TestCase(true, 4, 1)]
        [TestCase(true, 5, 1)]
        public void Compute_Thang_MoiToHopBoosterVaKhay_TraVeDungSoSao(bool usedBooster, int maxTrayOccupied, int expected)
        {
            Assert.AreEqual(expected, StarRules.Compute(true, usedBooster, maxTrayOccupied));
        }

        [TestCase(0, 3, 3)]
        [TestCase(2, 3, 3)]
        [TestCase(3, 3, 2)]
        [TestCase(4, 5, 3)]
        [TestCase(5, 5, 2)]
        [TestCase(0, 0, 2)]
        [TestCase(-2, 4, 3)]
        public void Compute_NguongKhayTuyChinhVaGiaTriAm_XuLyDung(int maxTrayOccupied, int threshold, int expected)
        {
            Assert.AreEqual(expected, StarRules.Compute(true, false, maxTrayOccupied, threshold));
        }
    }
}
