using NUnit.Framework;

namespace SnackyGo.Game.Tests
{
    /// <summary>
    /// EditMode: kiểm thử phần tính toán thuần của <see cref="MainMenuNavigator"/> và <see cref="MenuTabBar"/>
    /// (hằng chỉ số 5 tab, kẹp chỉ số tab, tọa độ panel, giới hạn vuốt, chọn tab đích khi thả tay,
    /// thời gian trượt còn lại và chia bề rộng thanh tab).
    /// </summary>
    public class MainMenuNavigatorTests
    {
        [Test]
        public void TabConstants_KhopThuTu5TabPawShika()
        {
            Assert.AreEqual(0, MainMenuNavigator.ShopTab);
            Assert.AreEqual(1, MainMenuNavigator.RankTab);
            Assert.AreEqual(2, MainMenuNavigator.HomeTab);
            Assert.AreEqual(3, MainMenuNavigator.TeamsTab);
            Assert.AreEqual(4, MainMenuNavigator.CollectionTab);
        }

        [TestCase(-3, 5, 0)]
        [TestCase(0, 5, 0)]
        [TestCase(2, 5, 2)]
        [TestCase(4, 5, 4)]
        [TestCase(99, 5, 4)]
        [TestCase(-3, 3, 0)]
        [TestCase(0, 3, 0)]
        [TestCase(1, 3, 1)]
        [TestCase(2, 3, 2)]
        [TestCase(99, 3, 2)]
        [TestCase(0, 0, -1)]
        public void ClampTabIndex_KepDungPhamVi(int rawIndex, int tabCount, int expected)
        {
            Assert.AreEqual(expected, MainMenuNavigator.ClampTabIndex(rawIndex, tabCount));
        }

        [Test]
        public void ComputePanelX_TinhDungViTriLienKeTheoTabChon()
        {
            const float width = 1080f;
            Assert.AreEqual(-2160f, MainMenuNavigator.ComputePanelX(0, 2, width), 0.001f);
            Assert.AreEqual(-1080f, MainMenuNavigator.ComputePanelX(1, 2, width), 0.001f);
            Assert.AreEqual(0f, MainMenuNavigator.ComputePanelX(2, 2, width), 0.001f);
            Assert.AreEqual(1080f, MainMenuNavigator.ComputePanelX(3, 2, width), 0.001f);
            Assert.AreEqual(2160f, MainMenuNavigator.ComputePanelX(4, 2, width), 0.001f);
        }

        [Test]
        public void ClampSwipeOffset_ChanVuotHaiBienVaGioiHanMotPanel()
        {
            const float width = 1080f;

            // Tab đầu (0): không cho kéo dương (sang phải quá biên trái).
            Assert.AreEqual(0f, MainMenuNavigator.ClampSwipeOffset(250f, 0, 5, width), 0.001f);
            Assert.AreEqual(-500f, MainMenuNavigator.ClampSwipeOffset(-500f, 0, 5, width), 0.001f);

            // Tab cuối (4): không cho kéo âm (sang trái quá biên phải).
            Assert.AreEqual(0f, MainMenuNavigator.ClampSwipeOffset(-250f, 4, 5, width), 0.001f);
            Assert.AreEqual(500f, MainMenuNavigator.ClampSwipeOffset(500f, 4, 5, width), 0.001f);

            // Tab giữa (2): giới hạn tối đa ±panelWidth.
            Assert.AreEqual(1080f, MainMenuNavigator.ClampSwipeOffset(1800f, 2, 5, width), 0.001f);
            Assert.AreEqual(-1080f, MainMenuNavigator.ClampSwipeOffset(-1800f, 2, 5, width), 0.001f);
        }

