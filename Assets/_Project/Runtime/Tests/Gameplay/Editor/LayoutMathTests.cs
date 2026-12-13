using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace SnackyGo.Features.Gameplay.Tests
{
    /// <summary>
    /// Kiểm thử đơn vị cho <see cref="LayoutMath"/> và cấu hình camera của <see cref="GameplayLayout"/>.
    /// </summary>
    public class LayoutMathTests
    {
        private const float Epsilon = 1e-4f;

        private const float Px = 1f / LayoutMath.PxPerUnit;
        private static float DesignAspect => LayoutMath.DesignWidth / LayoutMath.DesignHeight;

        [TestCase(15, 15)]
        [TestCase(32, 32)]
        [TestCase(15, 32)]
        [TestCase(32, 15)]
        [TestCase(21, 14)]
        public void Compute_PerLevelPicture_GiuTiLeTranhVaKhayNgayDuoi(int width, int height)
        {
            const float aspect = 9f / 19.5f;
            var layout = LayoutMath.Compute(aspect, 0.05f, 0.04f, width, height, 7, 7);
            float columns = width + 2 * PictureModel.SideCorridorWidth;
            float rows = height + PictureModel.BottomCorridorRows - PictureModel.TopCorridorRow;
            Assert.AreEqual(columns / rows, layout.Picture.width / layout.Picture.height, Epsilon);
            Assert.AreEqual(LayoutMath.TrayGapPx * Px, layout.Picture.yMin - layout.Tray.yMax, Epsilon);
            Assert.AreEqual(LayoutMath.TrayBoardGapPx * Px, layout.Tray.yMin - layout.Board.yMax, Epsilon);
            AssertAllRectsInsideVisibleArea(layout, aspect);
        }

        [Test]
        public void Compute_TiLeThietKe_TranhVuongRongGanKinVaBoosterNeoDay()
        {
            var layout = LayoutMath.Compute(DesignAspect, 0f, 0f, 0, 0, 0, 0);

            Assert.AreEqual((LayoutMath.DesignHeight * 0.5f) * Px, layout.OrthoSize, Epsilon);
            AssertRectMatchesDesignPx(layout.Hud, 0f, 540f, 0f, 79f, "Hud");
            AssertRectMatchesDesignPx(layout.Booster, 0f, 540f, 908f, 1000f, "Booster");
            Assert.AreEqual(LayoutMath.BoardWidthPx * Px, layout.Board.width, Epsilon);
            Assert.AreEqual(LayoutMath.BoardBoosterGapPx * Px, layout.Board.yMin - layout.Booster.yMax, Epsilon);

            // Thiếu chỗ cho tranh vuông 524 px: tranh co lại, bảng giữ chiều cao tối thiểu mặc định.
            Assert.AreEqual(layout.Picture.width, layout.Picture.height, Epsilon);
            Assert.AreEqual(LayoutMath.DefaultBoardHeightPx * Px, layout.Board.height, Epsilon);
            Assert.AreEqual(0f, layout.Picture.center.x, Epsilon);
            AssertAllRectsInsideVisibleArea(layout, DesignAspect);
        }

        [Test]
        public void Compute_TranhDet_DayBangLenChoTrong()
        {
            const float aspect = 9f / 20f;
            var square = LayoutMath.Compute(aspect, 0f, 0f, 20, 20, 7, 7);
            var flat = LayoutMath.Compute(aspect, 0f, 0f, 30, 10, 7, 7);

            Assert.AreEqual(LayoutMath.ContentWidthPx * Px, flat.Picture.width, Epsilon);
            Assert.Less(flat.Picture.height, square.Picture.height);
            Assert.Greater(flat.Board.yMax, square.Board.yMax);
            Assert.Greater(flat.Board.height, square.Board.height);
            Assert.AreEqual(square.Booster.yMax, flat.Booster.yMax, Epsilon);
        }

        [Test]
        public void Compute_BangCao_TranhCoLaiDeOBangKhongNhoHonToiThieu()
        {
            const float aspect = 9f / 16f;
            var layout = LayoutMath.Compute(aspect, 0f, 0f, 20, 20, 9, 9);

            Assert.Less(layout.Picture.width, LayoutMath.ContentWidthPx * Px);
            var metrics = BoardGeometry.Compute(layout.Board, 9, 9);
            // Bảng 9 cột trong bề ngang BoardWidthPx không đạt nổi MinBoardCellPx: ô chỉ cần đầy bề ngang.
            float widthCellPx = (LayoutMath.BoardWidthPx - (BoardGeometry.DefaultMargin * LayoutMath.PxPerUnit * 2f)) / 9f;
            Assert.GreaterOrEqual(metrics.CellSize, Mathf.Min(LayoutMath.MinBoardCellPx, widthCellPx) * Px - Epsilon);
            AssertAllRectsInsideVisibleArea(layout, aspect);
        }

        [Test]
        public void ComputePictureHeightPx_BangLayCoODayBeRongTruoc_TranhCoToiMucUuTien()
        {
            // Dư chỗ: bảng 6x6 đủ ô đầy bề rộng, tranh giữ chiều cao tự nhiên.
            Assert.AreEqual(200f, LayoutMath.ComputePictureHeightPx(1000f, 200f, 6, 6), Epsilon);
            // Thiếu chỗ: tranh co nhưng không dưới mức ưu tiên khi bảng còn co được về ô tối thiểu.
            float h = LayoutMath.ComputePictureHeightPx(850f, 524f, 7, 7);
            Assert.AreEqual(LayoutMath.PreferredMinPictureHeightPx, h, Epsilon);
            Assert.GreaterOrEqual(850f - h, LayoutMath.MinBoardHeightPx(7, 7) - Epsilon);
        }

        [Test]
        public void Compute_ManHinhDai_PhanDuDonVaoBangKhongDoiTranhNeuDaKinBeRong()
        {
            var normal = LayoutMath.Compute(9f / 19.5f, 0f, 0f, 30, 8, 6, 6);
            var taller = LayoutMath.Compute(9f / 22f, 0f, 0f, 30, 8, 6, 6);

            Assert.AreEqual(normal.Picture.height, taller.Picture.height, Epsilon);
            Assert.Greater(taller.Board.height, normal.Board.height);
            Assert.AreEqual(taller.OrthoSize, taller.Hud.yMax, Epsilon);
            Assert.AreEqual(-taller.OrthoSize, taller.Booster.yMin, Epsilon);
            AssertAllRectsInsideVisibleArea(taller, 9f / 22f);
        }

        [Test]
        public void Compute_ManHinhRong3x4_FitChieuCaoVaNamTrongKhungHinh()
        {
            float wideAspect = 3f / 4f;
            var layout = LayoutMath.Compute(wideAspect, 0f, 0f, 20, 20, 7, 7);

            Assert.AreEqual((LayoutMath.DesignHeight * 0.5f) * Px, layout.OrthoSize, Epsilon);
            Assert.AreEqual(0f, layout.Picture.center.x, Epsilon);
            Assert.AreEqual(0f, layout.Board.center.x, Epsilon);
            Assert.AreEqual(layout.OrthoSize, layout.Hud.yMax, Epsilon);
            Assert.AreEqual(-layout.OrthoSize, layout.Booster.yMin, Epsilon);
            // Canvas khớp bề rộng: HUD cao hơn theo tỉ lệ bề rộng nhìn thấy / 540.
            float uiScale = (layout.OrthoSize * 2f * wideAspect * LayoutMath.PxPerUnit) / LayoutMath.DesignWidth;
            Assert.AreEqual(LayoutMath.HudBottomPx * uiScale * Px, layout.Hud.height, Epsilon);
            AssertAllRectsInsideVisibleArea(layout, wideAspect);
        }

        [Test]
        public void Compute_SafeTopVaBottom_DayHudXuongVaBoosterLen()
        {
            float tallAspect = 9f / 19.5f;
            var baseline = LayoutMath.Compute(tallAspect, 0f, 0f, 20, 20, 7, 7);
            var notched = LayoutMath.Compute(tallAspect, 0.05f, 0.04f, 20, 20, 7, 7);

            float visibleHeight = notched.OrthoSize * 2f;
            Assert.AreEqual(baseline.OrthoSize, notched.OrthoSize, Epsilon);
            Assert.AreEqual(notched.OrthoSize - (visibleHeight * 0.05f), notched.Hud.yMax, Epsilon);
            Assert.AreEqual(-notched.OrthoSize + (visibleHeight * 0.04f), notched.Booster.yMin, Epsilon);
            AssertAllRectsInsideVisibleArea(notched, tallAspect);
        }

        [Test]
        public void ToWorld_ChuyenToaDoXZSangMatPhangYBangKhong()
        {
            Vector3 world = LayoutMath.ToWorld(new Vector2(3.5f, -2.25f));
            Assert.AreEqual(3.5f, world.x, Epsilon);
            Assert.AreEqual(0f, world.y, Epsilon);
            Assert.AreEqual(-2.25f, world.z, Epsilon);
        }

        [Test]
        public void GameplayLayout_Recalculate_CauHinhCameraVaPhatSuKienChanged()
        {
            GameObject go = new GameObject("GameplayLayout_Test");
            go.SetActive(false);

            try
            {
                Camera cam = go.AddComponent<Camera>();
                GameplayLayout layout = go.AddComponent<GameplayLayout>();

                // Gán [SerializeField] qua SerializedObject theo quy ước test (ProjectConventions 10).
                SerializedObject so = new SerializedObject(layout);
                so.FindProperty("gameplayCamera").objectReferenceValue = cam;
                so.ApplyModifiedPropertiesWithoutUndo();

                int changedCount = 0;
                layout.Changed += () => changedCount++;

                layout.Recalculate();

                Assert.AreEqual(1, changedCount);
                Assert.IsTrue(cam.orthographic);
                Assert.AreEqual(layout.Current.OrthoSize, cam.orthographicSize, Epsilon);
                Assert.AreEqual(0.1f, cam.nearClipPlane, Epsilon);
                Assert.AreEqual(100f, cam.farClipPlane, Epsilon);
                Assert.AreEqual(0f, cam.transform.position.x, Epsilon);
                Assert.AreEqual(30f, cam.transform.position.y, Epsilon);
                Assert.AreEqual(0f, cam.transform.position.z, Epsilon);
                Assert.Less(Quaternion.Angle(Quaternion.Euler(90f, 0f, 0f), cam.transform.rotation), 0.01f);
            }
            finally
            {
                Object.DestroyImmediate(go);
            }
        }

        private static void AssertRectMatchesDesignPx(
            Rect actual,
            float leftPx,
            float rightPx,
            float topPx,
            float bottomPx,
            string regionName)
        {
            float expectedMinX = (leftPx - (LayoutMath.DesignWidth * 0.5f)) / LayoutMath.PxPerUnit;
            float expectedMaxX = (rightPx - (LayoutMath.DesignWidth * 0.5f)) / LayoutMath.PxPerUnit;
            float expectedMaxZ = ((LayoutMath.DesignHeight * 0.5f) - topPx) / LayoutMath.PxPerUnit;
            float expectedMinZ = ((LayoutMath.DesignHeight * 0.5f) - bottomPx) / LayoutMath.PxPerUnit;

            Assert.AreEqual(expectedMinX, actual.xMin, Epsilon, $"{regionName}.xMin");
            Assert.AreEqual(expectedMaxX, actual.xMax, Epsilon, $"{regionName}.xMax");
            Assert.AreEqual(expectedMinZ, actual.yMin, Epsilon, $"{regionName}.yMin");
            Assert.AreEqual(expectedMaxZ, actual.yMax, Epsilon, $"{regionName}.yMax");
        }

        private static void AssertAllRectsInsideVisibleArea(LayoutMath.LayoutResult layout, float aspect)
        {
            float halfZ = layout.OrthoSize;
            float halfX = halfZ * aspect;

            AssertRectInside(layout.Hud, halfX, halfZ, "Hud");
            AssertRectInside(layout.Picture, halfX, halfZ, "Picture");
            AssertRectInside(layout.Tray, halfX, halfZ, "Tray");
            AssertRectInside(layout.Board, halfX, halfZ, "Board");
            AssertRectInside(layout.Booster, halfX, halfZ, "Booster");

            // Thứ tự dọc từ trên xuống không chồng lấn: Hud > Picture > Tray > Board > Booster.
            Assert.Greater(layout.Hud.yMin, layout.Picture.yMax - Epsilon);
            Assert.Greater(layout.Picture.yMin, layout.Tray.yMax - Epsilon);
            Assert.Greater(layout.Tray.yMin, layout.Board.yMax - Epsilon);
            Assert.Greater(layout.Board.yMin, layout.Booster.yMax - Epsilon);
        }

        [Test]
        public void Compute_CameraNghieng_ChiaSinPitch_PhuKinManVaTranhTo()
        {
            const float aspect = 9f / 19.5f;
            float sin = Mathf.Sin(62f * Mathf.Deg2Rad);
            var flat = LayoutMath.Compute(aspect, 0f, 0f, 30, 30, 9, 11);
            var tilted = LayoutMath.Compute(aspect, 0f, 0f, 30, 30, 9, 11, sin);

            // Đáy booster chạm đáy màn sau khi chiếu (Z * sin = -OrthoSize).
            Assert.AreEqual(-tilted.OrthoSize, tilted.Booster.yMin * sin, 1e-3f);
            Assert.AreEqual(flat.OrthoSize, tilted.OrthoSize, Epsilon);
            // Bù góc nghiêng thì tranh không nhỏ hơn bản nhìn thẳng.
            Assert.GreaterOrEqual(tilted.Picture.width, flat.Picture.width - Epsilon);
        }

        [Test]
        public void Compute_KhungTranhCoDinh_ManHinhDai_TranhNhanPhanDuNhuHoleOut()
        {
            const float aspect = 9f / 19.5f;
            var noBoard = LayoutMath.Compute(aspect, 0f, 0f, 0, 0, 0, 0, 1f, 1f, 0.32f);
            var withBoard = LayoutMath.Compute(aspect, 0f, 0f, 0, 0, 8, 11, 1f, 1f, 0.32f);

            // Bảng 8×11 bị giới hạn bề ngang: tranh cao hơn phần chia cố định, không vượt khung vuông.
            Assert.Greater(withBoard.Picture.height, noBoard.Picture.height);
            Assert.LessOrEqual(withBoard.Picture.height, LayoutMath.FixedPictureWidthPx * Px + Epsilon);
            // Phần còn dư (T-113): HUD → tranh không đổi; 1/2 trên khay, 1/4 dưới khay, 1/4 dưới đáy lưới bảng.
            float cellPx = Mathf.Min((LayoutMath.BoardWidthPx - (2f * BoardGeometry.DefaultMargin * LayoutMath.PxPerUnit)) / 11f,
                BoardGeometry.MaxCellSize * LayoutMath.PxPerUnit);
            float boardUsed = ((8f * cellPx) + (2f * BoardGeometry.DefaultMargin * LayoutMath.PxPerUnit)) * Px;
            float topGap = withBoard.Hud.yMin - withBoard.Picture.yMax;
            float bottomGap = (withBoard.Board.yMax - boardUsed) - withBoard.Booster.yMax;
            float baseTopGap = noBoard.Hud.yMin - noBoard.Picture.yMax;
            Assert.AreEqual(baseTopGap, topGap, 1e-3f);
            float trayAbove = (withBoard.Picture.yMin - withBoard.Tray.yMax) - (LayoutMath.TrayGapPx * Px);
            float trayBelow = (withBoard.Tray.yMin - withBoard.Board.yMax) - (LayoutMath.TrayBoardGapPx * Px);
            Assert.Greater(trayAbove, 0f);
            Assert.AreEqual(trayAbove * 0.5f, trayBelow, 1e-3f);
            Assert.AreEqual(trayAbove * 0.5f, bottomGap - (LayoutMath.BoardBoosterGapPx * Px), 1e-3f);
            AssertAllRectsInsideVisibleArea(withBoard, aspect);
        }

        private static void AssertRectInside(Rect rect, float halfX, float halfZ, string regionName)
        {
            Assert.GreaterOrEqual(rect.xMin, -halfX - Epsilon, $"{regionName}.xMin vượt mép trái");
            Assert.LessOrEqual(rect.xMax, halfX + Epsilon, $"{regionName}.xMax vượt mép phải");
            Assert.GreaterOrEqual(rect.yMin, -halfZ - Epsilon, $"{regionName}.yMin vượt mép dưới");
            Assert.LessOrEqual(rect.yMax, halfZ + Epsilon, $"{regionName}.yMax vượt mép trên");
        }
    }
}
