using System;
using System.Collections.Generic;
using NUnit.Framework;

namespace GeckoGo.Features.Gameplay.Tests
{
    /// <summary>
    /// EditMode: kiểm thử mô phỏng tắc kè ăn pixel (<see cref="WormSim"/>, <see cref="Worm"/>, <see cref="WormConfig"/>).
    /// Chạy: Window → General → Test Runner → EditMode (lọc assembly GeckoGo.Tests).
    /// </summary>
    public class WormSimTests
    {
        private const float FixedDt = 1f / 60f;

        /// <summary>
        /// Tạo <see cref="PictureModel"/> từ các dòng ký tự: '.' là ô trống, chữ cái 'A'..'Z' ánh xạ thành 0..25.
        /// </summary>
        private static PictureModel BuildPicture(params string[] rows)
        {
            int height = rows.Length;
            int width = rows[0].Length;
            int[] colors = new int[width * height];

            for (int r = 0; r < height; r++)
            {
                string row = rows[r];
                for (int c = 0; c < width; c++)
                {
                    char ch = row[c];
                    colors[r * width + c] = ch == '.' ? PictureModel.Empty : ch - 'A';
                }
            }

            return new PictureModel(width, height, colors);
        }

        private static void StepSeconds(WormSim sim, float seconds, Action onAfterTick = null)
        {
            int steps = (int)Math.Ceiling(seconds / FixedDt);
            for (int i = 0; i < steps; i++)
            {
                sim.Tick(FixedDt);
                onAfterTick?.Invoke();
            }
        }

        private static bool StepUntil(WormSim sim, float maxSeconds, Func<bool> stopCondition, Action onAfterTick = null)
        {
            int maxSteps = (int)Math.Ceiling(maxSeconds / FixedDt);
            for (int i = 0; i < maxSteps; i++)
            {
                sim.Tick(FixedDt);
                onAfterTick?.Invoke();
                if (stopCondition())
                {
                    return true;
                }
            }

            return stopCondition();
        }

        [Test]
        public void KhongChuiRa_KhiChuaCoPixelCungMauLo()
        {
            // Màu A bị bọc phía trên hàng B nên chưa lộ (GDD 4.1 luật 1).
            PictureModel pic = BuildPicture(
                "AAAAA",
                "BBBBB"
            );
            TrayModel tray = new TrayModel();
            Assert.IsTrue(tray.TryPush(0, 5, 1, out int slotIndex));

            WormSim sim = new WormSim(pic, tray);
            int ateEvents = 0;
            int returnEvents = 0;
            sim.WormAte += (_, __) =>
            {
                ateEvents++;
            };
            sim.WormReturned += _ =>
            {
                returnEvents++;
            };

            StepSeconds(sim, 2f, () =>
            {
                Worm w = sim.Worms[slotIndex];
                Assert.AreEqual(WormState.Home, w.State, "Chưa có pixel cùng màu lộ thì không được chui ra");
                Assert.AreEqual(0, w.Body.Count);
                Assert.AreEqual(0, w.PrevBody.Count);
                Assert.IsFalse(sim.IsBusy);
            });

            Assert.AreEqual(0, ateEvents);
            Assert.AreEqual(0, returnEvents);
            Assert.AreEqual(10, pic.PixelsLeft);
            Assert.AreEqual(5, tray.Slots[slotIndex].Remaining);
            Assert.AreEqual(5, tray.Slots[slotIndex].Shown);
            Assert.AreEqual(0, sim.Worms[slotIndex].Order);
        }

        [Test]
        public void MotCon_AnHetPixelLo_VeKhayVaXoaO()
        {
            PictureModel pic = BuildPicture(
                "BBBBB",
                "AAAAA"
            );
            TrayModel tray = new TrayModel();
            Assert.IsTrue(tray.TryPush(0, 5, 10, out int slotIndex));

            WormSim sim = new WormSim(pic, tray);
            int initialPixels = pic.PixelsLeft;
            int ateCount = 0;
            int returnedSlot = -1;
            sim.WormAte += (s, _) =>
            {
                Assert.AreEqual(slotIndex, s);
                ateCount++;
            };
            sim.WormReturned += s =>
            {
                returnedSlot = s;
            };

            bool finished = StepUntil(sim, 10f, () => !tray.Slots[slotIndex].IsOccupied && !sim.IsBusy);

            Assert.IsTrue(finished, "Tắc kè phải ăn xong, quay về và xóa ô khay trong giới hạn thời gian");
            Assert.AreEqual(5, ateCount);
            Assert.AreEqual(slotIndex, returnedSlot);
            Assert.AreEqual(initialPixels - 5, pic.PixelsLeft);
            Assert.IsTrue(tray.IsEmpty);
            Assert.AreEqual(WormState.Home, sim.Worms[slotIndex].State);
            Assert.AreEqual(0, sim.Worms[slotIndex].Body.Count);
            Assert.AreEqual(0, sim.Worms[slotIndex].Eaten);
            Assert.Greater(sim.Worms[slotIndex].Order, 0, "Order phải tăng khi rời khay và ăn pixel");
        }

