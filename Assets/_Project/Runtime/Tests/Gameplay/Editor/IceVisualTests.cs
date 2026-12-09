using NUnit.Framework;

namespace SnackyGo.Features.Gameplay.Tests
{
    /// <summary>
    /// EditMode: kiểm thử công thức thuần <see cref="IceVisual"/> (độ nứt băng theo số lượt và giới hạn số hạt theo frame).
    /// Chạy: Window → General → Test Runner → EditMode (lọc assembly SnackyGo.Tests).
    /// </summary>
    public class IceVisualTests
    {
        private const float Eps = 1e-5f;

        [Test]
        public void CrackFor_NMax3_KhopKeHoachKH001()
        {
            Assert.AreEqual(0f, IceVisual.CrackFor(3, 3), Eps);
            Assert.AreEqual(0.4f, IceVisual.CrackFor(2, 3), Eps);
            Assert.AreEqual(0.8f, IceVisual.CrackFor(1, 3), Eps);
            Assert.AreEqual(1f, IceVisual.CrackFor(0, 3), Eps);
        }

        [Test]
        public void CrackFor_NMax2_VaNMax1_VaNMax5()
        {
            // NMax = 2: ban đầu nguyên vẹn (0), còn 1 lượt → 0.8, về 0 → 1.
            Assert.AreEqual(0f, IceVisual.CrackFor(2, 2), Eps);
            Assert.AreEqual(0.8f, IceVisual.CrackFor(1, 2), Eps);
            Assert.AreEqual(1f, IceVisual.CrackFor(0, 2), Eps);

            // NMax = 1: ban đầu còn đúng 1 lượt chưa bị đập vẫn nguyên vẹn (0), về 0 → vỡ (1).
            Assert.AreEqual(0f, IceVisual.CrackFor(1, 1), Eps);
            Assert.AreEqual(1f, IceVisual.CrackFor(0, 1), Eps);

            // NMax = 5: tăng đều 0 -> 0.2 -> 0.4 -> 0.6 -> 0.8 -> 1.
            Assert.AreEqual(0f, IceVisual.CrackFor(5, 5), Eps);
            Assert.AreEqual(0.2f, IceVisual.CrackFor(4, 5), Eps);
            Assert.AreEqual(0.4f, IceVisual.CrackFor(3, 5), Eps);
            Assert.AreEqual(0.6f, IceVisual.CrackFor(2, 5), Eps);
            Assert.AreEqual(0.8f, IceVisual.CrackFor(1, 5), Eps);
            Assert.AreEqual(1f, IceVisual.CrackFor(0, 5), Eps);
        }

        [Test]
        public void CrackFor_BienNgoaiPhamVi_KepTrong0Den1VaKhongChia0()
        {
            Assert.AreEqual(0f, IceVisual.CrackFor(5, 3), Eps);
            Assert.AreEqual(1f, IceVisual.CrackFor(-2, 3), Eps);
            Assert.AreEqual(0f, IceVisual.CrackFor(2, 0), Eps);
            Assert.AreEqual(1f, IceVisual.CrackFor(0, 0), Eps);
            Assert.AreEqual(0f, IceVisual.CrackFor(1, -3), Eps);
            Assert.AreEqual(1f, IceVisual.CrackFor(0, -3), Eps);
        }

        [Test]
        public void CrackFor_TangDanDeuKhiNGiam()
        {
            for (int nMax = 2; nMax <= 9; nMax++)
            {
                float prev = IceVisual.CrackFor(nMax, nMax);
                Assert.AreEqual(0f, prev, Eps);

                for (int n = nMax - 1; n >= 0; n--)
                {
                    float curr = IceVisual.CrackFor(n, nMax);
                    Assert.Greater(curr, prev, $"n={n}, nMax={nMax} phải nứt nhiều hơn lượt trước");
                    Assert.GreaterOrEqual(curr, 0f);
                    Assert.LessOrEqual(curr, 1f);
                    prev = curr;
                }

                Assert.AreEqual(1f, prev, Eps);
            }
        }

        [Test]
        public void ClampEmitCount_GioiHanTongSoHatMoiFrame()
        {
            Assert.AreEqual(4, IceVisual.ClampEmitCount(4, 0, 10));
            Assert.AreEqual(4, IceVisual.ClampEmitCount(4, 4, 10));
            Assert.AreEqual(2, IceVisual.ClampEmitCount(4, 8, 10));
            Assert.AreEqual(0, IceVisual.ClampEmitCount(4, 10, 10));
            Assert.AreEqual(0, IceVisual.ClampEmitCount(4, 15, 10));

            // Đầu vào biên không hợp lệ hoặc âm.
            Assert.AreEqual(0, IceVisual.ClampEmitCount(0, 0, 10));
            Assert.AreEqual(0, IceVisual.ClampEmitCount(-3, 0, 10));
            Assert.AreEqual(0, IceVisual.ClampEmitCount(4, 0, 0));
            Assert.AreEqual(4, IceVisual.ClampEmitCount(4, -5, 10));
        }

        [Test]
        public void CrackSeed_KhacNhauChoCacOKeNhau()
        {
            float s0 = IceVisual.CrackSeed(1, 0);
            float s1 = IceVisual.CrackSeed(1, 1);
            float s2 = IceVisual.CrackSeed(2, 0);

            Assert.AreNotEqual(s0, s1);
            Assert.AreNotEqual(s0, s2);
            Assert.AreNotEqual(s1, s2);
        }
    }
}
