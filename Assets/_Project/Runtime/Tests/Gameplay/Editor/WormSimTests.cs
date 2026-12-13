using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;

namespace SnackyGo.Features.Gameplay.Tests
{
    /// <summary>
    /// EditMode: kiểm thử mô phỏng tắc kè ăn pixel (<see cref="WormSim"/>, <see cref="Worm"/>, <see cref="WormConfig"/>).
    /// Chạy: Window → General → Test Runner → EditMode (lọc assembly SnackyGo.Tests).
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
            // Màu A bị bọc kín hoàn toàn bên trong viền B nên chưa lộ.
            PictureModel pic = BuildPicture(
                "BBBBB",
                "BAAAB",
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
            Assert.AreEqual(15, pic.PixelsLeft);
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
            int enteringCount = 0;
            int bodyAtEntry = -1;
            sim.WormAte += (s, _) =>
            {
                Assert.AreEqual(slotIndex, s);
                ateCount++;
            };
            sim.WormSegmentEnteringTray += (s, segment) =>
            {
                Assert.AreEqual(slotIndex, s);
                Assert.AreEqual(-1, returnedSlot, "Mỗi đốt chui vào khay phải phát trước khi chui hết");
                Assert.AreEqual(enteringCount, segment, "Thứ tự đốt tăng dần từ 0 (đầu)");
                if (segment == 0)
                {
                    bodyAtEntry = sim.Worms[slotIndex].Body.Count;
                }

                enteringCount++;
            };
            sim.WormReturned += s =>
            {
                returnedSlot = s;
            };

            bool finished = StepUntil(sim, 10f, () => !tray.Slots[slotIndex].IsOccupied && !sim.IsBusy);

            Assert.IsTrue(finished, "Tắc kè phải ăn xong, quay về và xóa ô khay trong giới hạn thời gian");
            Assert.AreEqual(5, ateCount);
            Assert.Greater(bodyAtEntry, 1);
            Assert.AreEqual(bodyAtEntry, enteringCount, "Bò về khay phải phát đúng 1 lần cho mỗi đốt");
            Assert.AreEqual(slotIndex, returnedSlot);
            Assert.AreEqual(initialPixels - 5, pic.PixelsLeft);
            Assert.IsTrue(tray.IsEmpty);
            Assert.AreEqual(WormState.Home, sim.Worms[slotIndex].State);
            Assert.AreEqual(0, sim.Worms[slotIndex].Body.Count);
            Assert.AreEqual(0, sim.Worms[slotIndex].Eaten);
            Assert.Greater(sim.Worms[slotIndex].Order, 0, "Order phải tăng khi rời khay và ăn pixel");
        }

        [Test]
        public void UuTienVienNgoai_DuPixelVongTrongGanHon()
        {
            // (2,4) ở vòng 2 nằm sát đường vào; (0,0) ở góc mép, xa hơn: phải ăn góc mép trước.
            PictureModel pic = BuildPicture(
                "A........",
                ".........",
                "....A....",
                ".........",
                "........."
            );
            TrayModel tray = new TrayModel();
            Assert.IsTrue(tray.TryPush(0, 2, 1, out int slotIndex));

            WormSim sim = new WormSim(pic, tray);
            List<Cell> eaten = new List<Cell>();
            sim.WormAte += (_, cell) => eaten.Add(cell);

            Assert.IsTrue(StepUntil(sim, 10f, () => !tray.Slots[slotIndex].IsOccupied && !sim.IsBusy));
            Assert.AreEqual(2, eaten.Count);
            Assert.AreEqual(new Cell(0, 0), eaten[0], "Pixel vòng ngoài phải được ăn trước pixel vòng trong");
        }

