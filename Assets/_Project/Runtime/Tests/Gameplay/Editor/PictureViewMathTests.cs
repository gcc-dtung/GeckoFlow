using NUnit.Framework;
using UnityEngine;

namespace SnackyGo.Features.Gameplay.Tests
{
    /// <summary>
    /// Kiểm thử đơn vị cho toán học hình học tranh (<see cref="PictureGeometry"/>)
    /// và chia ô khay (<see cref="TrayGeometry"/>) trên mặt phẳng thế giới XZ.
    /// </summary>
    public class PictureViewMathTests
    {
        private const float Epsilon = 1e-4f;

        [TestCase(15, 15)]
        [TestCase(32, 32)]
        [TestCase(15, 32)]
        [TestCase(32, 15)]
        [TestCase(23, 27)]
        public void PictureGeometry_CustomLevelSizes_FitPortraitAndWideScreens(int width, int height)
        {
            AssertPictureFitsAndCentered(LayoutMath.Compute(9f / 19.5f).Picture, width, height);
            AssertPictureFitsAndCentered(LayoutMath.Compute(3f / 4f).Picture, width, height);
        }

        [Test]
        public void PictureGeometry_GianHang_RowPitchVaDoiNguocO()
        {
            var rect = new Rect(-5f, -8f, 10f, 16f);
            PictureGeometry.FitResult fit = PictureGeometry.Fit(rect, 20, 20, 0.1f, 1.5f);
            Assert.AreEqual(fit.PixelSize * 1.5f, fit.RowPitch, Epsilon);
            Assert.AreEqual(fit.RowPitch * 20, fit.GridHeight, Epsilon);
            Assert.AreEqual(fit.RowPitch, PictureGeometry.CellToWorld(fit, 3, 4).z - PictureGeometry.CellToWorld(fit, 4, 4).z, Epsilon);
            Assert.LessOrEqual(fit.GridHeight, rect.height);
            Assert.IsTrue(PictureGeometry.TryWorldToCell(fit, PictureGeometry.CellToWorld(fit, 17, 2), out int r, out int c));
            Assert.AreEqual(17, r);
            Assert.AreEqual(2, c);
        }

        [TestCase(38f)]
        [TestCase(62f)]
        public void LayoutMath_GianHang_KhungTranhVuaCaHaiChieu(float pitch)
        {
            float sin = Mathf.Sin(pitch * Mathf.Deg2Rad);
            float stretch = Mathf.Lerp(1f, 1f / sin, 0.75f);
            Rect rect = LayoutMath.Compute(9f / 19.5f, 0.05f, 0.03f, 30, 30, 7, 10, sin, stretch).Picture;
            int columns = 30 + (2 * PictureModel.SideCorridorWidth);
            int rows = 30 + PictureModel.BottomCorridorRows - PictureModel.TopCorridorRow;
            float byWidth = rect.width / columns;
            float byHeight = rect.height / (rows * stretch);
            // Khung tranh khớp tỉ lệ tranh đã giãn: ô không bị chiều nào bóp nhỏ hơn hẳn chiều kia.
            Assert.AreEqual(byWidth, byHeight, byWidth * 0.01f);
        }

        [Test]
        public void LayoutMath_KhungCoDinh_KhongDoiTheoTranh_BangThapThiKhungCaoHon()
        {
            float sin = Mathf.Sin(38f * Mathf.Deg2Rad);
            Rect a = LayoutMath.Compute(9f / 19.5f, 0.05f, 0.03f, 15, 15, 9, 11, sin, 1.47f, 0.32f).Picture;
            Rect b = LayoutMath.Compute(9f / 19.5f, 0.05f, 0.03f, 30, 20, 9, 11, sin, 1.47f, 0.32f).Picture;
            Rect small = LayoutMath.Compute(9f / 19.5f, 0.05f, 0.03f, 30, 20, 5, 7, sin, 1.47f, 0.32f).Picture;
            Assert.AreEqual(a, b);
            Assert.AreEqual(LayoutMath.FixedPictureWidthPx / LayoutMath.PxPerUnit, a.width, Epsilon);
            // T-106 (như HoleOut): bảng ít hàng chừa chỗ thì tranh cao lên.
            Assert.GreaterOrEqual(small.height, a.height - Epsilon);
        }

        [Test]
        public void PictureGeometry_Tranh30x20_VuaKhungVaCanGiua()
        {
            LayoutMath.LayoutResult layout = LayoutMath.Compute(LayoutMath.DesignWidth / LayoutMath.DesignHeight);
            AssertPictureFitsAndCentered(layout.Picture, 30, 20);
        }

