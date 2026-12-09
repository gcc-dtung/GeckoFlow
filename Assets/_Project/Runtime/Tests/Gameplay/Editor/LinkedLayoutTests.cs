using System;
using System.Collections.Generic;
using NUnit.Framework;

namespace SnackyGo.Features.Gameplay.Tests
{
    /// <summary>
    /// Kiểm thử đơn vị cho <see cref="LinkedLayout"/>: hướng đầu, vai trò đầu mút, dải ô và kiểu khớp đuôi
    /// của tắc kè 1 đoạn và tắc kè dính nối đuôi 2–5 đoạn (kể cả đoạn dài 1 ô và sau khi đoạn đầu/đuôi rời chuỗi).
    /// </summary>
    public class LinkedLayoutTests
    {
        [Test]
        public void Compute_NullHoacRong_TraVeMangRong()
        {
            Assert.AreEqual(0, LinkedLayout.Compute((int[])null).Length);
            Assert.AreEqual(0, LinkedLayout.Compute(Array.Empty<int>()).Length);

            List<LinkedSegmentLayout> buffer = new List<LinkedSegmentLayout>
            {
                new LinkedSegmentLayout(0, 1, true, true, LinkedTailJoint.Free, -1),
            };
            LinkedLayout.Compute((IReadOnlyList<int>)null, buffer);
            Assert.AreEqual(0, buffer.Count);
        }