        [Test]
        public void ChonOAn_LuonHetLopNgoaiTruoc_KhongDungVaoLopTrong()
        {
            // Lớp ngoài = mép khung (14 ô), lớp trong = (1,1)..(1,4). Con ăn 6 chỉ được ăn ô trên mép khung.
            PictureModel pic = BuildPicture(
                "AAAAAA",
                "AAAAAA",
                "AAAAAA"
            );
            TrayModel tray = new TrayModel();
            Assert.IsTrue(tray.TryPush(0, 6, 1, out int slot));
            WormSim sim = new WormSim(pic, tray);

            Assert.IsTrue(StepUntil(sim, 30f, () => !tray.Slots[slot].IsOccupied && !sim.IsBusy));
            Assert.AreEqual(12, pic.PixelsLeft);
            for (int c = 1; c < 5; c++)
            {
                Assert.AreNotEqual(PictureModel.Empty, pic.ColorAt(1, c), $"Ô lớp trong (1,{c}) không được ăn");
            }
        }

        [Test]
        public void TranhSauVienDay_MauDoKhongAnTheoMang()
        {
            // Dải A 2 hàng ở đáy, phía trên là B. Con A ăn 8 ô chỉ ăn ô trên mép khung (hàng đáy + 2 đầu), không đào vào lõi.
            PictureModel pic = BuildPicture(
                "BBBBBBBB",
                "AAAAAAAA",
                "AAAAAAAA"
            );
            TrayModel tray = new TrayModel();
            Assert.IsTrue(tray.TryPush(0, 8, 1, out int slot));
            WormSim sim = new WormSim(pic, tray);
            List<Cell> eaten = new List<Cell>();
            sim.WormAte += (_, cell) => eaten.Add(cell);

            Assert.IsTrue(StepUntil(sim, 30f, () => !tray.Slots[slot].IsOccupied && !sim.IsBusy));
            Assert.AreEqual(8, eaten.Count);
            Assert.IsTrue(eaten.All(cell => pic.EdgeDist(cell.R, cell.C) == 0),
                $"Ăn vào lõi: [{string.Join(" ", eaten)}]");
            Assert.GreaterOrEqual(eaten.Max(cell => cell.C) - eaten.Min(cell => cell.C), 6);
        }

        [Test]
        public void HaiMangMepKhungTachRoi_AnHetMepCaHaiBenTruocKhiVaoLop2()
        {
            // A ở mép trái và mép phải, B chắn giữa: 2 mảng A chỉ nối nhau qua hành lang ngoài khung.
            // Lớp ngoài A = 10 ô (cột 0 và cột 7), lớp 2 = (1..3, 1) và (1..3, 6). Con ăn 10 chỉ ăn mép khung.
            PictureModel pic = BuildPicture(
                "ABBBBBBA",
                "AABBBBAA",
                "AABBBBAA",
                "AABBBBAA",
                "ABBBBBBA"
            );
            TrayModel tray = new TrayModel();
            Assert.IsTrue(tray.TryPush(0, 10, 1, out int slot));
            WormSim sim = new WormSim(pic, tray);
            List<Cell> eaten = new List<Cell>();
            sim.WormAte += (_, cell) => eaten.Add(cell);

            Assert.IsTrue(StepUntil(sim, 40f, () => !tray.Slots[slot].IsOccupied && !sim.IsBusy));
            Assert.AreEqual(10, eaten.Count);
            Assert.IsTrue(eaten.All(cell => pic.EdgeDist(cell.R, cell.C) == 0),
                $"Ăn lớp 2 khi mép bên kia còn pixel: [{string.Join(" ", eaten)}]");
        }

        [Test]
        public void ChiaLaiVungGiuaChung_LopHaiVanAnSauVienNgoai()
        {
            // Lớp ngoài của A: ô trên mép khung. Lớp 2: (1,1)..(1,6). Giữa chừng có con B lên khay
            // (chia vùng lại): ô lớp 2 vừa lộ vẫn là lớp 2, không được ăn trước ô mép khung còn lại.
            PictureModel pic = BuildPicture(
                "BBBBBBBB",
                "AAAAAAAA",
                "AAAAAAAA"
            );
            TrayModel tray = new TrayModel();
            Assert.IsTrue(tray.TryPush(0, 16, 1, out int slot));
            WormSim sim = new WormSim(pic, tray);
            List<Cell> eaten = new List<Cell>();
            sim.WormAte += (eater, cell) =>
            {
                if (eater == slot)
                {
                    eaten.Add(cell);
                }
            };
            bool pushed = false;

            Assert.IsTrue(StepUntil(sim, 40f, () => !tray.Slots[slot].IsOccupied,
                () =>
                {
                    if (!pushed && eaten.Count >= 3)
                    {
                        pushed = true;
                        Assert.IsTrue(tray.TryPush(1, 1, 2, out _));
                    }
                }));

            Assert.AreEqual(16, eaten.Count);
            int lastOuter = eaten.FindLastIndex(cell => pic.EdgeDist(cell.R, cell.C) == 0);
            int firstInner = eaten.FindIndex(cell => pic.EdgeDist(cell.R, cell.C) > 0);
            Assert.Less(lastOuter, firstInner, $"Ăn lớp 2 trước khi hết viền: [{string.Join(" ", eaten)}]");
        }

