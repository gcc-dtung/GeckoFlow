using System;
using System.Collections.Generic;
using NUnit.Framework;

namespace GeckoGo.Features.Gameplay.Tests
{
    /// <summary>
    /// EditMode: kiểm thử model khay chờ tắc kè (<see cref="TrayModel"/> và <see cref="TraySlot"/>).
    /// Chạy: Window → General → Test Runner → EditMode (lọc assembly GeckoGo.Tests).
    /// </summary>
    public class TrayModelTests
    {
        [Test]
        public void TryPush_VaoOTrongBenTraiNhat_VaDayO5OMacDinh()
        {
            TrayModel tray = new TrayModel();

            Assert.AreEqual(TrayModel.MaxSlots, tray.Slots.Count);
            Assert.AreEqual(TrayModel.DefaultUnlocked, tray.UnlockedCount);
            Assert.IsTrue(tray.IsEmpty);
            Assert.IsTrue(tray.HasSpace);
            Assert.IsFalse(tray.IsFull);

            // Đưa lần lượt 5 tắc kè vào các ô 0..4.
            for (int i = 0; i < 5; i++)
            {
                Assert.IsTrue(tray.TryPush(i, 10 + i, 100 + i, out int slotIndex));
                Assert.AreEqual(i, slotIndex);
                TraySlot slot = tray.Slots[i];
                Assert.IsTrue(slot.IsOccupied);
                Assert.AreEqual(i, slot.Color);
                Assert.AreEqual(100 + i, slot.GeckoId);
                Assert.AreEqual(10 + i, slot.Value);
                Assert.AreEqual(10 + i, slot.Remaining);
                Assert.AreEqual(10 + i, slot.Shown);
            }

            Assert.IsFalse(tray.IsEmpty);
            Assert.IsFalse(tray.HasSpace);
            Assert.IsTrue(tray.IsFull);

            // Khi đã đầy 5 ô mở khóa thì không thể đẩy thêm.
            Assert.IsFalse(tray.TryPush(6, 8, 999, out int failedSlot));
            Assert.AreEqual(-1, failedSlot);

            // Dọn ô 1 và ô 3 -> lần đẩy kế phải điền vào ô trống bên trái nhất là ô 1, rồi mới tới ô 3.
            tray.Clear(3);
            tray.Clear(1);
            Assert.IsTrue(tray.HasSpace);
            Assert.IsFalse(tray.IsFull);

            Assert.IsTrue(tray.TryPush(4, 20, 201, out int refill1));
            Assert.AreEqual(1, refill1);
            Assert.IsTrue(tray.TryPush(5, 15, 202, out int refill2));
            Assert.AreEqual(3, refill2);
            Assert.IsTrue(tray.IsFull);
        }

        [Test]
        public void UnlockSlot_MoToiDa7O_VaChoPhepDayVaoOMoiMo()
        {
            TrayModel tray = new TrayModel();

            for (int i = 0; i < 5; i++)
            {
                Assert.IsTrue(tray.TryPush(0, 5, i, out _));
            }

            Assert.IsTrue(tray.IsFull);

            // Mở ô thứ 6 (chỉ số 5).
            Assert.IsTrue(tray.UnlockSlot());
            Assert.AreEqual(6, tray.UnlockedCount);
            Assert.IsTrue(tray.HasSpace);
            Assert.IsFalse(tray.IsFull);
            Assert.IsTrue(tray.TryPush(1, 7, 50, out int slot5));
            Assert.AreEqual(5, slot5);
            Assert.IsTrue(tray.IsFull);

            // Mở ô thứ 7 (chỉ số 6).
            Assert.IsTrue(tray.UnlockSlot());
            Assert.AreEqual(7, tray.UnlockedCount);
            Assert.IsTrue(tray.TryPush(2, 9, 60, out int slot6));
            Assert.AreEqual(6, slot6);
            Assert.IsTrue(tray.IsFull);

            // Đã chạm trần MaxSlots = 7 -> UnlockSlot trả về false.
            Assert.IsFalse(tray.UnlockSlot());
            Assert.AreEqual(TrayModel.MaxSlots, tray.UnlockedCount);
        }

        [Test]
        public void BoDem_ConsumeRemainingVaReturnShown_KepTai0VaDocLapNhau()
        {
            TrayModel tray = new TrayModel();
            Assert.IsTrue(tray.TryPush(2, 6, 7, out int slot));

            tray.ConsumeRemaining(slot, 2);
            Assert.AreEqual(4, tray.Slots[slot].Remaining);
            Assert.AreEqual(6, tray.Slots[slot].Shown, "ConsumeRemaining không làm đổi Shown");
            Assert.AreEqual(6, tray.Slots[slot].Value);

            tray.ReturnShown(slot, 1);
            Assert.AreEqual(4, tray.Slots[slot].Remaining, "ReturnShown không làm đổi Remaining");
            Assert.AreEqual(5, tray.Slots[slot].Shown);

            // Trừ vượt quá giá trị hiện tại -> kẹp đúng tại 0.
            tray.ConsumeRemaining(slot, 99);
            Assert.AreEqual(0, tray.Slots[slot].Remaining);
            tray.ReturnShown(slot, 99);
            Assert.AreEqual(0, tray.Slots[slot].Shown);

            // Số âm hoặc 0 không làm thay đổi bộ đếm.
            tray.ConsumeRemaining(slot, 0);
            tray.ConsumeRemaining(slot, -3);
            tray.ReturnShown(slot, 0);
            tray.ReturnShown(slot, -3);
            Assert.AreEqual(0, tray.Slots[slot].Remaining);
            Assert.AreEqual(0, tray.Slots[slot].Shown);
        }