        [Test]
        public void Compute_DoDaiKhongHopLe_NemNgoaiLe()
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => LinkedLayout.Compute(new[] { 0 }));
            Assert.Throws<ArgumentOutOfRangeException>(() => LinkedLayout.Compute(new[] { 3, -1 }));
        }

        [Test]
        public void Compute_MotDoan_DauODauChuoiVaDuoiTuDo()
        {
            LinkedSegmentLayout[] result = LinkedLayout.Compute(new[] { 5 });

            Assert.AreEqual(1, result.Length);
            AssertSegment(result[0], 0, 4, headAtStart: true, headIsChainEnd: true, LinkedTailJoint.Free, -1);
            Assert.AreEqual(0, result[0].HeadCell);
            Assert.AreEqual(4, result[0].TailCell);
            Assert.AreEqual(5, result[0].Length);
        }

        [Test]
        public void Compute_MotDoanMotO_GiuNguyenMotConNganCoDau()
        {
            LinkedSegmentLayout[] result = LinkedLayout.Compute(new[] { 1 });

            Assert.AreEqual(1, result.Length);
            AssertSegment(result[0], 0, 0, headAtStart: true, headIsChainEnd: true, LinkedTailJoint.Free, -1);
            Assert.AreEqual(0, result[0].HeadCell);
            Assert.AreEqual(0, result[0].TailCell);
        }

        [Test]
        public void Compute_DoanDonDauOCuoi_KhongLatDau()
        {
            // Chuỗi đuôi – đuôi rời đoạn ở Head: đoạn còn lại vốn có đầu ở đuôi chuỗi, phải giữ đầu ở EndCell.
            List<LinkedSegmentLayout> buffer = new List<LinkedSegmentLayout>();
            LinkedLayout.Compute(new List<GeckoSegment> { new GeckoSegment(0, 5, 4) }, buffer, soloHeadAtEnd: true);

            Assert.AreEqual(1, buffer.Count);
            AssertSegment(buffer[0], 0, 3, headAtStart: false, headIsChainEnd: true, LinkedTailJoint.Free, -1);
            Assert.AreEqual(3, buffer[0].HeadCell);
        }

        [Test]
        public void Compute_HaiDoan_HaiDauOHaiMutVaKhopDuoiDuoi()
        {
            // Ví dụ level 10: Trắng (3 ô) + Xanh dương (5 ô).
            LinkedSegmentLayout[] result = LinkedLayout.Compute(new[] { 3, 5 });

            Assert.AreEqual(2, result.Length);
            AssertSegment(result[0], 0, 2, headAtStart: true, headIsChainEnd: true, LinkedTailJoint.TailToTail, 3);
            AssertSegment(result[1], 3, 7, headAtStart: false, headIsChainEnd: true, LinkedTailJoint.TailToTail, 2);

            Assert.AreEqual(0, result[0].HeadCell);
            Assert.AreEqual(2, result[0].TailCell);
            Assert.AreEqual(7, result[1].HeadCell);
            Assert.AreEqual(3, result[1].TailCell);
        }

        [Test]
        public void Compute_BaDoan_KhopDuoiDauVaKhopDuoiDuoiDungQuyTac()
        {
            // Ví dụ video sau khi vàng rời chuỗi: Tím (4) – Xanh lá (4) – Xanh dương (3).
            LinkedSegmentLayout[] result = LinkedLayout.Compute(new[] { 4, 4, 3 });

            Assert.AreEqual(3, result.Length);
            AssertSegment(result[0], 0, 3, headAtStart: true, headIsChainEnd: true, LinkedTailJoint.TailToHead, 4);
            AssertSegment(result[1], 4, 7, headAtStart: true, headIsChainEnd: false, LinkedTailJoint.TailToTail, 8);
            AssertSegment(result[2], 8, 10, headAtStart: false, headIsChainEnd: true, LinkedTailJoint.TailToTail, 7);
        }

        [Test]
        public void Compute_BonDoanNhuVideo_VangTimLaDuong()
        {
            // Chuỗi 4 con như video Gecko Out level 66: Vàng – Tím – Xanh lá – Xanh dương.
            LinkedSegmentLayout[] result = LinkedLayout.Compute(new[] { 3, 5, 5, 4 });

            Assert.AreEqual(4, result.Length);
            // Vàng: đầu ở mút đầu, đuôi luồn dưới đầu tím.
            AssertSegment(result[0], 0, 2, headAtStart: true, headIsChainEnd: true, LinkedTailJoint.TailToHead, 3);
            // Tím: đầu ở khớp sau vàng (mắt nhắm), đuôi luồn dưới đầu xanh lá.
            AssertSegment(result[1], 3, 7, headAtStart: true, headIsChainEnd: false, LinkedTailJoint.TailToHead, 8);
            // Xanh lá: đầu ở khớp sau tím (mắt nhắm), đuôi gặp đuôi xanh dương.
            AssertSegment(result[2], 8, 12, headAtStart: true, headIsChainEnd: false, LinkedTailJoint.TailToTail, 13);
            // Xanh dương: đầu ở mút đuôi, đuôi gặp đuôi xanh lá.
            AssertSegment(result[3], 13, 16, headAtStart: false, headIsChainEnd: true, LinkedTailJoint.TailToTail, 12);
        }

        [Test]
        public void Compute_DoanDaiMotOTrongChuoiNhieuDoan_VanGiuDungHuongDauVaKhop()
        {
            LinkedSegmentLayout[] result = LinkedLayout.Compute(new[] { 1, 1, 1 });

            Assert.AreEqual(3, result.Length);
            AssertSegment(result[0], 0, 0, headAtStart: true, headIsChainEnd: true, LinkedTailJoint.TailToHead, 1);
            AssertSegment(result[1], 1, 1, headAtStart: true, headIsChainEnd: false, LinkedTailJoint.TailToTail, 2);
            AssertSegment(result[2], 2, 2, headAtStart: false, headIsChainEnd: true, LinkedTailJoint.TailToTail, 1);
        }

        [Test]
        public void Compute_TuDanhSachGeckoSegment_KhongCapPhatLaiVaKhopVoiMangDoDai()
        {
            List<GeckoSegment> segments = new List<GeckoSegment>
            {
                new GeckoSegment(0, 10, 2),
                new GeckoSegment(1, 20, 3),
                new GeckoSegment(2, 30, 4),
            };
            List<LinkedSegmentLayout> fromSegments = new List<LinkedSegmentLayout>();

            LinkedLayout.Compute(segments, fromSegments);
            LinkedSegmentLayout[] fromLens = LinkedLayout.Compute(new[] { 2, 3, 4 });

            Assert.AreEqual(fromLens.Length, fromSegments.Count);
            for (int i = 0; i < fromLens.Length; i++)
            {
                Assert.AreEqual(fromLens[i].StartCell, fromSegments[i].StartCell);
                Assert.AreEqual(fromLens[i].EndCell, fromSegments[i].EndCell);
                Assert.AreEqual(fromLens[i].HeadAtStart, fromSegments[i].HeadAtStart);
                Assert.AreEqual(fromLens[i].HeadIsChainEnd, fromSegments[i].HeadIsChainEnd);
                Assert.AreEqual(fromLens[i].TailJoint, fromSegments[i].TailJoint);
                Assert.AreEqual(fromLens[i].TailTargetCell, fromSegments[i].TailTargetCell);
            }
        }

        private static void AssertSegment(
            LinkedSegmentLayout actual,
            int expectedStart,
            int expectedEnd,
            bool headAtStart,
            bool headIsChainEnd,
            LinkedTailJoint expectedTailJoint,
            int expectedTailTarget)
        {
            Assert.AreEqual(expectedStart, actual.StartCell, "StartCell lệch");
            Assert.AreEqual(expectedEnd, actual.EndCell, "EndCell lệch");
            Assert.AreEqual(headAtStart, actual.HeadAtStart, "HeadAtStart lệch");
            Assert.AreEqual(headIsChainEnd, actual.HeadIsChainEnd, "HeadIsChainEnd lệch");
            Assert.AreEqual(expectedTailJoint, actual.TailJoint, "TailJoint lệch");
            Assert.AreEqual(expectedTailTarget, actual.TailTargetCell, "TailTargetCell lệch");
        }
    }
}