        [TestCase(0f)]
        [TestCase(0.5f)]
        public void HaiConCungMau_ChiaVungAnHaiPhia_KeCaKhiConSauLenMuon(float secondDelay)
        {
            PictureModel pic = BuildPicture(
                "AAAAAAAAAA",
                "AAAAAAAAAA",
                "AAAAAAAAAA"
            );
            TrayModel tray = new TrayModel();
            Assert.IsTrue(tray.TryPush(0, 15, 1, out int first));
            WormSim sim = new WormSim(pic, tray);
            int second = -1;
            int firstBeforeSecond = 0;
            List<int>[] columns = { new List<int>(), new List<int>(), new List<int>(), new List<int>(), new List<int>() };
            sim.WormAte += (slot, cell) => columns[slot].Add(cell.C);

            int delayTicks = (int)(secondDelay / FixedDt);
            bool finished = StepUntil(sim, 30f,
                () => second >= 0 && !tray.Slots[first].IsOccupied && !tray.Slots[second].IsOccupied && !sim.IsBusy,
                () =>
                {
                    if (second < 0 && --delayTicks <= 0)
                    {
                        Assert.IsTrue(tray.TryPush(0, 15, 2, out second));
                        firstBeforeSecond = columns[first].Count;
                    }
                });

            Assert.IsTrue(finished);
            Assert.AreEqual(0, pic.PixelsLeft);
            Assert.AreEqual(15, columns[first].Count);
            Assert.AreEqual(15, columns[second].Count);
            if (secondDelay > 0f)
            {
                // Con 2 lên muộn: con 1 đã bóc 1 phần vòng ngoài, 2 con chia nhau phần vòng còn lại (trên / dưới) chứ không
                // chia trái / phải; chỉ cần ăn đủ, không trùng (PixelsLeft == 0 + đủ 15 mỗi con).
                Assert.Greater(firstBeforeSecond, 0);
                return;
            }

            // Lên cùng lúc: mỗi con 1 phía; chỗ giáp nhau lệch bậc thang tối đa 3 cột (2 con vào từ 2 hàng khác nhau,
            // quãng tính Manhattan qua hành lang nên ranh giới chéo; lớp 2 ở giữa chia theo phần còn thiếu của mỗi con).
            List<int> a = columns[first];
            List<int> b = columns[second];
            bool aLeft = a.Average() < b.Average();
            int overlapColumns = aLeft ? a.Max() - b.Min() : b.Max() - a.Min();
            Assert.LessOrEqual(overlapColumns, 3, $"Hai con ăn lẫn vào nhau: [{string.Join(",", a)}] / [{string.Join(",", b)}]");
        }

        [Test]
        public void RaKhoiLo_NhayLenOCuaTungBuoc_ChuaAnTruocKhiLenToiCua()
        {
            var tray = new TrayModel();
            Assert.IsTrue(tray.TryPush(0, 5, 10, out int slot));
            var config = new WormConfig { Speed = 8f };
            var pic = BuildPicture("BBBBB", "AAAAA");
            var sim = new WormSim(pic, tray, config);
            var worm = sim.Worms[slot];
            int door = WormSim.DoorRow(2);
            int pixels = pic.PixelsLeft;
            Assert.IsTrue(StepUntil(sim, 5f, () => worm.State == WormState.Seek));
            Assert.AreEqual(door + WormSim.HopSteps + 1, worm.Body[0].R, "Xuất phát trong lòng lỗ");
            int expectedRow = worm.Body[0].R;
            int ticks = 0;
            while (worm.Body[0].R > door && ++ticks < 600)
            {
                sim.Tick(FixedDt);
                Assert.AreEqual(pixels, pic.PixelsLeft, "Đang nhảy lên thì chưa ăn");
                Assert.AreEqual(1, worm.Body.Count);
                if (worm.Body[0].R != expectedRow)
                {
                    expectedRow--;
                    Assert.AreEqual(expectedRow, worm.Body[0].R, "Nhảy lên đều 1 ô mỗi bước");
                }
            }

            Assert.AreEqual(door, worm.Body[0].R);
        }