        [Test]
        public void PictureGeometry_Tranh21x14_VuaKhungVaCanGiua()
        {
            LayoutMath.LayoutResult layout = LayoutMath.Compute(LayoutMath.DesignWidth / LayoutMath.DesignHeight);
            AssertPictureFitsAndCentered(layout.Picture, 21, 14);

            PictureGeometry.FitResult fit30 = PictureGeometry.Fit(layout.Picture, 30, 20);
            PictureGeometry.FitResult fit21 = PictureGeometry.Fit(layout.Picture, 21, 14);
            Assert.Greater(fit21.PixelSize, fit30.PixelSize);
        }

        [Test]
        public void PictureGeometry_Tranh27x18_VuaKhungVaCanGiua()
        {
            LayoutMath.LayoutResult layout = LayoutMath.Compute(9f / 19.5f, 0.04f, 0.03f);
            AssertPictureFitsAndCentered(layout.Picture, 27, 18);
        }

        [Test]
        public void PictureGeometry_HangHanhLang_NamNgayDuoiTranh()
        {
            LayoutMath.LayoutResult layout = LayoutMath.Compute(LayoutMath.DesignWidth / LayoutMath.DesignHeight);

            AssertCorridorRowBelowPicture(layout.Picture, 30, 20);
            AssertCorridorRowBelowPicture(layout.Picture, 21, 14);
        }

        [Test]
        public void TrayGeometry_NamO_ChiaDeuTrongKhungKhay()
        {
            LayoutMath.LayoutResult layout = LayoutMath.Compute(LayoutMath.DesignWidth / LayoutMath.DesignHeight);
            AssertTraySlotsEvenlySpaced(layout.Tray, TrayModel.MaxSlots);
        }

        [Test]
        public void TrayGeometry_ManHinhDaiVaRong_ChiaDeuTrongKhungKhay()
        {
            LayoutMath.LayoutResult tallLayout = LayoutMath.Compute(9f / 19.5f, 0.05f, 0.04f);
            LayoutMath.LayoutResult wideLayout = LayoutMath.Compute(3f / 4f, 0f, 0f);

            AssertTraySlotsEvenlySpaced(tallLayout.Tray, TrayModel.MaxSlots);
            AssertTraySlotsEvenlySpaced(wideLayout.Tray, TrayModel.MaxSlots);
        }

        private static void AssertPictureFitsAndCentered(Rect pictureRect, int width, int height)
        {
            PictureGeometry.FitResult fit = PictureGeometry.Fit(pictureRect, width, height);

            Assert.Greater(fit.PixelSize, 0f);
            Assert.AreEqual(fit.PixelSize * width, fit.GridWidth, Epsilon);
            Assert.AreEqual(fit.PixelSize * height, fit.GridHeight, Epsilon);

            float halfPixel = fit.PixelSize * 0.5f;
            Vector3 topLeft = PictureGeometry.CellToWorld(fit, 0, 0);
            Vector3 topRight = PictureGeometry.CellToWorld(fit, 0, width - 1);
            Vector3 bottomLeft = PictureGeometry.CellToWorld(fit, height - 1, 0);
            Vector3 bottomRight = PictureGeometry.CellToWorld(fit, height - 1, width - 1);

            // Mọi ô nằm hoàn toàn bên trong pictureRect (tính cả nửa ô ở mép).
            Assert.GreaterOrEqual(topLeft.x - halfPixel, pictureRect.xMin - Epsilon);
            Assert.LessOrEqual(topRight.x + halfPixel, pictureRect.xMax + Epsilon);
            Assert.LessOrEqual(topLeft.z + halfPixel, pictureRect.yMax + Epsilon);
            Assert.GreaterOrEqual(bottomLeft.z - halfPixel, pictureRect.yMin - Epsilon);

            // Trái/phải/trên áp sát tường (không còn hành lang ngoài 3 cạnh đó), chỉ có hành lang dưới tranh.
            Vector3 leftEdge = PictureGeometry.CellToWorld(fit, 0, PictureModel.LeftCorridorColumn);
            Vector3 rightEdge = PictureGeometry.CellToWorld(fit, 0, width - 1 + PictureModel.SideCorridorWidth);
            Assert.GreaterOrEqual(leftEdge.x - halfPixel, pictureRect.xMin + PictureGeometry.DefaultBorder - Epsilon);
            Assert.LessOrEqual(rightEdge.x + halfPixel, pictureRect.xMax - PictureGeometry.DefaultBorder + Epsilon);
            float actualCenterX = (leftEdge.x + rightEdge.x) * 0.5f;
            Vector3 corridorBottom = PictureGeometry.CellToWorld(fit, WormSim.DoorRow(height), 0);
            Vector3 topEdge = PictureGeometry.CellToWorld(fit, PictureModel.TopCorridorRow, 0);
            Assert.GreaterOrEqual(corridorBottom.z - halfPixel, pictureRect.yMin + PictureGeometry.DefaultBorder - Epsilon);
            Assert.LessOrEqual(topEdge.z + halfPixel, pictureRect.yMax - PictureGeometry.DefaultBorder + Epsilon);
            float actualCenterZ = (topEdge.z + corridorBottom.z) * 0.5f;
            Assert.AreEqual(pictureRect.center.x, actualCenterX, Epsilon);
            Assert.AreEqual(pictureRect.center.y, actualCenterZ, Epsilon);

            // Độ cao Y khớp quy ước pixel tranh (0.15).
            Assert.AreEqual(PictureGeometry.PixelHeight, topLeft.y, Epsilon);
            Assert.AreEqual(PictureGeometry.PixelHeight, bottomRight.y, Epsilon);

            // Khoảng cách giữa 2 ô kề nhau bằng đúng PixelSize.
            Vector3 nextCol = PictureGeometry.CellToWorld(fit, 0, 1);
            Vector3 nextRow = PictureGeometry.CellToWorld(fit, 1, 0);
            Assert.AreEqual(fit.PixelSize, nextCol.x - topLeft.x, Epsilon);
            Assert.AreEqual(fit.PixelSize, topLeft.z - nextRow.z, Epsilon);
        }

