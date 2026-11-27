using System;
using System.Collections.Generic;
using NUnit.Framework;

namespace GeckoGo.Features.Gameplay.Tests
{
    /// <summary>
    /// EditMode: kiểm thử model bức tranh pixel (<see cref="PictureModel"/> và <see cref="Cell"/>).
    /// Chạy: Window → General → Test Runner → EditMode (lọc assembly GeckoGo.Tests).
    /// </summary>
    public class PictureModelTests
    {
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

        [Test]
        public void Cell_ToanTuVaOffsetVaDirs4_DungQuyUoc()
        {
            Cell a = new Cell(2, 3);
            Cell b = new Cell(2, 3);
            Cell c = new Cell(2, 4);

            Assert.IsTrue(a == b);
            Assert.IsFalse(a != b);
            Assert.IsTrue(a != c);
            Assert.IsTrue(a.Equals(b));
            Assert.IsTrue(a.Equals((object)b));
            Assert.IsFalse(a.Equals(null));
            Assert.AreEqual(a.GetHashCode(), b.GetHashCode());
            Assert.AreEqual("(2,3)", a.ToString());

            Assert.AreEqual(4, Cell.Dirs4.Length);
            Assert.AreEqual(new Cell(-1, 0), Cell.Dirs4[0], "Hướng 0 phải là lên (-1,0)");
            Assert.AreEqual(new Cell(0, 1), Cell.Dirs4[1], "Hướng 1 phải là phải (0,1)");
            Assert.AreEqual(new Cell(1, 0), Cell.Dirs4[2], "Hướng 2 phải là xuống (1,0)");
            Assert.AreEqual(new Cell(0, -1), Cell.Dirs4[3], "Hướng 3 phải là trái (0,-1)");

            Assert.AreEqual(new Cell(1, 3), a.Offset(Cell.Dirs4[0]));
            Assert.AreEqual(new Cell(2, 4), a.Offset(Cell.Dirs4[1]));
            Assert.AreEqual(new Cell(3, 3), a.Offset(Cell.Dirs4[2]));
            Assert.AreEqual(new Cell(2, 2), a.Offset(Cell.Dirs4[3]));
        }

        [Test]
        public void LoPixel_HangDuoiCungLo_PixelBenTrongKhongLo()
        {
            PictureModel pic = BuildPicture(
                "AAA",
                "ABA",
                "AAA"
            );

            Assert.AreEqual(3, pic.Width);
            Assert.AreEqual(3, pic.Height);
            Assert.AreEqual(9, pic.PixelsLeft);

            // Toàn bộ hàng dưới cùng (r = 2) đều lộ.
            for (int c = 0; c < pic.Width; c++)
            {
                Assert.IsTrue(pic.IsExposed(2, c), $"Ô hàng dưới (2,{c}) phải lộ");
            }

            // Các hàng trên không kề ô trống nào nên chưa lộ.
            Assert.IsFalse(pic.IsExposed(1, 1), "Pixel giữa không được lộ");
            Assert.IsFalse(pic.IsExposed(0, 0), "Pixel góc trên trái không được lộ");
            Assert.IsFalse(pic.IsExposed(1, 0), "Pixel cạnh trái (không ở hàng đáy) không được lộ");

            // Ngoài biên trả về false / Empty.
            Assert.IsFalse(pic.InBounds(-1, 0));
            Assert.IsFalse(pic.InBounds(0, 3));
            Assert.AreEqual(PictureModel.Empty, pic.ColorAt(-1, 0));
            Assert.IsFalse(pic.IsOpen(-1, 0));
            Assert.IsFalse(pic.IsExposed(3, 0));
        }

        [Test]
        public void TuiTrongBiBocKin_KhongThongVaKhongLamLoPixelXungQuanh()
        {
            PictureModel pic = BuildPicture(
                "AAAAA",
                "A...A",
                "A.B.A",
                "A...A",
                "AAAAA"
            );

            // Mọi ô trống bên trong túi đều không thông xuống mép dưới.
            Assert.IsFalse(pic.IsOpen(1, 1));
            Assert.IsFalse(pic.IsOpen(1, 2));
            Assert.IsFalse(pic.IsOpen(2, 1));
            Assert.IsFalse(pic.IsOpen(3, 2));

            // Pixel B nằm giữa túi và các pixel vách quanh túi (không ở hàng đáy) đều chưa lộ.
            Assert.IsFalse(pic.IsExposed(2, 2), "Pixel nằm trong túi kín không được lộ");
            Assert.IsFalse(pic.IsExposed(0, 2), "Vách trên của túi kín không được lộ");
            Assert.IsFalse(pic.IsExposed(2, 0), "Vách trái của túi kín không được lộ");
            Assert.IsFalse(pic.IsExposed(2, 4), "Vách phải của túi kín không được lộ");

            // Chỉ hàng đáy lộ.
            Assert.AreEqual(5, pic.CountExposed(0));
            Assert.AreEqual(0, pic.CountExposed(1));
        }