        [TestCase(1)]
        [TestCase(6)]
        public void ReturnKeepsEachJointUntilItsDiveFinishes(int capacity)
        {
            var tray = new TrayModel();
            Assert.IsTrue(tray.TryPush(0, 5, 10, out int slot));
            var config = new WormConfig { MaxVisibleSegments = capacity, Speed = 8f, ReturnSpeedMultiplier = 1f };
            var sim = new WormSim(BuildPicture("BBBBB", "AAAAA"), tray, config);
            var worm = sim.Worms[slot];
            Assert.IsTrue(StepUntil(sim, 10f, () => worm.State == WormState.Back));
            var previous = new List<Cell>();
            int ticks = 0;
            do
            {
                previous.Clear();
                previous.AddRange(worm.Body);
                sim.Tick(FixedDt);
            } while (worm.State == WormState.Back && previous.Count > 0 && ++ticks < 600);
            Assert.AreEqual(WormState.In, worm.State);
            Assert.AreEqual(capacity, previous.Count);
            // Đầu ở ô cửa: cả thân nhảy xuống theo từng bước qua HopSteps ô ảo tới lòng lỗ, đốt dẫn chìm hẳn mới bỏ.
            int holeRow = WormSim.DoorRow(2) + WormSim.HopSteps + 1;
            int steps = 0;
            bool first = true; // previous = thân trước tick đổi sang In; tick đó đã đi bước nhảy đầu.
            while ((first || worm.Body.Count > 0) && ++ticks < 2000)
            {
                if (!first)
                    sim.Tick(FixedDt);
                first = false;
                if (worm.Body.Count == previous.Count && worm.Body.Count > 0 && worm.Body[0] == previous[0])
                    continue;
                steps++;
                bool removed = worm.Body.Count == previous.Count - 1;
                Assert.IsTrue(removed || worm.Body.Count == previous.Count, "Mỗi bước bỏ tối đa 1 đốt");
                if (removed)
                    Assert.AreEqual(holeRow, previous[0].R, "Chỉ bỏ đốt dẫn khi nó đã ở lòng lỗ");
                else
                    Assert.AreEqual(new Cell(previous[0].R + 1, previous[0].C), worm.Body[0]);
                foreach (Cell cell in worm.Body)
                    Assert.LessOrEqual(cell.R, holeRow);
                previous.Clear();
                previous.AddRange(worm.Body);
            }

            Assert.AreEqual(capacity + WormSim.HopSteps + 1, steps, "Mỗi đốt đi đều 1 ô / bước qua đoạn nhảy");
            Assert.AreEqual(WormState.Home, worm.State);
            Assert.IsTrue(tray.IsEmpty);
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
                    Assert.AreEqual(lastShown, s.Shown, "Khi đang bò trên tranh, Shown không được giảm");
                    if (s.Remaining < s.Shown)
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
                }

