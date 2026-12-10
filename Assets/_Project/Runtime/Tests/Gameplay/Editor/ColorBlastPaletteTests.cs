using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using UnityEngine;

namespace SnackyGo.Features.Gameplay.Tests
{
    /// <summary>
    /// EditMode: bảng 28 màu <see cref="ColorBlastPalette"/> và việc mọi tranh chỉ dùng màu khối trong bảng.
    /// </summary>
    public class ColorBlastPaletteTests
    {
        // Bảng màu là static: Play ở theme sáng để lại tông dịu, test luôn kiểm trên tông gốc.
        [SetUp]
        public void ResetTones()
        {
            ColorBlastPalette.PendingLight = false;
            ColorBlastPalette.HoleOutColors = true;
            ColorBlastPalette.ApplyPendingTones();
        }

        [Test]
        public void ThemeSang_TatMauHoleOut_VeMauCu_BatLaiThiVeHoleOut()
        {
            Color turquoiseBlock = PaletteColors.ParseHex("#2FAACF");
            ColorBlastPalette.PendingLight = true;
            try
            {
                ColorBlastPalette.HoleOutColors = false;
                ColorBlastPalette.ApplyPendingTones();
                Assert.IsTrue(ColorBlastPalette.TryGetBlockTones(turquoiseBlock, out ColorBlastPalette.Entry old));
                Assert.AreEqual((Color32)PaletteColors.ParseHex("#5ADEF6"), (Color32)old.Top);

                ColorBlastPalette.HoleOutColors = true;
                ColorBlastPalette.ApplyPendingTones();
                Assert.IsTrue(ColorBlastPalette.TryGetBlockTones(turquoiseBlock, out ColorBlastPalette.Entry vivid));
                Assert.AreNotEqual((Color32)old.Top, (Color32)vivid.Top);
            }
            finally
            {
                ColorBlastPalette.HoleOutColors = true;
                ColorBlastPalette.PendingLight = false;
                ColorBlastPalette.ApplyPendingTones();
            }
        }

        [Test]
        public void ToGeckoPalette_MauKhoiDoiSangMatTren_MauLaGiuNguyen()
        {
            Color red = PaletteColors.ParseHex("#A00D0D");
            Color odd = new Color(0.5f, 0.1f, 0.9f, 1f);

            Color[] result = ColorBlastPalette.ToGeckoPalette(new[] { red, odd });

            Assert.AreEqual(PaletteColors.ParseHex("#E50025"), result[0]);
            Assert.AreEqual(odd, result[1]);
            Assert.IsTrue(ColorBlastPalette.TryGetTopTones(result[0], out ColorBlastPalette.Entry byTop));
            Assert.AreEqual(PaletteColors.ParseHex("#FF5E7B"), byTop.Highlight);
            Assert.AreEqual(PaletteColors.ParseHex("#B4001C"), byTop.Edge);
            Assert.IsTrue(ColorBlastPalette.TryGetBlockTones(red, out ColorBlastPalette.Entry byBlock));
            Assert.AreEqual(byTop.Name, byBlock.Name);
            Assert.IsFalse(ColorBlastPalette.TryGetTopTones(odd, out _));
        }

        [Test]
        public void ThemeSang_TongTheoHoleOut_MatTrenKhongTrung_TatThiVeGoc()
        {
            ColorBlastPalette.PendingLight = true;
            ColorBlastPalette.ApplyPendingTones();
            try
            {
                var tops = new HashSet<Color32>();
                foreach (ColorBlastPalette.Entry e in ColorBlastPalette.Entries)
                {
                    Assert.IsTrue(tops.Add(e.Top), $"Trùng mặt trên theme sáng: {e.Name}");
                }

                // Turquoise lấy Body #1FC7B4 của HoleOut, làm dịu (bão hòa × 0,94, sáng × 0,98).
                Color.RGBToHSV(PaletteColors.ParseHex("#1FC7B4"), out float h, out float s, out float v);
                Color expected = Color.HSVToRGB(h, s * 0.94f, v * 0.98f);
                Assert.IsTrue(ColorBlastPalette.TryGetBlockTones(PaletteColors.ParseHex("#2FAACF"), out ColorBlastPalette.Entry turquoise));
                Assert.AreEqual((Color32)expected, (Color32)turquoise.Top);
                Assert.IsTrue(ColorBlastPalette.TryGetTopTones(turquoise.Top, out _));
            }
            finally
            {
                ColorBlastPalette.PendingLight = false;
                ColorBlastPalette.ApplyPendingTones();
            }

            Assert.IsTrue(ColorBlastPalette.TryGetBlockTones(PaletteColors.ParseHex("#2FAACF"), out ColorBlastPalette.Entry back));
            Assert.AreEqual(PaletteColors.ParseHex("#00D4E1"), back.Top);
        }

        [Test]
        public void Bang_MauKhoiVaMatTrenKhongTrung()
        {
            HashSet<Color> blocks = new HashSet<Color>();
            HashSet<Color> tops = new HashSet<Color>();
            foreach (ColorBlastPalette.Entry e in ColorBlastPalette.Entries)
            {
                Assert.IsTrue(blocks.Add(e.Block), $"{e.Name}: trùng màu khối.");
                Assert.IsTrue(tops.Add(e.Top), $"{e.Name}: trùng màu mặt trên.");
            }
        }

        [Test]
        public void MoiTranh_ChiDungMauKhoiTrongBang_KhongTrung()
        {
            string dir = Path.Combine(Application.dataPath, "_Project/Data/Pictures");
            string[] files = Directory.GetFiles(dir, "*.json", SearchOption.AllDirectories);
            Assert.Greater(files.Length, 0);

            foreach (string file in files)
            {
                PictureData picture = PictureData.FromJson(File.ReadAllText(file));
                Color[] colors = PaletteColors.FromPicture(picture);
                Color[] tops = ColorBlastPalette.ToGeckoPalette(colors);
                HashSet<Color> seen = new HashSet<Color>();
                for (int i = 0; i < colors.Length; i++)
                {
                    Assert.IsTrue(ColorBlastPalette.TryGetTopTones(tops[i], out _), $"{Path.GetFileName(file)}: màu {picture.palette[i].color} không thuộc bảng 28 màu.");
                    Assert.IsTrue(seen.Add(tops[i]), $"{Path.GetFileName(file)}: 2 màu trùng nhau ({picture.palette[i].color}).");
                }
            }
        }

        [Test]
        public void SetTones_DoiTongHienThi_GiuMauKhoi()
        {
            ColorBlastPalette.Entry original = ColorBlastPalette.Entries[3];
            try
            {
                ColorBlastPalette.SetTones(3, Color.red, Color.green, Color.blue);
                Assert.IsTrue(ColorBlastPalette.TryGetBlockTones(original.Block, out ColorBlastPalette.Entry e));
                Assert.AreEqual(original.Name, e.Name);
                Assert.AreEqual(Color.red, e.Top);
                Assert.AreEqual(Color.blue, e.Edge);
                Assert.AreEqual(Color.red, ColorBlastPalette.ToGeckoPalette(new[] { original.Block })[0]);
            }
            finally
            {
                ColorBlastPalette.SetTones(3, original.Top, original.Highlight, original.Edge);
            }
        }
    }
}