        [Test]
        public void VungTrongThongXuongMepDuoi_ChuU_LamLoPixelKeBen()
        {
            // Đường trống đi từ mép dưới (4,3) lên (1,3), vòng ngang sang (1,1) rồi đi xuống (3,1).
            PictureModel pic = BuildPicture(
                "AAAAA",
                "A...A",
                "A.B.A",
                "A.B.A",
                "AAA.A"
            );

            // Toàn bộ nhánh đường trống chữ U ngược đều phải thông.
            Assert.IsTrue(pic.IsOpen(4, 3));
            Assert.IsTrue(pic.IsOpen(3, 3));
            Assert.IsTrue(pic.IsOpen(2, 3));
            Assert.IsTrue(pic.IsOpen(1, 3));
            Assert.IsTrue(pic.IsOpen(1, 2));
            Assert.IsTrue(pic.IsOpen(1, 1));
            Assert.IsTrue(pic.IsOpen(2, 1));
            Assert.IsTrue(pic.IsOpen(3, 1));

            // Các pixel kề đường trống này (kể cả ở hàng trên, bên trái, cột trụ giữa) đều phải lộ.
            Assert.IsTrue(pic.IsExposed(0, 1));
            Assert.IsTrue(pic.IsExposed(0, 2));
            Assert.IsTrue(pic.IsExposed(0, 3));
            Assert.IsTrue(pic.IsExposed(2, 0));
            Assert.IsTrue(pic.IsExposed(3, 0));
            Assert.IsTrue(pic.IsExposed(2, 2));
            Assert.IsTrue(pic.IsExposed(3, 2));
            Assert.IsTrue(pic.IsExposed(2, 4));

            // Góc trên trái (0,0) chỉ kề chéo với (1,1), không kề 4 hướng nên chưa lộ.
            Assert.IsFalse(pic.IsExposed(0, 0));
            Assert.IsFalse(pic.IsExposed(0, 4));
        }

        [Test]
        public void EatPixel_PixelChuaLo_TraVeFalseVaKhongDoiTrangThai()
        {
            PictureModel pic = BuildPicture(
                "AAA",
                "ABA",
                "AAA"
            );

            int eventCount = 0;
            pic.PixelEaten += (cell, color) =>
            {
                eventCount++;
            };

            Assert.IsFalse(pic.EatPixel(1, 1), "Không được ăn pixel chưa lộ");
            Assert.IsFalse(pic.EatPixel(0, 1), "Không được ăn pixel hàng trên chưa lộ");
            Assert.IsFalse(pic.EatPixel(-1, 0), "Ngoài biên phải trả về false");

            Assert.AreEqual(1, pic.ColorAt(1, 1));
            Assert.AreEqual(9, pic.PixelsLeft);
            Assert.IsFalse(pic.IsOpen(1, 1));
            Assert.AreEqual(0, eventCount);
        }

        [Test]
        public void EatPixel_PhaVachTuiTrong_MoThongCaTuiVaLoPixelQuanhTui()
        {
            PictureModel pic = BuildPicture(
                "AAAAA",
                "A...A",
                "A.B.A",
                "A...A",
                "AAAAA"
            );

            // Trước khi phá vách, túi trống bị kín và B chưa lộ.
            Assert.IsFalse(pic.IsOpen(3, 2));
            Assert.IsFalse(pic.IsOpen(1, 1));
            Assert.IsFalse(pic.IsExposed(2, 2));
            Assert.IsFalse(pic.IsExposed(0, 2));

            // Ăn ô vách đáy (4,2) ngay dưới túi trống.
            Assert.IsTrue(pic.EatPixel(4, 2));
            Assert.AreEqual(PictureModel.Empty, pic.ColorAt(4, 2));
            Assert.IsTrue(pic.IsOpen(4, 2));

            // Toàn bộ túi trống lập tức thông xuống mép dưới.
            Assert.IsTrue(pic.IsOpen(3, 1));
            Assert.IsTrue(pic.IsOpen(3, 2));
            Assert.IsTrue(pic.IsOpen(3, 3));
            Assert.IsTrue(pic.IsOpen(2, 1));
            Assert.IsTrue(pic.IsOpen(2, 3));
            Assert.IsTrue(pic.IsOpen(1, 1));
            Assert.IsTrue(pic.IsOpen(1, 2));
            Assert.IsTrue(pic.IsOpen(1, 3));

            // Pixel B ở giữa túi và các vách kề túi đều trở thành lộ.
            Assert.IsTrue(pic.IsExposed(2, 2));
            Assert.IsTrue(pic.IsExposed(0, 1));
            Assert.IsTrue(pic.IsExposed(0, 2));
            Assert.IsTrue(pic.IsExposed(0, 3));
            Assert.IsTrue(pic.IsExposed(1, 0));
            Assert.IsTrue(pic.IsExposed(2, 0));
            Assert.IsTrue(pic.IsExposed(3, 0));
            Assert.IsTrue(pic.IsExposed(1, 4));
            Assert.IsTrue(pic.IsExposed(2, 4));
            Assert.IsTrue(pic.IsExposed(3, 4));

            // Góc trên trái / phải vẫn chưa kề 4 hướng ô trống nào.
            Assert.IsFalse(pic.IsExposed(0, 0));
            Assert.IsFalse(pic.IsExposed(0, 4));

            // Ăn lại ô vừa ăn trả về false.
            Assert.IsFalse(pic.EatPixel(4, 2));
        }