                lastShown = s.Shown;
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
            // Con màu A ở ô khay 0 (cửa bên trái), con màu B ở ô khay 3 (cửa bên phải) -> bắt buộc đi ngược chiều qua hành lang 1 hàng.
            PictureModel pic = BuildPicture(
                "CCCCCCCCCC",
                "BBBCCCCAAA"
            );
            TrayModel tray = new TrayModel();
            // Ô 0 = A (cần ăn bên phải), ô 1..2 = D (chưa có trên tranh -> nằm yên), ô 3 = B (cần ăn bên trái).
            Assert.IsTrue(tray.TryPush(0, 3, 1, out int slotA));
            Assert.IsTrue(tray.TryPush(3, 1, 2, out _));
            Assert.IsTrue(tray.TryPush(3, 1, 3, out _));
            Assert.IsTrue(tray.TryPush(1, 3, 4, out int slotB));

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
        public void OLomBenHanhLang_ChiDaoHuongTaiOQuay()
        {
            PictureModel pic = BuildPicture("BBB", "BBA");
            TrayModel tray = new TrayModel();
            Assert.IsTrue(tray.TryPush(0, 1, 1, out int slot));
            WormSim sim = new WormSim(pic, tray, new WormConfig { MaxVisibleSegments = 1 });
            List<Cell> heads = new List<Cell>();

            Assert.IsTrue(StepUntil(sim, 5f, () => tray.IsEmpty, () =>
            {
                Worm worm = sim.Worms[slot];
                if (worm.Body.Count > 0 && worm.State != WormState.In
                    && (heads.Count == 0 || worm.Body[0] != heads[heads.Count - 1]))
                {
                    heads.Add(worm.Body[0]);
                }
            }));

            int turns = 0;
            for (int i = 2; i < heads.Count; i++)
            {
                if (heads[i] == heads[i - 2])
                {
                    turns++;
                    Assert.AreEqual(new Cell(1, 2), heads[i - 1]);
                }
            }

            Assert.AreEqual(1, turns);
        }

        [Test]
        public void OngDung3Cot_AnHetLopMepKhungTruoc_KhongVeKhay()
        {
            // Ống A rộng 3 cột, bọc B: 14 ô A trên mép khung (cột 0 + đáy) ăn trước lõi, không về khay giữa chừng.
            PictureModel pic = BuildPicture(
                "BBBB",
                "AAAB", "AAAB", "AAAB", "AAAB", "AAAB", "AAAB",
                "AAAB", "AAAB", "AAAB", "AAAB", "AAAB", "AAAB");
            TrayModel tray = new TrayModel();
            Assert.IsTrue(tray.TryPush(0, 36, 1, out int slot));
            WormSim sim = new WormSim(pic, tray);
            List<Cell> eaten = new List<Cell>();
            int returns = 0;
            sim.WormAte += (_, cell) => eaten.Add(cell);
            sim.WormReturned += _ => returns++;

            Assert.IsTrue(StepUntil(sim, 8f, () => eaten.Count >= 14,
                () => AssertClearOwnBody(sim.Worms[slot])));
            Assert.IsTrue(eaten.Take(14).All(cell => pic.EdgeDist(cell.R, cell.C) == 0),
                $"Ăn lõi trước khi hết mép khung: [{string.Join(" ", eaten)}]");

            Assert.AreEqual(0, returns);
        }

        [Test]
        public void PixelTrongKhe_ChiAnKhiDauDenTamO()
        {
            PictureModel pic = BuildPicture("BBB", "BAB");
            TrayModel tray = new TrayModel();
            Assert.IsTrue(tray.TryPush(0, 1, 1, out int slot));
            WormSim sim = new WormSim(pic, tray);
            int meals = 0;
            bool sawApproach = false;
            sim.WormAte += (_, pixel) =>
            {
                Assert.AreEqual(new Cell(1, 1), pixel);
                Assert.AreEqual(pixel, sim.Worms[slot].Body[0]);
                Assert.AreEqual(1f, sim.Worms[slot].StepProgress);
                meals++;
            };

            // Với thuật toán 2 vòng (ưu tiên lượn mượt, fallback quay đầu trong khe 1 ô),
            // rắn tự chui vào khe ăn (1,1) ngay khi đầu tới tâm ô và quay về khay gọn gàng.
            Assert.IsTrue(StepUntil(sim, 5f, () => tray.IsEmpty,
                () =>
                {
                    Worm worm = sim.Worms[slot];
                    if (worm.Body.Count > 0 && worm.Body[0] == new Cell(1, 1) && worm.StepProgress < 1f)
                    {
                        Assert.AreEqual(0, pic.ColorAt(1, 1));
                        sawApproach = true;
                    }
                }));
            Assert.IsTrue(sawApproach);
            Assert.AreEqual(1, meals);
        }

