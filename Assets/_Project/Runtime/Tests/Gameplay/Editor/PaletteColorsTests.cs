using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

namespace SnackyGo.Features.Gameplay.Tests
{
    /// <summary>
    /// EditMode: kiểm thử giải mã bảng màu hex sang mảng <see cref="Color"/> trong <see cref="PaletteColors"/>.
    /// </summary>
    public class PaletteColorsTests
    {
        private const float ColorTolerance = 1e-3f;

        [SetUp]
        public void SetUp()
        {
            PaletteColors.ClearCache();
        }

        [Test]
        public void FromPicture_MaHexHopLe_GiaiMaDungKenhMau()
        {
            PictureData picture = new PictureData
            {
                id = "test_valid_hex",
                palette = new List<PaletteEntry>
                {
                    new PaletteEntry { key = "R", color = "#f23a46" },
                    new PaletteEntry { key = "G", color = "#00FF00" },
                    new PaletteEntry { key = "B", color = "#00f" },
                    new PaletteEntry { key = "A", color = "#33669980" },
                },
            };

            Color[] colors = PaletteColors.FromPicture(picture);

            Assert.AreEqual(4, colors.Length);
            AssertColorClose(new Color(0xf2 / 255f, 0x3a / 255f, 0x46 / 255f, 1f), colors[0]);
            AssertColorClose(new Color(0f, 1f, 0f, 1f), colors[1]);
            AssertColorClose(new Color(0f, 0f, 1f, 1f), colors[2]);
            AssertColorClose(new Color(0x33 / 255f, 0x66 / 255f, 0x99 / 255f, 0x80 / 255f), colors[3]);
        }

        [Test]
        public void FromPicture_MaHexThieuHoacSai_TraVeMagenta()
        {
            PictureData picture = new PictureData
            {
                id = "test_invalid_hex",
                palette = new List<PaletteEntry>
                {
                    null,
                    new PaletteEntry { key = "A", color = null },
                    new PaletteEntry { key = "B", color = "" },
                    new PaletteEntry { key = "C", color = "   " },
                    new PaletteEntry { key = "D", color = "not-a-color" },
                    new PaletteEntry { key = "E", color = "#12345" },
                    new PaletteEntry { key = "F", color = "#ZZZZZZ" },
                    new PaletteEntry { key = "G", color = "ff0000" },
                },
            };

            Color[] colors = PaletteColors.FromPicture(picture);

            Assert.AreEqual(8, colors.Length);
            for (int i = 0; i < colors.Length; i++)
            {
                AssertColorClose(Color.magenta, colors[i]);
            }
        }

        [Test]
        public void FromPicture_GiuDungThuTuChiSoBangMau()
        {
            PictureData picture = new PictureData
            {
                id = "test_order",
                palette = new List<PaletteEntry>
                {
                    new PaletteEntry { key = "0", color = "#112233" },
                    new PaletteEntry { key = "1", color = "sai_mau" },
                    new PaletteEntry { key = "2", color = "#445566" },
                    new PaletteEntry { key = "3", color = "#778899" },
                },
            };

            Color[] colors = PaletteColors.FromPicture(picture);

            Assert.AreEqual(4, colors.Length);
            AssertColorClose(new Color(0x11 / 255f, 0x22 / 255f, 0x33 / 255f, 1f), colors[0]);
            AssertColorClose(Color.magenta, colors[1]);
            AssertColorClose(new Color(0x44 / 255f, 0x55 / 255f, 0x66 / 255f, 1f), colors[2]);
            AssertColorClose(new Color(0x77 / 255f, 0x88 / 255f, 0x99 / 255f, 1f), colors[3]);
        }

        [Test]
        public void FromPicture_TranhNullHoacBangMauRong_TraVeMangRong()
        {
            Color[] nullPicture = PaletteColors.FromPicture(null);
            Color[] nullPalette = PaletteColors.FromPicture(new PictureData { palette = null });
            Color[] emptyPalette = PaletteColors.FromPicture(new PictureData { palette = new List<PaletteEntry>() });

            Assert.IsNotNull(nullPicture);
            Assert.AreEqual(0, nullPicture.Length);
            Assert.IsNotNull(nullPalette);
            Assert.AreEqual(0, nullPalette.Length);
            Assert.IsNotNull(emptyPalette);
            Assert.AreEqual(0, emptyPalette.Length);
        }

        [Test]
        public void FromPicture_GoiLaiCungTranh_TraVeBanCache()
        {
            PictureData picture = new PictureData
            {
                id = "test_cache",
                palette = new List<PaletteEntry>
                {
                    new PaletteEntry { key = "R", color = "#ff0000" },
                },
            };

            Color[] first = PaletteColors.FromPicture(picture);
            Color[] second = PaletteColors.FromPicture(picture);

            Assert.AreSame(first, second);
        }

        private static void AssertColorClose(Color expected, Color actual)
        {
            Assert.AreEqual(expected.r, actual.r, ColorTolerance, "Kênh R không khớp.");
            Assert.AreEqual(expected.g, actual.g, ColorTolerance, "Kênh G không khớp.");
            Assert.AreEqual(expected.b, actual.b, ColorTolerance, "Kênh B không khớp.");
            Assert.AreEqual(expected.a, actual.a, ColorTolerance, "Kênh A không khớp.");
        }
    }
}