        [Test]
        public void SoHienThi_ChiGiamKhiDotChuiVeKhay_VaVe0ChinhXac()
        {
            // Dùng 24 pixel > MaxVisibleSegments (18) để kiểm cả luật giữ số hiển thị lẫn chia đều số đốt.
            PictureModel pic = BuildPicture(
                "AAAAAA",
                "AAAAAA",
                "AAAAAA",
                "AAAAAA"
            );
            TrayModel tray = new TrayModel();
            const int value = 24;
            Assert.IsTrue(tray.TryPush(0, value, 1, out int slotIndex));

            WormConfig config = new WormConfig();
            WormSim sim = new WormSim(pic, tray, config);

            bool sawRemainingDropWhileShownUnchanged = false;
            bool sawInDecreasingShown = false;
            int maxObservedBody = 0;
            int lastShown = value;

            bool finished = StepUntil(sim, 20f, () => !tray.Slots[slotIndex].IsOccupied && !sim.IsBusy, () =>
            {
                Worm w = sim.Worms[slotIndex];
                TraySlot s = tray.Slots[slotIndex];

                Assert.AreEqual(w.Body.Count, w.PrevBody.Count, "PrevBody và Body phải luôn cùng độ dài");
                Assert.GreaterOrEqual(w.StepProgress, 0f);
                Assert.LessOrEqual(w.StepProgress, 1f);

                if (w.Body.Count > maxObservedBody)
                {
                    maxObservedBody = w.Body.Count;
                }

                if (w.State == WormState.Seek || w.State == WormState.Back)
                {
                    Assert.AreEqual(value, s.Shown, "Khi đang bò trên tranh, Shown không được giảm");
                    if (s.Remaining < value)
                    {
                        sawRemainingDropWhileShownUnchanged = true;
                    }
                }
                else if (w.State == WormState.In)
                {
                    Assert.LessOrEqual(s.Shown, lastShown, "Shown chỉ được giảm dần khi đốt chui về khay");
                    if (s.Shown < lastShown)
                    {
                        sawInDecreasingShown = true;
                    }

                    lastShown = s.Shown;
                }
            });

            Assert.IsTrue(finished, "Tắc kè ăn 24 pixel phải hoàn tất và xóa ô khay");
            Assert.IsTrue(sawRemainingDropWhileShownUnchanged, "Phải ghi nhận lúc Remaining giảm mà Shown giữ nguyên");
            Assert.IsTrue(sawInDecreasingShown, "Shown phải giảm trong trạng thái In");
            Assert.LessOrEqual(maxObservedBody, config.MaxVisibleSegments, "Thân hiển thị không vượt MaxVisibleSegments");
            Assert.AreEqual(0, pic.PixelsLeft);
            Assert.AreEqual(0, tray.Slots[slotIndex].Shown);
            Assert.AreEqual(0, tray.Slots[slotIndex].Remaining);
            Assert.IsFalse(tray.Slots[slotIndex].IsOccupied);
        }

        [Test]
        public void HaiConCungMau_KhongAnTrungPixel_VaCaHaiHoanThanh()
        {
            PictureModel pic = BuildPicture(
                "AAAAAA",
                "AAAAAA"
            );
            TrayModel tray = new TrayModel();
            Assert.IsTrue(tray.TryPush(0, 6, 1, out int slot0));
            Assert.IsTrue(tray.TryPush(0, 6, 2, out int slot1));

            WormSim sim = new WormSim(pic, tray);
            HashSet<Cell> eatenCells = new HashSet<Cell>();
            int ateBy0 = 0;
            int ateBy1 = 0;

            sim.WormAte += (s, cell) =>
            {
                Assert.IsTrue(eatenCells.Add(cell), $"Pixel {cell} không được bị ăn hai lần");
                if (s == slot0)
                {
                    ateBy0++;
                }
                else if (s == slot1)
                {
                    ateBy1++;
                }
            };

            bool finished = StepUntil(sim, 15f, () => tray.IsEmpty && !sim.IsBusy, () =>
            {
                Worm w0 = sim.Worms[slot0];
                Worm w1 = sim.Worms[slot1];
                if (w0.HasTarget && w1.HasTarget)
                {
                    Assert.AreNotEqual(w0.Target, w1.Target, "Hai con cùng màu không được giữ chỗ chung một pixel");
                }
            });

            Assert.IsTrue(finished, "Cả hai con cùng màu phải ăn xong và về khay");
            Assert.AreEqual(12, eatenCells.Count);
            Assert.AreEqual(6, ateBy0);
            Assert.AreEqual(6, ateBy1);
            Assert.AreEqual(0, pic.PixelsLeft);
            Assert.IsTrue(tray.IsEmpty);
        }

