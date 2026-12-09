using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

namespace SnackyGo.Features.Gameplay.Tests
{
    /// <summary>Test toán học chuyển động trượt theo đường của tắc kè (GeckoPathMath).</summary>
    public class GeckoPathMathTests
    {
        private const float Epsilon = 1e-4f;

        // Đường chữ L: (0,0) → (1,0) → (1,-1), mỗi ô cách nhau 1.
        private static readonly List<Vector3> LPath = new List<Vector3>
        {
            new Vector3(0f, 0f, 0f),
            new Vector3(1f, 0f, 0f),
            new Vector3(1f, 0f, -1f),
        };

        [Test]
        public void Sample_GiuaDoan_NoiSuyTuyenTinh()
        {
            Vector3 p = GeckoPathMath.Sample(LPath, 0.5f, Vector3.zero, Vector3.zero, 1f);
            Assert.AreEqual(0.5f, p.x, Epsilon);
            Assert.AreEqual(0f, p.z, Epsilon);
        }

        [Test]
        public void Sample_QuaGoc_DiDungDuongKhongCatCheo()
        {
            // u = 1.5 phải nằm trên đoạn dọc (x = 1), không nằm trên đường chéo nối (0,0) và (1,-1).
            Vector3 p = GeckoPathMath.Sample(LPath, 1.5f, Vector3.zero, Vector3.zero, 1f);
            Assert.AreEqual(1f, p.x, Epsilon);
            Assert.AreEqual(-0.5f, p.z, Epsilon);
        }

        [Test]
        public void Sample_TruocDiemDau_KeoDaiTheoHuongChoTruoc()
        {
            Vector3 p = GeckoPathMath.Sample(LPath, -0.4f, Vector3.forward, Vector3.zero, 2f);
            Assert.AreEqual(0f, p.x, Epsilon);
            Assert.AreEqual(0.8f, p.z, Epsilon);
        }

        [Test]
        public void Sample_SauDiemCuoi_KhongCoHuong_KeoDaiTheoDoanCuoi()
        {
            Vector3 p = GeckoPathMath.Sample(LPath, 2.5f, Vector3.zero, Vector3.zero, 1f);
            Assert.AreEqual(1f, p.x, Epsilon);
            Assert.AreEqual(-1.5f, p.z, Epsilon);
        }

        [Test]
        public void SampleByDistance_DiemThuaKhongDeu_DoTheoDoDaiCung()
        {
            var trail = new List<Vector3>
            {
                new Vector3(0f, 0f, 0f),
                new Vector3(0.1f, 0f, 0f),
                new Vector3(1f, 0f, 0f),
                new Vector3(1f, 0f, -2f),
            };

            Vector3 p = GeckoPathMath.SampleByDistance(trail, 1.5f);
            Assert.AreEqual(1f, p.x, Epsilon);
            Assert.AreEqual(-0.5f, p.z, Epsilon);

            Vector3 beyond = GeckoPathMath.SampleByDistance(trail, 4f);
            Assert.AreEqual(1f, beyond.x, Epsilon);
            Assert.AreEqual(-3f, beyond.z, Epsilon);

            Assert.AreEqual(3f, GeckoPathMath.Length(trail), Epsilon);
        }

        [Test]
        public void Follow_KhongVuotDich_VaLechCangNhieuCangNhanh()
        {
            float near = GeckoPathMath.Follow(0.1f, 0f, 0.01f, 9f, 16f);
            Assert.GreaterOrEqual(near, 0f);

            float stepSmall = 1f - GeckoPathMath.Follow(1f, 0f, 0.01f, 9f, 16f);
            float stepLarge = 3f - GeckoPathMath.Follow(3f, 0f, 0.01f, 9f, 16f);
            Assert.Greater(stepLarge, stepSmall);

            Assert.AreEqual(0f, GeckoPathMath.Follow(0.05f, 0f, 1f, 9f, 16f), Epsilon);
        }

        [Test]
        public void HoleShrink_VeKhongTaiTamLo_GiuNguyenNgoaiTam()
        {
            Assert.AreEqual(0f, GeckoPathMath.HoleShrink(0f, 0.9f), Epsilon);
            Assert.AreEqual(1f, GeckoPathMath.HoleShrink(2f, 0.9f), Epsilon);
            float mid = GeckoPathMath.HoleShrink(0.45f, 0.9f);
            Assert.Greater(mid, 0f);
            Assert.Less(mid, 1f);
        }
    }
}
