using NUnit.Framework;

namespace SnackyGo.Features.Gameplay.Tests
{
    /// <summary>
    /// EditMode: kiểm thử ăn pixel tức thời trên khay cho solver (<see cref="TrayResolver"/>).
    /// Chạy: Window → General → Test Runner → EditMode (lọc assembly SnackyGo.Tests).
    /// </summary>
    public class TrayResolverTests
    {
        private static PictureModel BuildPicture(params string[] rows)
        {
            int height = rows.Length;
            int width = rows[0].Length;
            int[] colors = new int[width * height];

            for (int r = 0; r < height; r++)
            {
                for (int c = 0; c < width; c++)
                {
                    char ch = rows[r][c];
                    colors[r * width + c] = ch == '.' ? PictureModel.Empty : ch - 'A';
                }
            }

            return new PictureModel(width, height, colors);
        }

        [Test]
        public void ResolveInstant_AnTheoTungLop_MoMauBenTrongVaDonHetO()
        {
            // Lớp ngoài A bọc lớp B, lớp B bọc lớp C.
            // Đưa vào khay theo thứ tự ngược (C ở ô 0, B ở ô 1, A ở ô 2) để kiểm chứng lặp nhiều lượt.
            PictureModel picture = BuildPicture(
                "CC",
                "BB",
                "AA"
            );
            TrayModel tray = new TrayModel();
            Assert.IsTrue(tray.TryPush(2, 2, 10, out int slotC));
            Assert.IsTrue(tray.TryPush(1, 2, 11, out int slotB));
            Assert.IsTrue(tray.TryPush(0, 2, 12, out int slotA));

            int eaten = TrayResolver.ResolveInstant(picture, tray);

            Assert.AreEqual(6, eaten);
            Assert.AreEqual(0, picture.PixelsLeft);
            Assert.IsTrue(tray.IsEmpty);
            Assert.IsFalse(tray.Slots[slotC].IsOccupied);
            Assert.IsFalse(tray.Slots[slotB].IsOccupied);
            Assert.IsFalse(tray.Slots[slotA].IsOccupied);
        }

        [Test]
        public void ResolveInstant_ConDuRemaining_GiuOChuaAnHetVaGiamDungRemainingShown()
        {
            // Tranh chỉ có 2 pixel A lộ ra, B bị chặn vì chỉ có 1 ô B ở trên không lộ khi A chưa ăn hết?
            // Ở đây: hàng đáy AA (2 pixel A), hàng trên CC (2 pixel C). Khay có A(value 5) và B(value 3).
            PictureModel picture = BuildPicture(
                "CC",
                "AA"
            );
            TrayModel tray = new TrayModel();
            Assert.IsTrue(tray.TryPush(0, 5, 1, out int slotA));
            Assert.IsTrue(tray.TryPush(1, 3, 2, out int slotB));

            int eaten = TrayResolver.ResolveInstant(picture, tray);

            Assert.AreEqual(2, eaten);
            Assert.AreEqual(2, picture.PixelsLeft);

            // A chỉ ăn được 2/5 -> còn Remaining = 3, Shown = 3, vẫn chiếm ô.
            Assert.IsTrue(tray.Slots[slotA].IsOccupied);
            Assert.AreEqual(3, tray.Slots[slotA].Remaining);
            Assert.AreEqual(3, tray.Slots[slotA].Shown);

            // B không có pixel nào -> giữ nguyên.
            Assert.IsTrue(tray.Slots[slotB].IsOccupied);
            Assert.AreEqual(3, tray.Slots[slotB].Remaining);
            Assert.AreEqual(3, tray.Slots[slotB].Shown);
        }

        [Test]
        public void ResolveInstant_HaiConCungMau_ConThuNhatAnXongDonOConThuHaiAnTiep()
        {
            PictureModel picture = BuildPicture(
                "AAA",
                "AAA"
            );
            TrayModel tray = new TrayModel();
            Assert.IsTrue(tray.TryPush(0, 2, 1, out int slot0));
            Assert.IsTrue(tray.TryPush(0, 4, 2, out int slot1));

            int eaten = TrayResolver.ResolveInstant(picture, tray);

            Assert.AreEqual(6, eaten);
            Assert.AreEqual(0, picture.PixelsLeft);
            Assert.IsFalse(tray.Slots[slot0].IsOccupied);
            Assert.IsFalse(tray.Slots[slot1].IsOccupied);
            Assert.IsTrue(tray.IsEmpty);
        }

        [Test]
        public void ResolveInstant_KhongCoPixelLoCungMau_TraVe0VaKhongDoiKhay()
        {
            PictureModel picture = BuildPicture(
                "AAA",
                "ABA",
                "AAA"
            );
            TrayModel tray = new TrayModel();
            Assert.IsTrue(tray.TryPush(1, 2, 1, out int slot));

            int eaten = TrayResolver.ResolveInstant(picture, tray);

            Assert.AreEqual(0, eaten);
            Assert.AreEqual(9, picture.PixelsLeft);
            Assert.IsTrue(tray.Slots[slot].IsOccupied);
            Assert.AreEqual(2, tray.Slots[slot].Remaining);
            Assert.AreEqual(2, tray.Slots[slot].Shown);
        }
    }
}
