using NUnit.Framework;
using UnityEngine;

namespace SnackyGo.Shared.Tests
{
    /// <summary>
    /// EditMode: SafeAreaZone.Resolve bỏ safe area lệch hệ toạ độ (Device Simulator cạnh Game view), giữ safe area của máy thật.
    /// </summary>
    public class SafeAreaResolveTests
    {
        [Test]
        public void Resolve_MayDocCoTaiTho_GiuNguyen()
        {
            Rect safe = new Rect(0f, 102f, 1125f, 2202f);
            Assert.AreEqual(safe, SafeAreaZone.Resolve(safe, 1125, 2436));
        }

        [Test]
        public void Resolve_HutCaHaiChieu_CoiNhuCaManHinh()
        {
            Rect result = SafeAreaZone.Resolve(new Rect(0f, 102f, 1125f, 2202f), 1440, 2560);
            Assert.AreEqual(new Rect(0f, 0f, 1440f, 2560f), result);
        }

        [Test]
        public void Resolve_VuotManHinh_CoiNhuCaManHinh()
        {
            Rect result = SafeAreaZone.Resolve(new Rect(0f, 102f, 1125f, 2202f), 1080, 1920);
            Assert.AreEqual(new Rect(0f, 0f, 1080f, 1920f), result);
        }
    }
}
