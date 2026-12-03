using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace GeckoGo.Features.Gameplay.Tests
{
    /// <summary>
    /// Kiểm thử đơn vị cho <see cref="LayoutMath"/> và cấu hình camera của <see cref="GameplayLayout"/>.
    /// </summary>
    public class LayoutMathTests
    {
        private const float Epsilon = 1e-4f;

        [TestCase(15, 15)]
        [TestCase(32, 32)]
        [TestCase(15, 32)]
        [TestCase(32, 15)]
        [TestCase(21, 14)]
        public void Compute_PerLevelPicture_KeepsTraySeparateAndFitsSafeArea(int width, int height)
        {
            const float aspect = 9f / 19.5f;
            var layout = LayoutMath.Compute(aspect, 0.05f, 0.04f, width, height);
            float columns = width + 2 * PictureModel.SideCorridorWidth;
            float rows = height + PictureModel.BottomCorridorRows - PictureModel.TopCorridorRow;
            Assert.AreEqual(columns / rows, layout.Picture.width / layout.Picture.height, Epsilon);
            Assert.AreEqual(22f / LayoutMath.PxPerUnit, layout.Picture.yMin - layout.Tray.yMax, Epsilon);
            Assert.AreEqual(28f / LayoutMath.PxPerUnit, layout.Tray.yMin - layout.Board.yMax, Epsilon);
            AssertAllRectsInsideVisibleArea(layout, aspect);
        }

        [Test]
        public void Compute_DungTiLeThietKe540x1000_CacVungKhopToaDoPixel()
        {
            float designAspect = LayoutMath.DesignWidth / LayoutMath.DesignHeight;
            LayoutMath.LayoutResult layout = LayoutMath.Compute(designAspect, 0f, 0f);

            float expectedOrtho = (LayoutMath.DesignHeight * 0.5f) / LayoutMath.PxPerUnit;
            Assert.AreEqual(expectedOrtho, layout.OrthoSize, Epsilon);

            // Kiểm tra từng vùng khớp công thức x = (px - 270) / 41, z = (500 - py) / 41.
            AssertRectMatchesDesignPx(layout.Hud, 0f, 540f, 0f, 74f, "Hud");
            AssertRectMatchesDesignPx(layout.Picture, 75f, 465f, 100f, 490f, "Picture");
            AssertRectMatchesDesignPx(layout.Tray, 70f, 470f, 512f, 566f, "Tray");
            AssertRectMatchesDesignPx(layout.Board, 24f, 516f, 594f, 890f, "Board");
            AssertRectMatchesDesignPx(layout.Booster, 0f, 540f, 914f, 1000f, "Booster");
            Assert.AreEqual(86f / LayoutMath.PxPerUnit, layout.Booster.height, Epsilon);

            // Khung tranh rộng 492 / 41 = 12 đơn vị và căn giữa tại x = 0.
            Assert.AreEqual(layout.Picture.width, layout.Picture.height, Epsilon);
            Assert.AreEqual(0f, layout.Picture.center.x, Epsilon);
            Assert.Less(layout.Tray.width, layout.Board.width);
            Assert.AreEqual(12f, layout.Board.width, Epsilon);

            // Khoảng cách Khay - Bảng ở tỉ lệ chuẩn là 10 px.
            float trayBoardGap = layout.Tray.yMin - layout.Board.yMax;
            Assert.AreEqual(28f / LayoutMath.PxPerUnit, trayBoardGap, Epsilon);
        }

        [Test]
        public void Compute_ManHinhDai9x19_5_GianVungBang()
        {
            float tallAspect = 9f / 19.5f;
            LayoutMath.LayoutResult layout = LayoutMath.Compute(tallAspect, 0f, 0f);

            float expectedVisibleWidth = LayoutMath.DesignWidth / LayoutMath.PxPerUnit;
            float expectedVisibleHeight = expectedVisibleWidth / tallAspect;
            float expectedOrtho = expectedVisibleHeight * 0.5f;

            Assert.AreEqual(expectedOrtho, layout.OrthoSize, Epsilon);

            // Nhóm trên chạm mép trên (+OrthoSize), nhóm dưới chạm mép dưới (-OrthoSize).
            Assert.AreEqual(layout.OrthoSize, layout.Hud.yMax, Epsilon);
            Assert.AreEqual(-layout.OrthoSize, layout.Booster.yMin, Epsilon);

            // Khoảng cách nội bộ của nhóm trên và nhóm dưới không đổi.
            Assert.AreEqual(26f / LayoutMath.PxPerUnit, layout.Hud.yMin - layout.Picture.yMax, Epsilon);
            Assert.AreEqual(22f / LayoutMath.PxPerUnit, layout.Picture.yMin - layout.Tray.yMax, Epsilon);
            Assert.AreEqual(24f / LayoutMath.PxPerUnit, layout.Board.yMin - layout.Booster.yMax, Epsilon);

            // Phần chiều cao dư dồn hoàn toàn vào vùng Bảng: khoảng Khay–Bảng giữ 10 px thiết kế, Bảng cao thêm đúng phần dư.
            float designGap = 28f / LayoutMath.PxPerUnit;
            float extraHeight = expectedVisibleHeight - (LayoutMath.DesignHeight / LayoutMath.PxPerUnit);
            float designBoardHeight = (LayoutMath.BoardBottomPx - LayoutMath.BoardTopPx) / LayoutMath.PxPerUnit;
            Assert.AreEqual(designGap, layout.Tray.yMin - layout.Board.yMax, Epsilon);
            Assert.AreEqual(designBoardHeight + extraHeight, layout.Board.height, Epsilon);

            AssertAllRectsInsideVisibleArea(layout, tallAspect);
        }

        [Test]
        public void Compute_ManHinhRong3x4_FitChieuCaoVaNamTrongKhungHinh()
        {
            float wideAspect = 3f / 4f;
            LayoutMath.LayoutResult layout = LayoutMath.Compute(wideAspect, 0f, 0f);

            // Khớp chiều cao thiết kế (letterbox hai bên).
            float expectedOrtho = (LayoutMath.DesignHeight * 0.5f) / LayoutMath.PxPerUnit;
            Assert.AreEqual(expectedOrtho, layout.OrthoSize, Epsilon);

            float visibleHalfWidth = layout.OrthoSize * wideAspect;
            float designHalfWidth = (LayoutMath.DesignWidth * 0.5f) / LayoutMath.PxPerUnit;
            Assert.Greater(visibleHalfWidth, designHalfWidth);

            // Các vùng vẫn căn giữa theo X và nằm gọn trong khung nhìn.
            Assert.AreEqual(0f, layout.Hud.center.x, Epsilon);
            Assert.AreEqual(0f, layout.Picture.center.x, Epsilon);
            Assert.AreEqual(0f, layout.Board.center.x, Epsilon);
            Assert.AreEqual(layout.OrthoSize, layout.Hud.yMax, Epsilon);
            Assert.AreEqual(-layout.OrthoSize, layout.Booster.yMin, Epsilon);

            AssertAllRectsInsideVisibleArea(layout, wideAspect);
        }

        [Test]
        public void Compute_SafeTop5PhanTram_DayHudXuong()
        {
            // Trường hợp 1: màn dọc dài 9:19.5 có tai thỏ 5%.
            float tallAspect = 9f / 19.5f;
            LayoutMath.LayoutResult noNotch = LayoutMath.Compute(tallAspect, 0f, 0f);
            LayoutMath.LayoutResult withNotch = LayoutMath.Compute(tallAspect, 0.05f, 0f);

            float visibleHeight = withNotch.OrthoSize * 2f;
            float expectedNotchWorld = visibleHeight * 0.05f;

            Assert.AreEqual(noNotch.OrthoSize, withNotch.OrthoSize, Epsilon);
            Assert.AreEqual(withNotch.OrthoSize - expectedNotchWorld, withNotch.Hud.yMax, Epsilon);
            Assert.Less(withNotch.Hud.yMax, noNotch.Hud.yMax);
            Assert.AreEqual(noNotch.Hud.yMax - expectedNotchWorld, withNotch.Hud.yMax, Epsilon);
            Assert.AreEqual(noNotch.Picture.yMax - expectedNotchWorld, withNotch.Picture.yMax, Epsilon);
            Assert.AreEqual(noNotch.Tray.yMax - expectedNotchWorld, withNotch.Tray.yMax, Epsilon);
            Assert.AreEqual(noNotch.Booster.yMin, withNotch.Booster.yMin, Epsilon);
            Assert.Greater(withNotch.Tray.yMin, withNotch.Board.yMax);
            AssertAllRectsInsideVisibleArea(withNotch, tallAspect);

            // Trường hợp 2: màn đúng 540:1000 có tai thỏ 5% vẫn đẩy HUD xuống và không làm Khay chồng Bảng.
            float designAspect = LayoutMath.DesignWidth / LayoutMath.DesignHeight;
            LayoutMath.LayoutResult designNoNotch = LayoutMath.Compute(designAspect, 0f, 0f);
            LayoutMath.LayoutResult designWithNotch = LayoutMath.Compute(designAspect, 0.05f, 0f);

            float designSafeTopWorld = (designWithNotch.OrthoSize * 2f) * 0.05f;
            Assert.AreEqual(designWithNotch.OrthoSize - designSafeTopWorld, designWithNotch.Hud.yMax, Epsilon);
            Assert.Less(designWithNotch.Hud.yMax, designNoNotch.Hud.yMax);
            Assert.GreaterOrEqual(designWithNotch.Tray.yMin - designWithNotch.Board.yMax, (28f / LayoutMath.PxPerUnit) - Epsilon);
            AssertAllRectsInsideVisibleArea(designWithNotch, designAspect);
        }

        [Test]
        public void Compute_SafeBottom_DayBoosterVaBangLen()
        {
            float tallAspect = 9f / 19.5f;
            LayoutMath.LayoutResult baseline = LayoutMath.Compute(tallAspect, 0f, 0f);
            LayoutMath.LayoutResult withBottomBar = LayoutMath.Compute(tallAspect, 0f, 0.04f);

            float bottomCutWorld = (withBottomBar.OrthoSize * 2f) * 0.04f;
            Assert.AreEqual(-withBottomBar.OrthoSize + bottomCutWorld, withBottomBar.Booster.yMin, Epsilon);
            Assert.Greater(withBottomBar.Booster.yMin, baseline.Booster.yMin);
            Assert.AreEqual(baseline.Board.yMin + bottomCutWorld, withBottomBar.Board.yMin, Epsilon);
            Assert.AreEqual(baseline.Hud.yMax, withBottomBar.Hud.yMax, Epsilon);
            Assert.Greater(withBottomBar.Tray.yMin, withBottomBar.Board.yMax);
            AssertAllRectsInsideVisibleArea(withBottomBar, tallAspect);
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
                Assert.AreEqual(-30f, cam.transform.position.z, Epsilon);
                Assert.Less(Quaternion.Angle(Quaternion.Euler(45f, 0f, 0f), cam.transform.rotation), 0.01f);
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

        private static void AssertRectInside(Rect rect, float halfX, float halfZ, string regionName)
        {
            Assert.GreaterOrEqual(rect.xMin, -halfX - Epsilon, $"{regionName}.xMin vượt mép trái");
            Assert.LessOrEqual(rect.xMax, halfX + Epsilon, $"{regionName}.xMax vượt mép phải");
            Assert.GreaterOrEqual(rect.yMin, -halfZ - Epsilon, $"{regionName}.yMin vượt mép dưới");
            Assert.LessOrEqual(rect.yMax, halfZ + Epsilon, $"{regionName}.yMax vượt mép trên");
        }
    }
}
