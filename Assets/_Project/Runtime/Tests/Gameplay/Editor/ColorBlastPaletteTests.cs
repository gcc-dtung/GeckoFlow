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
        [Test]
        public void TongMauCu_MatTrenTheoBangColonyNew_VachSangVaVienTinhTuMatTren()
        {
            // Turquoise: mặt trên bảng cũ #5ADEF6 (T-111 chốt, bỏ tông HoleOut).
            Assert.IsTrue(ColorBlastPalette.TryGetBlockTones(PaletteColors.ParseHex("#2FAACF"), out ColorBlastPalette.Entry turquoise));
            Color top = PaletteColors.ParseHex("#5ADEF6");
            Assert.AreEqual((Color32)top, (Color32)turquoise.Top);
            Assert.AreEqual((Color32)Color.Lerp(top, Color.white, 0.18f), (Color32)turquoise.Highlight);
            Color.RGBToHSV(top, out float h, out float sat, out float val);
            Assert.AreEqual((Color32)Color.HSVToRGB(h, Mathf.Clamp01(sat * 1.1f), val * 0.88f), (Color32)turquoise.Edge);
        }

        [Test]
        public void ToGeckoPalette_MauKhoiDoiSangMatTren_MauLaGiuNguyen()
        {
            Color red = PaletteColors.ParseHex("#A00D0D");
            Color odd = new Color(0.5f, 0.1f, 0.9f, 1f);

            Color[] result = ColorBlastPalette.ToGeckoPalette(new[] { red, odd });

            Assert.AreEqual(PaletteColors.ParseHex("#EA365A"), result[0]);
            Assert.AreEqual(odd, result[1]);
            Assert.IsTrue(ColorBlastPalette.TryGetTopTones(result[0], out ColorBlastPalette.Entry byTop));
            Assert.IsTrue(ColorBlastPalette.TryGetBlockTones(red, out ColorBlastPalette.Entry byBlock));
            Assert.AreEqual(byTop.Name, byBlock.Name);
            Assert.IsFalse(ColorBlastPalette.TryGetTopTones(odd, out _));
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
