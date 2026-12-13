using System;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace SnackyGo.Features.Gameplay.Tests
{
    /// <summary>
    /// EditMode: kiểm thử ánh xạ lý do chặn bước đi sang thông điệp toast tiếng Việt của <see cref="GameplayUI"/>.
    /// Chạy: Window → General → Test Runner → EditMode (lọc assembly SnackyGo.Tests).
    /// </summary>
    public class GameplayUITests
    {
        [Test]
        public void MessageFor_LyDoCoToast_TraVeThongDiepDung()
        {
            Assert.AreEqual("Tray full!", GameplayUI.MessageFor(StepBlock.TrayFull));
            Assert.AreEqual("Hole is closed", GameplayUI.MessageFor(StepBlock.HoleClosed));
            Assert.AreEqual("Hole is frozen", GameplayUI.MessageFor(StepBlock.HoleFrozen));
            Assert.AreEqual("Wrong colour", GameplayUI.MessageFor(StepBlock.HoleWrongColor));
            Assert.AreEqual("Can't reach the hole", GameplayUI.MessageFor(StepBlock.GeckoCannotExit));
            Assert.AreEqual("Snake is locked", GameplayUI.MessageFor(StepBlock.GeckoCannotMove));
            Assert.AreEqual("Snake is frozen", GameplayUI.MessageFor(StepBlock.GeckoFrozen));
            Assert.AreEqual("Find all the keys first", GameplayUI.MessageFor(StepBlock.GeckoLocked));
            Assert.AreEqual("Colour still hidden", GameplayUI.MessageFor(StepBlock.GeckoHidden));
            Assert.AreEqual("Same colour only", GameplayUI.MessageFor(StepBlock.ColorFloor));
            Assert.AreEqual("Blocked", GameplayUI.MessageFor(StepBlock.Mechanic));
        }

        [Test]
        public void MessageFor_LyDoKhongHienToast_TraVeNull()
        {
            Assert.IsNull(GameplayUI.MessageFor(StepBlock.None));
            Assert.IsNull(GameplayUI.MessageFor(StepBlock.OutOfBounds));
            Assert.IsNull(GameplayUI.MessageFor(StepBlock.NotAdjacent));
            Assert.IsNull(GameplayUI.MessageFor(StepBlock.Wall));
            Assert.IsNull(GameplayUI.MessageFor(StepBlock.Self));
            Assert.IsNull(GameplayUI.MessageFor(StepBlock.Occupied));
            Assert.IsNull(GameplayUI.MessageFor(StepBlock.Obstacle));
        }

        [Test]
        public void MessageFor_MoiGiaTriStepBlock_KhongNemNgoaiLe()
        {
            Array values = Enum.GetValues(typeof(StepBlock));
            for (int i = 0; i < values.Length; i++)
            {
                StepBlock block = (StepBlock)values.GetValue(i);
                Assert.DoesNotThrow(() => GameplayUI.MessageFor(block));
            }
        }

        [Test]
        public void MechanicInfoDatabase_MacDinhCoDu4CoCheMan7Den10()
        {
            MechanicInfo hidden = MechanicInfoDatabase.GetFallback(MechanicKeys.HiddenColor);
            MechanicInfo nested = MechanicInfoDatabase.GetFallback(MechanicKeys.Nested);
            MechanicInfo floor = MechanicInfoDatabase.GetFallback(MechanicKeys.ColorFloor);
            MechanicInfo linked = MechanicInfoDatabase.GetFallback(MechanicKeys.Linked);

            Assert.AreEqual("Hidden Colour", hidden.title);
            Assert.IsFalse(string.IsNullOrEmpty(hidden.rule));

            Assert.AreEqual("Nested", nested.title);
            Assert.IsFalse(string.IsNullOrEmpty(nested.rule));

            Assert.AreEqual("Colour Floor", floor.title);
            Assert.IsFalse(string.IsNullOrEmpty(floor.rule));

            Assert.AreEqual("Linked", linked.title);
            Assert.IsFalse(string.IsNullOrEmpty(linked.rule));
        }

        [TestCase(GameOutcome.TrayFull, true, DefeatPopupKind.TrayFull)]
        [TestCase(GameOutcome.TrayFull, false, DefeatPopupKind.Lose)]
        [TestCase(GameOutcome.NoMoves, true, DefeatPopupKind.Lose)]
        [TestCase(GameOutcome.NoMoves, false, DefeatPopupKind.Lose)]
        [TestCase(GameOutcome.Won, true, DefeatPopupKind.None)]
        [TestCase(GameOutcome.None, true, DefeatPopupKind.None)]
        public void ResolveDefeatPopup_ChonDungPopupThuaTheoOutcomeVaCanContinue(
            GameOutcome outcome,
            bool canContinue,
            DefeatPopupKind expected)
        {
            Assert.AreEqual(expected, GameplayUI.ResolveDefeatPopup(outcome, canContinue));
        }

        [TestCase(0, "Level 1")]
        [TestCase(4, "Level 5")]
        [TestCase(-1, "Level 1")]
        public void LosePopup_FormatLevelTitle_HienThiDungSoMan1Based(int levelIndex, string expected)
        {
            Assert.AreEqual(expected, LosePopup.FormatLevelTitle(levelIndex));
        }

        [Test]
        public void PictureData_ToTexture_HangDauOTren_OTrongTrongSuot_XamKhiSaturation0()
        {
            var data = new PictureData { id = "t", width = 2, height = 2 };
            data.palette.Add(new PaletteEntry { key = "a", color = "#FF0000" });
            data.palette.Add(new PaletteEntry { key = "b", color = "#00FF00" });
            data.rows.Add("ab");
            data.rows.Add("a.");

            Texture2D tex = data.ToTexture();
            try
            {
                Assert.AreEqual(FilterMode.Point, tex.filterMode);
                Assert.AreEqual(new Color32(255, 0, 0, 255), (Color32)tex.GetPixel(0, 1)); // hàng 0 ("ab") ở trên cùng
                Assert.AreEqual(new Color32(0, 255, 0, 255), (Color32)tex.GetPixel(1, 1));
                Assert.AreEqual(0f, tex.GetPixel(1, 0).a);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(tex);
            }

            Texture2D grey = data.ToTexture(0f);
            try
            {
                Color g = grey.GetPixel(0, 1);
                Assert.AreEqual(g.r, g.g, 0.01f);
                Assert.AreEqual(g.g, g.b, 0.01f);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(grey);
            }
        }

        [TestCase(-1, 0)]
        [TestCase(0, 0)]
        [TestCase(1, 1)]
        [TestCase(2, 2)]
        [TestCase(3, 3)]
        [TestCase(5, 3)]
        public void WinPopup_TitleIndexForStars_KepDungPhamViAnhTieuDe(int stars, int expected)
        {
            Assert.AreEqual(expected, WinPopup.TitleIndexForStars(stars));
        }

        [TestCase(false, false, 20, 40, 20)]
        [TestCase(false, true, 20, 40, 40)]
        [TestCase(true, false, 20, 40, 0)]
        [TestCase(true, true, 20, 40, 0)]
        [TestCase(false, false, -5, 40, 0)]
        public void WinPopup_ComputeWinReward_TinhDungCoinManThuongKhoVaPlayTest(
            bool isPlayTest,
            bool isHard,
            int normalCoins,
            int hardCoins,
            int expected)
        {
            Assert.AreEqual(expected, WinPopup.ComputeWinReward(isPlayTest, isHard, normalCoins, hardCoins));
        }

        [TestCase(0, "Level 1")]
        [TestCase(3, "Level 4")]
        [TestCase(-1, "Level 1")]
        public void GameplayHUD_FormatLevelLabel_HienThiDungChuManKhongDau(int levelIndex, string expected)
        {
            Assert.AreEqual(expected, GameplayHUD.FormatLevelLabel(levelIndex));
        }

        [Test]
        public void GameplayHUD_PhaseDotColor_TruocXongDungHienTaiSauChuaToi()
        {
            Color done = Color.white;
            Color current = Color.yellow;
            Color pending = Color.gray;
            Assert.AreEqual(done, GameplayHUD.PhaseDotColor(0, 1, done, current, pending));
            Assert.AreEqual(current, GameplayHUD.PhaseDotColor(1, 1, done, current, pending));
            Assert.AreEqual(pending, GameplayHUD.PhaseDotColor(2, 1, done, current, pending));
        }

        [TestCase(-0.5f, 0)]
        [TestCase(0f, 0)]
        [TestCase(0.454f, 45)]
        [TestCase(0.456f, 46)]
        [TestCase(1f, 100)]
        [TestCase(1.5f, 100)]
        public void GameplayHUD_ComputeProgressPercent_LamTronVaKepPhamVi(float progress, int expected)
        {
            Assert.AreEqual(expected, GameplayHUD.ComputeProgressPercent(progress));
        }

        [Test]
        public void GameplayHUD_SerializedFieldsVaNullSafeHomeButton_KhongNemNgoaiLe()
        {
            GameObject root = new GameObject("TestGameplayHUD");
            root.SetActive(false);

            try
            {
                GameplayHUD hud = root.AddComponent<GameplayHUD>();

                GameObject fillObj = new GameObject("Fill");
                fillObj.transform.SetParent(root.transform, false);
                Image progressFill = fillObj.AddComponent<Image>();
                progressFill.type = Image.Type.Filled;
                progressFill.fillMethod = Image.FillMethod.Horizontal;
                progressFill.fillOrigin = (int)Image.OriginHorizontal.Left;

                GameObject levelBtnObj = new GameObject("LevelButton");
                levelBtnObj.transform.SetParent(root.transform, false);
                Button levelButton = levelBtnObj.AddComponent<Button>();

                GameObject restartBtnObj = new GameObject("RestartButton");
                restartBtnObj.transform.SetParent(root.transform, false);
                Button restartButton = restartBtnObj.AddComponent<Button>();

                SerializedObject so = new SerializedObject(hud);
                Assert.IsNotNull(so.FindProperty("levelText"), "GameplayHUD thiếu field levelText");
                Assert.IsNotNull(so.FindProperty("progressText"), "GameplayHUD thiếu field progressText");
                SerializedProperty progressFillProp = so.FindProperty("progressFill");
                SerializedProperty levelButtonProp = so.FindProperty("levelButton");
                SerializedProperty restartButtonProp = so.FindProperty("restartButton");
                SerializedProperty homeButtonProp = so.FindProperty("homeButton");

                Assert.IsNotNull(progressFillProp, "GameplayHUD thiếu field progressFill");
                Assert.IsNotNull(levelButtonProp, "GameplayHUD thiếu field levelButton");
                Assert.IsNotNull(restartButtonProp, "GameplayHUD thiếu field restartButton");
                Assert.IsNotNull(homeButtonProp, "GameplayHUD thiếu field homeButton");

                progressFillProp.objectReferenceValue = progressFill;
                levelButtonProp.objectReferenceValue = levelButton;
                restartButtonProp.objectReferenceValue = restartButton;
                homeButtonProp.objectReferenceValue = null;
                so.ApplyModifiedPropertiesWithoutUndo();

                root.SetActive(true);

                int levelClicks = 0;
                hud.LevelPillClicked += () => levelClicks++;

                Assert.DoesNotThrow(() => hud.Init(null, null));
                Assert.DoesNotThrow(() => levelButton.onClick.Invoke());
                Assert.AreEqual(0, levelClicks, "Chạm 1 lần không được mở Chọn màn");
                Assert.DoesNotThrow(() => levelButton.onClick.Invoke());
                Assert.DoesNotThrow(() => restartButton.onClick.Invoke());
                Assert.AreEqual(1, levelClicks, "Chạm đúp mở Chọn màn");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(root);
            }
        }
    }
}