        [Test]
        public void EatPixel_CapNhatPixelsLeftCountExposed_VaPhatSuKienPixelEaten()
        {
            PictureModel pic = BuildPicture(
                "AAB",
                "ABB",
                "BAB"
            );

            List<(Cell Cell, int Color)> events = new List<(Cell, int)>();
            pic.PixelEaten += (cell, color) =>
            {
                events.Add((cell, color));
            };

            Assert.AreEqual(9, pic.PixelsLeft);
            Assert.AreEqual(1, pic.CountExposed(0), "Ban đầu chỉ (2,1) màu A lộ");
            Assert.AreEqual(2, pic.CountExposed(1), "Ban đầu (2,0) và (2,2) màu B lộ");

            // Ăn (2,1) màu A -> lộ thêm (1,1) màu B.
            Assert.IsTrue(pic.EatPixel(2, 1));
            Assert.AreEqual(8, pic.PixelsLeft);
            Assert.AreEqual(0, pic.CountExposed(0));
            Assert.AreEqual(3, pic.CountExposed(1));

            // Ăn (1,1) màu B -> lộ thêm (0,1) màu A, (1,0) màu A, (1,2) màu B.
            Assert.IsTrue(pic.EatPixel(1, 1));
            Assert.AreEqual(7, pic.PixelsLeft);
            Assert.AreEqual(2, pic.CountExposed(0));
            Assert.AreEqual(3, pic.CountExposed(1));

            // Kiểm tra sự kiện phát đúng thứ tự, tọa độ và màu.
            Assert.AreEqual(2, events.Count);
            Assert.AreEqual(new Cell(2, 1), events[0].Cell);
            Assert.AreEqual(0, events[0].Color);
            Assert.AreEqual(new Cell(1, 1), events[1].Cell);
            Assert.AreEqual(1, events[1].Color);

            // Kiểm tra GetExposed xóa dữ liệu cũ trước khi điền.
            List<Cell> exposed = new List<Cell> { new Cell(99, 99) };
            pic.GetExposed(0, exposed);
            Assert.AreEqual(2, exposed.Count);
            Assert.Contains(new Cell(0, 1), exposed);
            Assert.Contains(new Cell(1, 0), exposed);
        }