        private static void AssertCorridorRowBelowPicture(Rect pictureRect, int width, int height)
        {
            PictureGeometry.FitResult fit = PictureGeometry.Fit(pictureRect, width, height);
            float pictureBottomEdgeZ = fit.OriginZ - fit.GridHeight;

            for (int slot = 0; slot < TrayModel.MaxSlots; slot++)
            {
                int doorCol = WormSim.DoorColumn(slot, width);
                Vector3 bottomRowPos = PictureGeometry.CellToWorld(fit, height - 1, doorCol);
                Vector3 corridorPos = PictureGeometry.CellToWorld(fit, height, doorCol);

                // Cùng cột X và nằm dưới hàng cuối đúng 1 ô pixel.
                Assert.AreEqual(bottomRowPos.x, corridorPos.x, Epsilon);
                Assert.AreEqual(fit.PixelSize, bottomRowPos.z - corridorPos.z, Epsilon);

                // Tâm hàng hành lang nằm ngay dưới mép dưới lưới tranh đúng nửa ô pixel.
                Assert.AreEqual(pictureBottomEdgeZ - (fit.PixelSize * 0.5f), corridorPos.z, Epsilon);
                Assert.Less(corridorPos.z, pictureBottomEdgeZ);
            }
        }

        private static void AssertTraySlotsEvenlySpaced(Rect trayRect, int slotCount)
        {
            float expectedStep = TrayGeometry.SlotStep(slotCount, trayRect);
            Assert.AreEqual(trayRect.width / slotCount, expectedStep, Epsilon);

            Vector3[] positions = new Vector3[slotCount];
            for (int i = 0; i < slotCount; i++)
            {
                Vector3 pos = TrayGeometry.SlotWorldPosition(i, slotCount, trayRect);
                positions[i] = pos;

                Assert.AreEqual(TrayGeometry.TrayHeight, pos.y, Epsilon);
                Assert.AreEqual(trayRect.center.y, pos.z, Epsilon);
                Assert.Greater(pos.x, trayRect.xMin);
                Assert.Less(pos.x, trayRect.xMax);
            }

            for (int i = 1; i < slotCount; i++)
            {
                float actualStep = positions[i].x - positions[i - 1].x;
                Assert.AreEqual(expectedStep, actualStep, Epsilon);
            }

            // Đối xứng hai mép trái - phải và ô giữa nằm đúng tâm X của khay (khi slotCount lẻ).
            float leftMargin = positions[0].x - trayRect.xMin;
            float rightMargin = trayRect.xMax - positions[slotCount - 1].x;
            Assert.AreEqual(leftMargin, rightMargin, Epsilon);
            Assert.AreEqual(expectedStep * 0.5f, leftMargin, Epsilon);

            if (slotCount % 2 == 1)
            {
                Assert.AreEqual(trayRect.center.x, positions[slotCount / 2].x, Epsilon);
            }
        }
    }
}