        [Test]
        public void SuKien_PhatDungKhiDienDoiVaDonO_VaKhongPhatKhiKhongDoi()
        {
            TrayModel tray = new TrayModel();
            List<int> filled = new List<int>();
            List<int> changed = new List<int>();
            List<int> cleared = new List<int>();

            tray.SlotFilled += idx =>
            {
                filled.Add(idx);
            };
            tray.SlotChanged += idx =>
            {
                changed.Add(idx);
            };
            tray.SlotCleared += idx =>
            {
                cleared.Add(idx);
            };

            Assert.IsTrue(tray.TryPush(3, 4, 11, out int slot));
            Assert.AreEqual(1, filled.Count);
            Assert.AreEqual(slot, filled[0]);

            tray.ConsumeRemaining(slot, 4);
            tray.ConsumeRemaining(slot, 1); // Đã bằng 0 nên không phát lại SlotChanged.
            tray.ReturnShown(slot, 2);
            tray.ReturnShown(slot, 0);      // count = 0 không phát SlotChanged.

            Assert.AreEqual(2, changed.Count);
            Assert.AreEqual(slot, changed[0]);
            Assert.AreEqual(slot, changed[1]);

            tray.Clear(slot);
            tray.Clear(slot); // Đã trống nên không phát lại SlotCleared.
            Assert.AreEqual(1, cleared.Count);
            Assert.AreEqual(slot, cleared[0]);

            // Ô sau khi Clear trở về trạng thái trống hoàn toàn.
            TraySlot clearedSlot = tray.Slots[slot];
            Assert.IsFalse(clearedSlot.IsOccupied);
            Assert.AreEqual(-1, clearedSlot.Color);
            Assert.AreEqual(-1, clearedSlot.GeckoId);
            Assert.AreEqual(0, clearedSlot.Value);
            Assert.AreEqual(0, clearedSlot.Remaining);
            Assert.AreEqual(0, clearedSlot.Shown);
            Assert.IsTrue(tray.IsEmpty);
        }

        [Test]
        public void Clone_DocLapVoiBanGocVaKhongSaoChepSuKien()
        {
            TrayModel original = new TrayModel(5);
            Assert.IsTrue(original.TryPush(1, 10, 42, out int slot0));
            original.ConsumeRemaining(slot0, 3);
            original.ReturnShown(slot0, 1);

            int originalEvents = 0;
            original.SlotFilled += _ =>
            {
                originalEvents++;
            };
            original.SlotChanged += _ =>
            {
                originalEvents++;
            };
            original.SlotCleared += _ =>
            {
                originalEvents++;
            };

            TrayModel clone = original.Clone();
            Assert.AreEqual(original.UnlockedCount, clone.UnlockedCount);
            Assert.AreEqual(1, clone.Slots[0].Color);
            Assert.AreEqual(42, clone.Slots[0].GeckoId);
            Assert.AreEqual(10, clone.Slots[0].Value);
            Assert.AreEqual(7, clone.Slots[0].Remaining);
            Assert.AreEqual(9, clone.Slots[0].Shown);

            // Thay đổi trên bản sao không ảnh hưởng bản gốc và không kích hoạt sự kiện bản gốc.
            clone.UnlockSlot();
            clone.ConsumeRemaining(0, 7);
            clone.Clear(0);
            Assert.IsTrue(clone.TryPush(4, 25, 99, out _));

            Assert.AreEqual(0, originalEvents);
            Assert.AreEqual(5, original.UnlockedCount);
            Assert.IsTrue(original.Slots[0].IsOccupied);
            Assert.AreEqual(1, original.Slots[0].Color);
            Assert.AreEqual(42, original.Slots[0].GeckoId);
            Assert.AreEqual(7, original.Slots[0].Remaining);
            Assert.AreEqual(9, original.Slots[0].Shown);
        }

        [Test]
        public void ThamSoNgoaiBien_NemArgumentOutOfRangeException()
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => new TrayModel(-1));
            Assert.Throws<ArgumentOutOfRangeException>(() => new TrayModel(TrayModel.MaxSlots + 1));

            TrayModel tray = new TrayModel();
            Assert.Throws<ArgumentOutOfRangeException>(() => tray.ConsumeRemaining(-1, 1));
            Assert.Throws<ArgumentOutOfRangeException>(() => tray.ConsumeRemaining(TrayModel.MaxSlots, 1));
            Assert.Throws<ArgumentOutOfRangeException>(() => tray.ReturnShown(-1, 1));
            Assert.Throws<ArgumentOutOfRangeException>(() => tray.ReturnShown(TrayModel.MaxSlots, 1));
            Assert.Throws<ArgumentOutOfRangeException>(() => tray.Clear(-1));
            Assert.Throws<ArgumentOutOfRangeException>(() => tray.Clear(TrayModel.MaxSlots));
        }
    }
}
