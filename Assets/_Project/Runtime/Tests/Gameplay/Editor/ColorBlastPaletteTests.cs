using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using UnityEngine;

namespace GeckoGo.Features.Gameplay.Tests
{
    /// <summary>
    /// EditMode: bảng 28 màu <see cref="ColorBlastPalette"/> và việc mọi tranh chỉ dùng màu khối trong bảng.
    /// </summary>
    public class ColorBlastPaletteTests
    {
        [Test]
        public void ToShooterPalette_MauKhoiDoiSangShooter_MauLaGiuNguyen()
        {
            Color red = PaletteColors.ParseHex("#A00D0D");
            Color odd = new Color(0.5f, 0.1f, 0.9f, 1f);

            Color[] result = ColorBlastPalette.ToShooterPalette(new[] { red, odd });

            Assert.AreEqual(PaletteColors.ParseHex("#D71421"), result[0]);
            Assert.AreEqual(odd, result[1]);
            Assert.IsTrue(ColorBlastPalette.TryGetShooterShadow(result[0], out Color shadow));
            Assert.AreEqual(PaletteColors.ParseHex("#432AB4"), shadow);
            Assert.IsFalse(ColorBlastPalette.TryGetShooterShadow(odd, out _));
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
                Color[] shooter = ColorBlastPalette.ToShooterPalette(colors);
                HashSet<Color> seen = new HashSet<Color>();
                for (int i = 0; i < colors.Length; i++)
                {
                    Assert.IsTrue(ColorBlastPalette.TryGetShooterShadow(shooter[i], out _), $"{Path.GetFileName(file)}: màu {picture.palette[i].color} không thuộc bảng 28 màu.");
                    Assert.IsTrue(seen.Add(shooter[i]), $"{Path.GetFileName(file)}: 2 màu trùng nhau ({picture.palette[i].color}).");
                }
            }
        }
    }
}