        [Test]
        public void ResolveSwipeTarget_ChuyenTabTheoNguongKhoangCachHoacVanToc()
        {
            const float width = 1080f;
            const float threshold = 0.2f;
            const float velocityThreshold = 900f;

            // Kéo trái vượt ngưỡng khoảng cách -> sang tab 3.
            Assert.AreEqual(3, MainMenuNavigator.ResolveSwipeTarget(2, 5, -250f, 0f, width, threshold, velocityThreshold));

            // Kéo phải vượt ngưỡng khoảng cách -> sang tab 1.
            Assert.AreEqual(1, MainMenuNavigator.ResolveSwipeTarget(2, 5, 250f, 0f, width, threshold, velocityThreshold));

            // Kéo ngắn nhưng vuốt nhanh sang trái -> sang tab 3.
            Assert.AreEqual(3, MainMenuNavigator.ResolveSwipeTarget(2, 5, -50f, -1200f, width, threshold, velocityThreshold));

            // Kéo ngắn và chậm -> giữ nguyên tab 2.
            Assert.AreEqual(2, MainMenuNavigator.ResolveSwipeTarget(2, 5, -50f, -100f, width, threshold, velocityThreshold));

            // Kéo ở biên vẫn bị kẹp trong 0..4.
            Assert.AreEqual(0, MainMenuNavigator.ResolveSwipeTarget(0, 5, 300f, 1500f, width, threshold, velocityThreshold));
            Assert.AreEqual(4, MainMenuNavigator.ResolveSwipeTarget(4, 5, -300f, -1500f, width, threshold, velocityThreshold));
        }

        [Test]
        public void ComputeReleaseDuration_TiLeTheoQuangConLaiVaKepToiThieu()
        {
            const float baseDuration = 0.3f;
            const float width = 1080f;
            const float minRatio = 0.45f;

            // Đã kéo gần hết quãng đường -> kẹp về minRatio * baseDuration.
            Assert.AreEqual(baseDuration * minRatio, MainMenuNavigator.ComputeReleaseDuration(baseDuration, -950f, 2, 3, width, minRatio), 0.001f);

            // Chưa kéo gì mà nhảy sang tab kề -> đủ baseDuration.
            Assert.AreEqual(baseDuration, MainMenuNavigator.ComputeReleaseDuration(baseDuration, 0f, 2, 3, width, minRatio), 0.001f);
        }

        [Test]
        public void ComputeTabSlot_5Tab_TongChieuRongKhopVaTabChonRongHon()
        {
            const float totalWidth = 1080f;
            const float selectedWidth = 300f;

            MenuTabBar.ComputeTabSlot(0, 2, 5, totalWidth, selectedWidth, out float x0, out float w0);
            MenuTabBar.ComputeTabSlot(1, 2, 5, totalWidth, selectedWidth, out float x1, out float w1);
            MenuTabBar.ComputeTabSlot(2, 2, 5, totalWidth, selectedWidth, out float x2, out float w2);
            MenuTabBar.ComputeTabSlot(3, 2, 5, totalWidth, selectedWidth, out float x3, out float w3);
            MenuTabBar.ComputeTabSlot(4, 2, 5, totalWidth, selectedWidth, out float x4, out float w4);

            Assert.AreEqual(195f, w0, 0.001f);
            Assert.AreEqual(195f, w1, 0.001f);
            Assert.AreEqual(300f, w2, 0.001f);
            Assert.AreEqual(195f, w3, 0.001f);
            Assert.AreEqual(195f, w4, 0.001f);
            Assert.AreEqual(totalWidth, w0 + w1 + w2 + w3 + w4, 0.001f);

            // Tab giữa (Home = 2) chọn -> tâm nằm đúng giữa thanh (x = 0), các tab hai bên đối xứng.
            Assert.AreEqual(0f, x2, 0.001f);
            Assert.AreEqual(-x0, x4, 0.001f);
            Assert.AreEqual(-x1, x3, 0.001f);
            Assert.Less(x0, x1);
            Assert.Less(x1, x2);
            Assert.Less(x2, x3);
            Assert.Less(x3, x4);
        }
    }
}