        [Test]
        public void NgoCutThang_AnSachKhongBoSotVaQuayVeKhay()
        {
            PictureModel pic = BuildPicture(
                "BBBBB",
                "BBABB",
                "BBABB",
                "BBABB",
                "BAABB"
            );
            TrayModel tray = new TrayModel();
            Assert.IsTrue(tray.TryPush(0, 5, 1, out int slot));
            WormSim sim = new WormSim(pic, tray);

            // Rắn phải vào hết ngách 1 ô (3,2)->(2,2)->(1,2) ăn đủ 5 pixel màu A và quay về khay.
            Assert.IsTrue(StepUntil(sim, 10f, () => tray.IsEmpty && !sim.IsBusy));
            Assert.AreEqual(0, pic.CountExposed(0));
            Assert.AreEqual(20, pic.PixelsLeft);
        }

        [Test]
        public void ConSoNhungHetPixelLo_VeNhaCho_AnMauKhacMoDuongThiRaTiep()
        {
            // Hàng đáy chỉ lộ 1 ô A tại (3,0); hai ô A còn lại tại (1,1)-(1,2) bị bọc kín hoàn toàn bởi khung B.
            PictureModel pic = BuildPicture(
                "BBBB",
                "BAAB",
                "BBBB",
                "A..."
            );
            TrayModel tray = new TrayModel();
            Assert.IsTrue(tray.TryPush(0, 3, 1, out int slotIndex));

            WormSim sim = new WormSim(pic, tray);

            // Đợi chuyến đầu ăn xong (3,0) và quay về nhà chờ.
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

            // Ăn 1 ô vách dưới (2,1) để phá vòng bọc, lập tức mở lộ (1,1) và chuỗi (1,2).
            Assert.IsTrue(pic.EatPixel(2, 1));

            bool finished = StepUntil(sim, 10f, () => !tray.Slots[slotIndex].IsOccupied && !sim.IsBusy);

            Assert.IsTrue(finished, "Sau khi màu khác bị ăn mở đường, tắc kè phải tự chui ra ăn nốt và xóa ô khay");
            Assert.AreEqual(0, tray.Slots[slotIndex].Remaining);
            Assert.AreEqual(0, tray.Slots[slotIndex].Shown);
            Assert.Greater(sim.Worms[slotIndex].Order, orderAfterFirstTrip);
            Assert.AreEqual(9, pic.PixelsLeft, "Chỉ còn lại 9 pixel B chưa bị ăn");
        }

        [TestCase(21)]
        [TestCase(27)]
        [TestCase(30)]
        public void DoorColumn_TrongBienHopLe_VaDoiXungChoMoiBeRong(int pictureWidth)
        {
            Assert.AreEqual(5, TrayModel.MaxSlots);

            int prevCol = -1;
            for (int slot = 0; slot < TrayModel.MaxSlots; slot++)
            {
                int col = WormSim.DoorColumn(slot, pictureWidth);
                Assert.GreaterOrEqual(col, 0, $"Slot {slot} vượt biên trái với width={pictureWidth}");
                Assert.Less(col, pictureWidth, $"Slot {slot} vượt biên phải với width={pictureWidth}");
                Assert.GreaterOrEqual(col, prevCol, "Cột cửa phải không giảm dần từ trái sang phải");
                prevCol = col;
            }

            // Hai ô ngoài cùng (0 và 4) đối xứng qua tâm tranh (sai lệch tối đa 1 cột khi raw rơi đúng .5 như width=30).
            int first = WormSim.DoorColumn(0, pictureWidth);
            int last = WormSim.DoorColumn(TrayModel.MaxSlots - 1, pictureWidth);
            Assert.LessOrEqual(
                Math.Abs((first + last) - (pictureWidth - 1)),
                1,
                "Cột cửa hai ô ngoài cùng phải đối xứng qua tâm tranh");
        }