        [Test]
        public void TryPickPixel_UuTienGanMep_RoiHangThap_RoiGanGiua_RoiCotNho()
        {
            // 1) Cùng hàng đáy (EdgeDist = 0, cùng r): chọn gần giữa trước, hòa thì chọn cột nhỏ hơn.
            PictureModel bottomPic = BuildPicture(
                "BBBBB",
                "AAAAA"
            );

            Assert.IsTrue(bottomPic.TryPickPixel(0, out Cell pick1));
            Assert.AreEqual(new Cell(1, 2), pick1, "Phải chọn ô giữa (1,2) trước");
            bottomPic.EatPixel(1, 2);

            Assert.IsTrue(bottomPic.TryPickPixel(0, out Cell pick2));
            Assert.AreEqual(new Cell(1, 1), pick2, "Hòa khoảng cách tới giữa giữa (1,1) và (1,3) phải chọn cột nhỏ hơn");
            bottomPic.EatPixel(1, 1);

            Assert.IsTrue(bottomPic.TryPickPixel(0, out Cell pick3));
            Assert.AreEqual(new Cell(1, 3), pick3);
            bottomPic.EatPixel(1, 3);

            Assert.IsTrue(bottomPic.TryPickPixel(0, out Cell pick4));
            Assert.AreEqual(new Cell(1, 0), pick4, "Hòa giữa (1,0) và (1,4) phải chọn cột nhỏ hơn");
            bottomPic.EatPixel(1, 0);

            Assert.IsTrue(bottomPic.TryPickPixel(0, out Cell pick5));
            Assert.AreEqual(new Cell(1, 4), pick5);
            bottomPic.EatPixel(1, 4);

            // Hết màu A -> trả về false.
            Assert.IsFalse(bottomPic.TryPickPixel(0, out Cell none));
            Assert.AreEqual(default(Cell), none);

            // 2) EdgeDist nhỏ nhất thắng cả hàng thấp hơn (ô mép trên thắng ô ở trong dù hàng thấp hơn).
            PictureModel edgeVsInner = BuildPicture(
                "A....",
                "..A..",
                ".....",
                "....."
            );
            // (0,0) có EdgeDist = 0, r = 0; (1,2) có EdgeDist = 1, r = 1. Cả hai đều lộ.
            Assert.AreEqual(0, edgeVsInner.EdgeDist(0, 0));
            Assert.AreEqual(1, edgeVsInner.EdgeDist(1, 2));
            Assert.IsTrue(edgeVsInner.TryPickPixel(0, out Cell edgePick));
            Assert.AreEqual(new Cell(0, 0), edgePick, "Pixel sát mép (EdgeDist nhỏ hơn) phải thắng pixel bên trong");

            // 3) Cùng EdgeDist = 0: hàng r lớn hơn (thấp hơn) thắng.
            PictureModel lowerRowWins = BuildPicture(
                "A....",
                "A....",
                "A....",
                "....."
            );
            Assert.IsTrue(lowerRowWins.TryPickPixel(0, out Cell lowPick));
            Assert.AreEqual(new Cell(2, 0), lowPick, "Cùng EdgeDist phải ưu tiên hàng r lớn hơn (gần đáy hơn)");

            // 4) Bề rộng chẵn (width = 4, tâm = 1.5): hòa giữa c = 1 và c = 2 -> chọn c = 1.
            PictureModel evenWidth = BuildPicture(
                "BBBB",
                "AAAA"
            );
            Assert.IsTrue(evenWidth.TryPickPixel(0, out Cell evenPick));
            Assert.AreEqual(new Cell(1, 1), evenPick, "Chiều rộng chẵn hòa khoảng cách tới giữa phải chọn cột nhỏ hơn");
        }

        [Test]
        public void Constructor_KichThuocMangSai_NemArgumentException()
        {
            Assert.Throws<ArgumentException>(() => new PictureModel(3, 2, new int[5]));
            Assert.Throws<ArgumentException>(() => new PictureModel(3, 2, new int[7]));
            Assert.Throws<ArgumentException>(() => new PictureModel(3, 2, null));
            Assert.Throws<ArgumentException>(() => new PictureModel(0, 2, new int[0]));
            Assert.Throws<ArgumentException>(() => new PictureModel(2, -1, new int[0]));
        }

        [Test]
        public void Constructor_SaoChepMangDauVao_KhongBiAnhHuongKhiMangGocDoi()
        {
            int[] source = { 0, 1, 0, 1 };
            PictureModel pic = new PictureModel(2, 2, source);

            source[0] = PictureModel.Empty;
            source[3] = 5;

            Assert.AreEqual(0, pic.ColorAt(0, 0));
            Assert.AreEqual(1, pic.ColorAt(1, 1));
            Assert.AreEqual(4, pic.PixelsLeft);
        }

        [Test]
        public void AnHetTranhTheoThuTuPick_LuonThanhCongVaPixelsLeftBang0()
        {
            // Tranh nhiều màu có cả túi trống kín và nhiều lớp lồng nhau.
            PictureModel pic = BuildPicture(
                "AABBBBAA",
                "AC....CA",
                "AC.DD.CA",
                "AC....CA",
                "AACCBBAA",
                "BBBBAAAA"
            );

            int initialPixels = pic.PixelsLeft;
            Assert.Greater(initialPixels, 0);

            int[] palette = { 0, 1, 2, 3 };
            int eatenTotal = 0;

            while (pic.PixelsLeft > 0)
            {
                bool ateAny = false;
                for (int i = 0; i < palette.Length; i++)
                {
                    int color = palette[i];
                    while (pic.TryPickPixel(color, out Cell target))
                    {
                        Assert.IsTrue(pic.EatPixel(target.R, target.C), $"Pixel đã chọn {target} phải ăn được");
                        eatenTotal++;
                        ateAny = true;
                    }
                }

                Assert.IsTrue(ateAny, "Tranh còn pixel nhưng không chọn được pixel nào đang lộ");
            }

            Assert.AreEqual(0, pic.PixelsLeft);
            Assert.AreEqual(initialPixels, eatenTotal);

            for (int r = 0; r < pic.Height; r++)
            {
                for (int c = 0; c < pic.Width; c++)
                {
                    Assert.AreEqual(PictureModel.Empty, pic.ColorAt(r, c));
                    Assert.IsTrue(pic.IsOpen(r, c), $"Sau khi ăn sạch tranh, mọi ô ({r},{c}) phải thông");
                    Assert.IsFalse(pic.IsExposed(r, c));
                }
            }
        }
    }
}
