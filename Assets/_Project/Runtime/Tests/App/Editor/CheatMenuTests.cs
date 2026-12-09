#if !DISABLE_CHEATS
using NUnit.Framework;

namespace SnackyGo.Game.Tests
{
    public class CheatMenuTests
    {
        [Test]
        public void Tabs_KeepOrderOfFirstUse()
        {
            var menu = new CheatMenu();
            menu.Header("Level", "A");
            menu.Header("Khác", "B");
            menu.Button("Level", "x", () => { });

            Assert.AreEqual(2, menu.Tabs.Count);
            Assert.AreEqual("Level", menu.Tabs[0].Name);
            Assert.AreEqual(2, menu.Tabs[0].Items.Count);
        }

        [Test]
        public void When_AppliesUntilNextHeader()
        {
            var menu = new CheatMenu();
            bool playing = false;
            menu.Header("T", "H1");
            menu.When(() => playing, "Chỉ trong ván");
            menu.Button("T", "a", () => { });
            menu.Header("T", "H2");
            menu.Button("T", "b", () => { });

            var items = menu.Tabs[0].Items;
            Assert.IsFalse(CheatMenu.IsEnabled(items[1]));
            Assert.AreEqual("Chỉ trong ván", items[1].DisabledNote);
            Assert.IsTrue(CheatMenu.IsEnabled(items[3]));
            playing = true;
            Assert.IsTrue(CheatMenu.IsEnabled(items[1]));
        }

        [Test]
        public void Picker_ResetsToInitial_AndClamps()
        {
            var menu = new CheatMenu();
            menu.Picker("T", "Level", 1, () => 10, () => 25, ("Đổi", v => { }, false));
            menu.ResetPickers();

            CheatMenu.Item picker = menu.Tabs[0].Items[0];
            Assert.AreEqual(10, picker.Value);
            Assert.AreEqual(1, CheatMenu.Clamp(picker, -5));
        }

        [Test]
        public void Toggle_LabelShowsState_AndFlips()
        {
            var menu = new CheatMenu();
            bool on = false;
            menu.Toggle("T", "Nhạc", () => on, v => on = v);

            CheatButton b = menu.Tabs[0].Items[0].Buttons[0];
            Assert.AreEqual("Nhạc: TẮT", b.Text);
            b.Click();
            Assert.IsTrue(on);
            Assert.AreEqual("Nhạc: BẬT", b.Text);
        }
    }
}
#endif