        [TestCase(false)]
        [TestCase(true)]
        public void PixelMepTren_BoVongHanhLangBen_KhongRaNgoaiHanhLang(bool rightSide)
        {
            PictureModel pic = BuildPicture(rightSide ? "B.A" : "A.B", "B.B", "B.B");
            int targetColumn = rightSide ? pic.Width - 1 : 0;
            TrayModel tray = new TrayModel();
            Assert.IsTrue(tray.TryPush(0, 1, 1, out int slot));
            WormSim sim = new WormSim(pic, tray);
            int eaten = 0;
            sim.WormAte += (_, cell) =>
            {
                Assert.AreEqual(new Cell(0, targetColumn), cell);
                eaten++;
            };

            Assert.IsTrue(StepUntil(sim, 5f, () => tray.IsEmpty, () =>
            {
                Worm worm = sim.Worms[slot];
                if (worm.Body.Count > 0)
                {
                    Cell head = worm.Body[0];
                    AssertInsideCorridor(pic, head);
                }
            }));

            Assert.AreEqual(1, eaten);
            Assert.AreEqual(5, pic.PixelsLeft);
        }

        [Test]
        public void PixelMepTren_AnDuocTuHanhLangTren()
        {
            PictureModel pic = BuildPicture("BAB", "B.B", "B.B");
            TrayModel tray = new TrayModel();
            Assert.IsTrue(tray.TryPush(0, 1, 1, out int slot));
            WormSim sim = new WormSim(pic, tray);
            int eaten = 0;
            sim.WormAte += (_, cell) =>
            {
                Assert.AreEqual(new Cell(0, 1), cell);
                Assert.AreEqual(cell, sim.Worms[slot].Body[0]);
                eaten++;
            };

            Assert.IsTrue(StepUntil(sim, 5f, () => tray.IsEmpty, () =>
            {
                Worm worm = sim.Worms[slot];
                if (worm.Body.Count > 0)
                {
                    AssertInsideCorridor(pic, worm.Body[0]);
                }
            }));
            Assert.AreEqual(1, eaten);
        }

        [Test]
        public void PixelMepPhai_BoHanhLangPhaiDeAn()
        {
            // (1,6) nằm trên mép phải: rắn bò lên hành lang phải (cột Width) để ăn, không phải leo khe trong tranh.
            PictureModel pic = BuildPicture(
                "BBBBBBB",
                "......A",
                ".BBBBBB",
                ".BBBBBB",
                ".BBBBBB",
                ".BBBBBB");
            TrayModel tray = new TrayModel();
            Assert.IsTrue(tray.TryPush(2, 1, 1, out _));
            Assert.IsTrue(tray.TryPush(2, 1, 2, out _));
            Assert.IsTrue(tray.TryPush(2, 1, 3, out _));
            Assert.IsTrue(tray.TryPush(0, 1, 4, out int slot));
            WormSim sim = new WormSim(pic, tray);
            bool usedRightCorridor = false;

            Assert.IsTrue(StepUntil(sim, 8f, () => !tray.Slots[slot].IsOccupied, () =>
            {
                Worm worm = sim.Worms[slot];
                if (worm.Body.Count > 0)
                {
                    Cell head = worm.Body[0];
                    AssertInsideCorridor(pic, head);
                    if (head.C == pic.Width && head.R < pic.Height)
                    {
                        usedRightCorridor = true;
                    }
                }
            }));

            Assert.IsTrue(usedRightCorridor, "Rắn phải bò hành lang phải để ăn pixel trên mép phải");
            Assert.AreEqual(PictureModel.Empty, pic.ColorAt(1, 6));
        }

        [Test]
        public void HanhLangChung_HaiConCungChayDongThoiVaHoanThanh()
        {
            PictureModel pic = BuildPicture(
                "CCCCCCCCCC",
                "BCCCCCCA.C"
            );
            TrayModel tray = new TrayModel();
            Assert.IsTrue(tray.TryPush(0, 1, 1, out int slotA));
            Assert.IsTrue(tray.TryPush(3, 1, 2, out _));
            Assert.IsTrue(tray.TryPush(3, 1, 3, out _));
            Assert.IsTrue(tray.TryPush(1, 1, 4, out int slotB));
            WormSim sim = new WormSim(pic, tray);

            int returns = 0;
            sim.WormReturned += _ => returns++;
            sim.Tick(FixedDt);
            Assert.AreEqual(WormState.Seek, sim.Worms[slotA].State);
            Assert.AreEqual(WormState.Seek, sim.Worms[slotB].State, "Hai con khác mục tiêu được xuất phát đồng thời (3D crossing)");

            bool finished = StepUntil(sim, 10f,
                () => !tray.Slots[slotA].IsOccupied && !tray.Slots[slotB].IsOccupied);

            Assert.IsTrue(finished);
            Assert.AreEqual(2, returns, "Mỗi con hoàn thành đúng một chuyến ăn");
        }