        [Test]
        public void HaiConKhacMau_CatDuongNhau_KhongBiKet()
        {
            // Hàng đáy có màu B bên trái (cột 0..2), tường màu C ở giữa, màu A bên phải (cột 7..9).
            // Con màu A ở ô khay 0 (cửa bên trái), con màu B ở ô khay 4 (cửa bên phải) -> bắt buộc đi ngược chiều qua hành lang 1 hàng.
            PictureModel pic = BuildPicture(
                "CCCCCCCCCC",
                "BBBCCCCAAA"
            );
            TrayModel tray = new TrayModel();
            // Ô 0 = A (cần ăn bên phải), ô 1..3 = D (chưa có trên tranh -> nằm yên), ô 4 = B (cần ăn bên trái).
            Assert.IsTrue(tray.TryPush(0, 3, 1, out int slotA));
            Assert.IsTrue(tray.TryPush(3, 1, 2, out _));
            Assert.IsTrue(tray.TryPush(3, 1, 3, out _));
            Assert.IsTrue(tray.TryPush(3, 1, 4, out _));
            Assert.IsTrue(tray.TryPush(1, 3, 5, out int slotB));

            WormSim sim = new WormSim(pic, tray);
            int initialPixels = pic.PixelsLeft;

            bool finished = StepUntil(
                sim,
                15f,
                () => !tray.Slots[slotA].IsOccupied && !tray.Slots[slotB].IsOccupied && !sim.IsBusy);

            Assert.IsTrue(finished, "Hai con cắt đường nhau trong hành lang hẹp không được kẹt deadlock");
            Assert.AreEqual(initialPixels - 6, pic.PixelsLeft);
            Assert.IsFalse(tray.Slots[slotA].IsOccupied);
            Assert.IsFalse(tray.Slots[slotB].IsOccupied);
        }

        [Test]
        public void DauTacKe_Di4HuongLienKe_VaKhongDiLuiTruKhiQuayDauTrongKhe()
        {
            // Khe dọc rộng 1 ô ở cột 2: con màu A đi sâu lên (0,2), ăn hết rồi buộc phải quay đầu đè chính thân mình để ra.
            PictureModel pic = BuildPicture(
                "BBABB",
                "BBABB",
                "BBABB",
                "BBABB"
            );
            TrayModel tray = new TrayModel();
            Assert.IsTrue(tray.TryPush(0, 4, 1, out int slotIndex));

            WormSim sim = new WormSim(pic, tray);
            bool hasPrevHead = false;
            Cell prevHead = default;
            bool hasPrevPrevHead = false;
            Cell prevPrevHead = default;
            List<Cell> prevBodySnapshot = new List<Cell>();

            bool finished = StepUntil(sim, 10f, () => !tray.Slots[slotIndex].IsOccupied && !sim.IsBusy, () =>
            {
                Worm w = sim.Worms[slotIndex];
                if (w.Body.Count == 0)
                {
                    hasPrevHead = false;
                    hasPrevPrevHead = false;
                    prevBodySnapshot.Clear();
                    return;
                }

                Cell head = w.Body[0];
                if (hasPrevHead && head != prevHead)
                {
                    int manhattan = Math.Abs(head.R - prevHead.R) + Math.Abs(head.C - prevHead.C);
                    Assert.AreEqual(1, manhattan, $"Đầu phải bước tới ô kề 4 hướng: {prevHead} -> {head}");

                    if (hasPrevPrevHead && head == prevPrevHead)
                    {
                        bool wasOwnBody = false;
                        for (int k = 1; k < prevBodySnapshot.Count; k++)
                        {
                            if (prevBodySnapshot[k] == head)
                            {
                                wasOwnBody = true;
                                break;
                            }
                        }

                        Assert.IsTrue(wasOwnBody, "Chỉ được bước lại ô vừa rời khi quay đầu đè lên chính thân mình");
                    }

                    prevPrevHead = prevHead;
                    hasPrevPrevHead = true;
                }

                if (!hasPrevHead || head != prevHead)
                {
                    prevHead = head;
                    hasPrevHead = true;
                }

                prevBodySnapshot.Clear();
                for (int k = 0; k < w.Body.Count; k++)
                {
                    prevBodySnapshot.Add(w.Body[k]);
                }
            });

            Assert.IsTrue(finished, "Tắc kè phải ăn sâu vào khe 1 ô rồi quay đầu về khay thành công");
            Assert.IsTrue(tray.IsEmpty);
        }

