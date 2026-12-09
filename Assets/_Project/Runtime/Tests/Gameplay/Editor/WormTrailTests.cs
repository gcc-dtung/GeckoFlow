using System.Collections.Generic;
using NUnit.Framework;

namespace SnackyGo.Features.Gameplay.Tests
{
    /// <summary>EditMode: vết đuôi dùng để vẽ đốt ảo khi thân tắc kè trên tranh còn ngắn (<see cref="WormTrail"/>).</summary>
    public class WormTrailTests
    {
        private static readonly Cell Door = new Cell(10, 3);

        [Test]
        public void LanDau_MoiDotAoNamOCua()
        {
            WormTrail trail = new WormTrail(2);
            trail.Observe(new List<Cell> { Door }, Door);

            Assert.IsTrue(trail.IsReady);
            for (int i = 0; i < 2; i++)
            {
                Assert.AreEqual(Door, trail.Prev(i));
                Assert.AreEqual(Door, trail.Curr(i));
            }
        }

        [Test]
        public void BuocKhongAn_DuoiRoiO_DotAoTheoSau()
        {
            WormTrail trail = new WormTrail(2);
            Cell a = new Cell(9, 3);
            Cell b = new Cell(8, 3);
            trail.Observe(new List<Cell> { Door }, Door);

            // Chui ra: đầu (cũng là đuôi) rời cửa.
            trail.Observe(new List<Cell> { a }, Door);
            Assert.AreEqual(Door, trail.Prev(0));
            Assert.AreEqual(Door, trail.Curr(0));
            Assert.AreEqual(Door, trail.Curr(1));

            trail.Observe(new List<Cell> { b }, Door);
            Assert.AreEqual(Door, trail.Prev(0));
            Assert.AreEqual(a, trail.Curr(0), "Đốt ảo 0 trượt vào ô đuôi vừa rời");
            Assert.AreEqual(Door, trail.Curr(1));
        }

        [Test]
        public void BuocAn_DuoiDungYen_DotAoDungYen()
        {
            WormTrail trail = new WormTrail(2);
            Cell a = new Cell(9, 3);
            Cell b = new Cell(8, 3);
            Cell pixel = new Cell(7, 3);
            trail.Observe(new List<Cell> { Door }, Door);
            trail.Observe(new List<Cell> { a }, Door);
            trail.Observe(new List<Cell> { b }, Door);

            // Ăn pixel: thân dài thêm, đuôi vẫn ở b.
            trail.Observe(new List<Cell> { pixel, b }, Door);
            Assert.AreEqual(a, trail.Prev(0));
            Assert.AreEqual(a, trail.Curr(0), "Đuôi không rời ô thì đốt ảo không đi");
        }

        [Test]
        public void KhongCoBuocMoi_GiuNguyenNoiSuy()
        {
            WormTrail trail = new WormTrail(1);
            Cell a = new Cell(9, 3);
            Cell b = new Cell(8, 3);
            trail.Observe(new List<Cell> { Door }, Door);
            trail.Observe(new List<Cell> { a }, Door);
            trail.Observe(new List<Cell> { b }, Door);

            // Nhiều frame trong cùng 1 bước: Prev / Curr không đổi.
            trail.Observe(new List<Cell> { b }, Door);
            Assert.AreEqual(Door, trail.Prev(0));
            Assert.AreEqual(a, trail.Curr(0));
        }

        [Test]
        public void SurfacePrefixLength_DuoiChimTrongLo_ChiTinhPhanTrenMat()
        {
            // Đầu (0) → 2 ô trên mặt (y = 1) → tụt xuống lỗ (y = -1).
            var line = new List<UnityEngine.Vector3>
            {
                new UnityEngine.Vector3(0f, 1f, 0f),
                new UnityEngine.Vector3(2f, 1f, 0f),
                new UnityEngine.Vector3(2f, -1f, 0f),
            };
            var arc = new List<float>();
            float total = GeckoSkinMath.ComputeArcLengths(line, arc);

            float surface = GeckoSkinMath.SurfacePrefixLength(line, arc, 0.5f);
            Assert.AreEqual(4f, total, 1e-4f);
            Assert.AreEqual(2.5f, surface, 1e-4f, "Dừng ở chỗ đường tâm tụt quá 0,5 so với mặt");
        }

        [Test]
        public void SurfacePrefixLength_ThanPhang_HoacDauDaChuiVao_TraVeTongDai()
        {
            var flat = new List<UnityEngine.Vector3> { new UnityEngine.Vector3(0f, 1f, 0f), new UnityEngine.Vector3(3f, 1f, 0f) };
            var arc = new List<float>();
            GeckoSkinMath.ComputeArcLengths(flat, arc);
            Assert.AreEqual(3f, GeckoSkinMath.SurfacePrefixLength(flat, arc, 0.5f), 1e-4f);

            var headDown = new List<UnityEngine.Vector3> { new UnityEngine.Vector3(0f, -1f, 0f), new UnityEngine.Vector3(0f, 1f, 0f), new UnityEngine.Vector3(2f, 1f, 0f) };
            float total = GeckoSkinMath.ComputeArcLengths(headDown, arc);
            Assert.AreEqual(total, GeckoSkinMath.SurfacePrefixLength(headDown, arc, 0.5f), 1e-4f);
        }

        [Test]
        public void Reset_KhoiTaoLaiOCua()
        {
            WormTrail trail = new WormTrail(1);
            trail.Observe(new List<Cell> { Door }, Door);
            trail.Observe(new List<Cell> { new Cell(9, 3) }, Door);
            trail.Observe(new List<Cell> { new Cell(8, 3) }, Door);

            trail.Reset();
            Assert.IsFalse(trail.IsReady);
            trail.Observe(new List<Cell> { Door }, Door);
            Assert.AreEqual(Door, trail.Curr(0));
        }
    }
}