        [Test]
        public void ConAnNhieuPixel_ConKhacChaySongSongKhongBiChan()
        {
            PictureModel pic = BuildPicture(
                "CCCCCCCCCCCCCCCCCCCC",
                "BAAAAAAAAAAAAAAAAAAA"
            );
            TrayModel tray = new TrayModel();
            Assert.IsTrue(tray.TryPush(0, 19, 1, out int slotA));
            Assert.IsTrue(tray.TryPush(1, 1, 2, out int slotB));
            WormSim sim = new WormSim(pic, tray, new WormConfig { Speed = 3f });

            sim.Tick(FixedDt);
            Assert.AreEqual(WormState.Seek, sim.Worms[slotA].State);
            Assert.AreEqual(WormState.Seek, sim.Worms[slotB].State, "Con B được chạy song song ngay mà không phải chờ con A nhường đường");

            Assert.IsTrue(StepUntil(sim, 20f, () => !tray.Slots[slotB].IsOccupied));
            Assert.IsTrue(StepUntil(sim, 40f, () => tray.IsEmpty));
        }

        [Test]
        public void VungRong_HaiConCungBoVaKhongCatThan()
        {
            PictureModel pic = BuildPicture(
                "A...........B",
                "............."
            );
            TrayModel tray = new TrayModel();
            Assert.IsTrue(tray.TryPush(0, 1, 1, out int slotA));
            Assert.IsTrue(tray.TryPush(3, 1, 2, out _));
            Assert.IsTrue(tray.TryPush(3, 1, 3, out _));
            Assert.IsTrue(tray.TryPush(1, 1, 4, out int slotB));
            WormSim sim = new WormSim(pic, tray);

            bool bothOut = false;
            bool finished = StepUntil(sim, 10f,
                () => !tray.Slots[slotA].IsOccupied && !tray.Slots[slotB].IsOccupied,
                () =>
                {
                    Worm a = sim.Worms[slotA];
                    Worm b = sim.Worms[slotB];
                    bothOut |= a.Body.Count > 0 && b.Body.Count > 0;
                    AssertBodiesDisjoint(a, b);
                });

            Assert.IsTrue(finished);
            Assert.IsTrue(bothOut, "Hai tuyến rời nhau được chạy đồng thời");
        }

        // Đầu rắn chỉ được ở trong tranh hoặc 1 ô hành lang quanh khung (trái / trên / phải) và hành lang đáy.
        private static void AssertInsideCorridor(PictureModel pic, Cell head)
        {
            Assert.GreaterOrEqual(head.C, PictureModel.LeftCorridorColumn, "Ra ngoài hành lang trái");
            Assert.Less(head.C, pic.Width + PictureModel.SideCorridorWidth, "Ra ngoài hành lang phải");
            Assert.GreaterOrEqual(head.R, PictureModel.TopCorridorRow, "Ra ngoài hành lang trên");
        }

        private static void AssertClearOwnBody(Worm worm)
        {
            Assert.AreEqual(worm.Body.Count, new HashSet<Cell>(worm.Body).Count);
            if (worm.State != WormState.Seek && worm.State != WormState.Back || worm.Body.Count == 0)
            {
                return;
            }

            for (int i = 1; i < worm.PrevBody.Count; i++)
            {
                Assert.AreNotEqual(worm.PrevBody[i], worm.Body[0], "Đầu không được đi qua ô thân vừa chiếm");
            }
        }

        private static void AssertBodiesDisjoint(Worm a, Worm b)
        {
            // Kiểm cả điểm đầu và điểm cuối của đoạn nội suy.
            HashSet<Cell> used = new HashSet<Cell>(a.Body);
            used.UnionWith(a.PrevBody);
            Assert.IsFalse(used.Overlaps(b.Body) || used.Overlaps(b.PrevBody));
        }
    }
}