        [Test]
        public void ConSoNhungHetPixelLo_VeNhaCho_AnMauKhacMoDuongThiRaTiep()
        {
            // Hàng đáy chỉ lộ 1 ô A tại (2,0); hai ô A còn lại ở hàng 0 bị lớp B chặn.
            PictureModel pic = BuildPicture(
                "AA.",
                "BBB",
                "A.."
            );
            TrayModel tray = new TrayModel();
            Assert.IsTrue(tray.TryPush(0, 3, 1, out int slotIndex));

            WormSim sim = new WormSim(pic, tray);

            // Đợi chuyến đầu ăn xong (2,0) và quay về nhà chờ.
            bool returnedFirstTrip = StepUntil(
                sim,
                10f,
                () => tray.Slots[slotIndex].Remaining == 2
                    && tray.Slots[slotIndex].Shown == 2
                    && sim.Worms[slotIndex].State == WormState.Home
                    && !sim.IsBusy);

            Assert.IsTrue(returnedFirstTrip, "Sau khi ăn hết pixel lộ hiện có, tắc kè phải về nhà nằm chờ");
            Assert.IsTrue(tray.Slots[slotIndex].IsOccupied, "Còn Remaining > 0 nên không được xóa ô khay");

            int orderAfterFirstTrip = sim.Worms[slotIndex].Order;

            // Khi chưa mở đường, tiếp tục tick 1 giây vẫn phải nằm yên ở nhà.
            StepSeconds(sim, 1f, () =>
            {
                Assert.AreEqual(WormState.Home, sim.Worms[slotIndex].State);
            });

            // Ăn thủ công một pixel B tại (1,0) để thông đường lên hai pixel A ở hàng 0.
            Assert.IsTrue(pic.EatPixel(1, 0));

            bool finished = StepUntil(sim, 10f, () => !tray.Slots[slotIndex].IsOccupied && !sim.IsBusy);

            Assert.IsTrue(finished, "Sau khi màu khác bị ăn mở đường, tắc kè phải tự chui ra ăn nốt và xóa ô khay");
            Assert.AreEqual(0, tray.Slots[slotIndex].Remaining);
            Assert.AreEqual(0, tray.Slots[slotIndex].Shown);
            Assert.Greater(sim.Worms[slotIndex].Order, orderAfterFirstTrip);
            Assert.AreEqual(2, pic.PixelsLeft, "Chỉ còn lại 2 pixel B chưa bị ăn");
        }

        [TestCase(21)]
        [TestCase(27)]
        [TestCase(30)]
        public void DoorColumn_TrongBienHopLe_VaDoiXungChoMoiBeRong(int pictureWidth)
        {
            int prevCol = -1;
            for (int slot = 0; slot < TrayModel.MaxSlots; slot++)
            {
                int col = WormSim.DoorColumn(slot, pictureWidth);
                Assert.GreaterOrEqual(col, 0, $"Slot {slot} vượt biên trái với width={pictureWidth}");
                Assert.Less(col, pictureWidth, $"Slot {slot} vượt biên phải với width={pictureWidth}");
                Assert.GreaterOrEqual(col, prevCol, "Cột cửa phải không giảm dần từ trái sang phải");
                prevCol = col;
            }

            // Hai ô ngoài cùng đối xứng qua tâm tranh.
            int first = WormSim.DoorColumn(0, pictureWidth);
            int last = WormSim.DoorColumn(TrayModel.MaxSlots - 1, pictureWidth);
            Assert.AreEqual(pictureWidth - 1, first + last, "Cột cửa hai ô ngoài cùng phải đối xứng");
        }
    }
}
