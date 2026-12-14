using System;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;
using SnackyGo.Features.Shop;
using SnackyGo.Features.Teams;
using SnackyGo.Shared;

namespace SnackyGo.Game
{
    /// <summary>
    /// Dựng nội dung 4 tab Main Menu (Shop, Xếp hạng, Đội, Album), thay màn khóa LockedTabPanel.
    /// Shop / Xếp hạng / Đội chép bố cục prefab TestProject; ảnh vẽ mới trong Source/Art/UI/MenuTabs.
    /// Chạy lại được: dựng trong MainMenu.prefab (mở bằng LoadPrefabContents), mỗi lần xóa nội dung cũ trong UIZone của tab
    /// rồi dựng lại, gán script + tham chiếu, cập nhật MainMenuNavigator.menuPanels; sau đó gán GameBootstrap trong scene,
    /// tạo TeamsDatabase (Data/Config) nếu chưa có. Mở scene Main rồi chạy Tools/SnackyGo/UI/Build Menu Tabs.
    /// </summary>
    public static class MenuTabsBuilder
    {
        private const string Kit = "Assets/_Project/Source/Art/UI/Kit/";
        private const string MenuArt = "Assets/_Project/Source/Art/UI/MenuTabs/";
        private const string FontDir = "Assets/_Project/Source/Art/Fonts/LilitaOne/";
        private const string MenuPrefabPath = "Assets/_Project/Prefabs/UI/Menu/UI/Screens/Home/MainMenu.prefab";
        private const string TeamsDbPath = "Assets/_Project/Data/Config/TeamsDatabase.asset";
        private const float BottomMargin = 250f; // chừa thanh tab dưới (như TestProject)
        private static readonly Color Cocoa = new Color32(0x5A, 0x2F, 0x1A, 0xFF);
        private static readonly Color CocoaSoft = new Color32(0x8A, 0x5A, 0x3C, 0xFF);
        private static readonly Color Tint = new Color32(0xFF, 0xEB, 0xD2, 0xD9);

        private static TMP_FontAsset _font;
        private static int _layer;

        [MenuItem("Tools/SnackyGo/UI/Build Menu Tabs", priority = 104)]
        public static void Build()
        {
            var boot = UnityEngine.Object.FindObjectOfType<GameBootstrap>(true);
            if (boot == null)
            {
                Debug.LogError("[MenuTabsBuilder] Cần mở scene Main (thiếu GameBootstrap)");
                return;
            }

            GameObject prefabRoot = PrefabUtility.LoadPrefabContents(MenuPrefabPath);
            var nav = prefabRoot.GetComponentInChildren<MainMenuNavigator>(true);
            _font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(FontDir + "VN-Lilita-One SDF.asset");
            var navSo = new SerializedObject(nav);
            SerializedProperty panels = navSo.FindProperty("menuPanels");

            var shop = BuildShop(Panel(panels, MainMenuNavigator.ShopTab));
            var board = BuildLeaderboard(Panel(panels, MainMenuNavigator.RankTab));
            var teams = BuildTeams(Panel(panels, MainMenuNavigator.TeamsTab));
            var album = BuildAlbum(Panel(panels, MainMenuNavigator.CollectionTab));

            panels.GetArrayElementAtIndex(MainMenuNavigator.ShopTab).objectReferenceValue = shop;
            panels.GetArrayElementAtIndex(MainMenuNavigator.RankTab).objectReferenceValue = board;
            panels.GetArrayElementAtIndex(MainMenuNavigator.TeamsTab).objectReferenceValue = teams;
            panels.GetArrayElementAtIndex(MainMenuNavigator.CollectionTab).objectReferenceValue = album;
            navSo.ApplyModifiedPropertiesWithoutUndo();
            PrefabUtility.SaveAsPrefabAsset(prefabRoot, MenuPrefabPath);
            PrefabUtility.UnloadPrefabContents(prefabRoot);

            // Gán panel của instance trong scene cho GameBootstrap
            var bootSo = new SerializedObject(boot);
            bootSo.FindProperty("shopPanel").objectReferenceValue = UnityEngine.Object.FindObjectOfType<ShopPanel>(true);
            bootSo.FindProperty("leaderboardPanel").objectReferenceValue = UnityEngine.Object.FindObjectOfType<LeaderboardPanel>(true);
            bootSo.FindProperty("teamsPanel").objectReferenceValue = UnityEngine.Object.FindObjectOfType<TeamsPanel>(true);
            bootSo.FindProperty("albumPanel").objectReferenceValue = UnityEngine.Object.FindObjectOfType<AlbumPanel>(true);
            bootSo.FindProperty("confirmPopup").objectReferenceValue = UnityEngine.Object.FindObjectOfType<ConfirmPopup>(true);
            bootSo.ApplyModifiedPropertiesWithoutUndo();

            EnsureTeamsDatabase(boot);
            SetShopIcons(boot);

            EditorSceneManager.MarkSceneDirty(boot.gameObject.scene);
            EditorSceneManager.SaveScene(boot.gameObject.scene);
            Debug.Log("[MenuTabsBuilder] Đã dựng 4 tab: Shop, Leaderboard, Teams, Album");
        }

        // ---------- Tab ----------
        // Bố cục chép theo prefab TestProject (ShopPanel / LeaderboardPanel / TeamsPanel): cùng cây, vị trí, kích thước;
        // ảnh vẽ mới trong Source/Art/UI/MenuTabs (không dùng ảnh của TestProject).

        private static ShopPanel BuildShop(GameObject go)
        {
            Transform zone = Prepare(go);
            RectTransform awning = New("Header", zone);
            awning.anchorMin = new Vector2(0f, 1f);
            awning.anchorMax = new Vector2(1f, 1f);
            awning.pivot = new Vector2(0.5f, 1f);
            awning.anchoredPosition = Vector2.zero;
            awning.sizeDelta = new Vector2(0f, 245f);
            Img(awning, "SH_Awning", 0f);
            TMP_Text title = Text(awning, "Title", "Shop", 96f, "Outline Red", Color.white, TextAlignmentOptions.Center);
            Place(title.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -105f), new Vector2(700f, 130f));

            RectTransform content = Scroll(StretchArea(zone, "Scroll", -250f), 30f, false, false);
            var v = content.GetComponent<VerticalLayoutGroup>();
            v.padding = new RectOffset(40, 40, 20, 40);
            v.childControlHeight = true;
            v.childAlignment = TextAnchor.UpperCenter;

            SectionHeader(content, "Header_Bundles", "SH_SectionGreen", "Bundles", "Outline Green");
            RectTransform bundles = New("Bundles", content);
            var bv = bundles.gameObject.AddComponent<VerticalLayoutGroup>();
            bv.spacing = 30f;
            bv.childControlWidth = true;
            bv.childControlHeight = true;
            bv.childForceExpandWidth = true;
            bv.childForceExpandHeight = false;
            ShopCardView starter = BundleCard(bundles);
            ShopCardView noAds = NoAdsCard(bundles);

            SectionHeader(content, "Header_Coins", "SH_SectionOrange", "Coins", "Outline Brown");
            RectTransform grid = New("CoinGrid", content);
            var g = grid.gameObject.AddComponent<GridLayoutGroup>();
            g.cellSize = new Vector2(300f, 400f);
            g.spacing = new Vector2(30f, 40f);
            g.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
            g.constraintCount = 3;
            g.childAlignment = TextAnchor.UpperCenter;
            ShopCardView coin = CoinCard(grid);

            var panel = Swap<ShopPanel>(go);
            Set(panel, "content", bundles);
            Set(panel, "cardTemplate", coin);
            Set(panel, "coinContent", grid);
            Set(panel, "starterTemplate", starter);
            Set(panel, "noAdsTemplate", noAds);
            return panel;
        }

        private static void SectionHeader(Transform parent, string name, string sprite, string label, string mat)
        {
            RectTransform rt = New(name, parent);
            rt.gameObject.AddComponent<LayoutElement>().preferredHeight = 100f;
            Img(rt, sprite, 1f);
            TMP_Text t = Text(rt, "Label", label, 60f, mat, Color.white, TextAlignmentOptions.Center);
            Stretch(t.rectTransform, 20f, 20f, 4f, 14f);
        }

        // Thẻ xu 300×400 (ShopCoinCard): số xu trên, cọc xu giữa, nút mua xanh dưới
        private static ShopCardView CoinCard(Transform parent)
        {
            RectTransform card = New("CoinCardTemplate", parent);
            Img(card, "SH_CoinCard", 1f);
            TMP_Text amount = Text(card, "CoinAmount", "+500 coins", 44f, "Outline Navy", Color.white, TextAlignmentOptions.Center);
            Place(amount.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -55f), new Vector2(270f, 70f));
            AutoSize(amount, 28f, 44f);
            RectTransform glow = Place(New("Light", card), new Vector2(0.5f, 0.5f), new Vector2(0f, 20f), new Vector2(300f, 300f));
            Img(glow, "FX_Light", 0f).color = new Color(1f, 1f, 1f, 0.7f);
            Image icon = Img(Place(New("Icon", card), new Vector2(0.5f, 0.5f), new Vector2(0f, 20f), new Vector2(230f, 200f)), "SH_Coin4", 0f);
            icon.preserveAspect = true;
            Button buy = KitButton(card, "BuyButton", "UI_ButtonGreen", "22.000đ", "Outline Green", new Vector2(0.5f, 0f), new Vector2(0f, 75f), new Vector2(260f, 120f), out TMP_Text price);
            RectTransform badge = Place(New("BestValue", card), new Vector2(1f, 1f), new Vector2(-10f, 30f), new Vector2(130f, 130f));
            badge.localEulerAngles = new Vector3(0f, 0f, -12f);
            Img(badge, "SH_Burst", 0f).preserveAspect = true;
            TMP_Text badgeText = Text(badge, "Label", "Best value", 34f, "Outline Purple", Color.white, TextAlignmentOptions.Center);
            Stretch(badgeText.rectTransform, 22f, 22f, 30f, 30f);
            badgeText.enableWordWrapping = true;
            AutoSize(badgeText, 20f, 34f);

            var view = card.gameObject.AddComponent<ShopCardView>();
            Set(view, "iconImage", icon);
            Set(view, "descriptionText", amount);
            Set(view, "buyButton", buy);
            Set(view, "priceText", price);
            Set(view, "bestValueBadge", badge.gameObject);
            Set(view, "bestValueText", badgeText);
            card.gameObject.SetActive(false);
            return view;
        }

        // Thẻ gói lớn 1000×490 (ShopBundleCard): linh vật + ánh sáng bên trái, ô quà bên phải, nút mua to
        private static ShopCardView BundleCard(Transform parent)
        {
            RectTransform card = New("BundleCardTemplate", parent);
            card.gameObject.AddComponent<LayoutElement>().preferredHeight = 520f;
            Img(card, "SH_BundleBG", 1f);
            Pattern(card);
            RectTransform main = Place(New("MainItem", card), new Vector2(0f, 1f), new Vector2(215f, -235f), new Vector2(330f, 330f));
            Img(Place(New("Light", main), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(460f, 460f)), "FX_GlowRays", 0f).color = new Color(1f, 1f, 1f, 0.45f);
            Image icon = Img(Place(New("Icon", main), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(300f, 330f)), "SH_Mascot", 0f);
            icon.preserveAspect = true;
            TMP_Text title = Text(card, "Title", "Starter Pack", 70f, "Outline Purple", Color.white, TextAlignmentOptions.Center);
            Place(title.rectTransform, new Vector2(1f, 1f), new Vector2(-290f, -75f), new Vector2(540f, 90f));
            AutoSize(title, 44f, 70f);
            RectTransform coins = Place(New("CoinPanel", card), new Vector2(1f, 1f), new Vector2(-425f, -230f), new Vector2(250f, 190f));
            Img(coins, "SH_BundleTile", 1f);
            Img(Place(New("Icon", coins), new Vector2(0.5f, 0.5f), new Vector2(0f, 6f), new Vector2(190f, 160f)), "SH_Coin5", 0f).preserveAspect = true;
            RectTransform ads = Place(New("BoosterPanel", card), new Vector2(1f, 1f), new Vector2(-155f, -230f), new Vector2(250f, 190f));
            Img(ads, "SH_BundleTile", 1f);
            Img(Place(New("Icon", ads), new Vector2(0.5f, 0.5f), new Vector2(0f, 4f), new Vector2(160f, 160f)), "SH_NoAds", 0f).preserveAspect = true;
            TMP_Text desc = Text(card, "Description", "+1.000 coins + No ads", 38f, "Outline Purple", Color.white, TextAlignmentOptions.Center);
            Place(desc.rectTransform, new Vector2(0f, 0f), new Vector2(215f, 55f), new Vector2(390f, 60f));
            AutoSize(desc, 24f, 38f);
            Button buy = KitButton(card, "BuyButton", "UI_ButtonGreen", "59.000đ", "Outline Green", new Vector2(1f, 0f), new Vector2(-290f, 85f), new Vector2(360f, 140f), out TMP_Text price);

            var view = card.gameObject.AddComponent<ShopCardView>();
            Set(view, "iconImage", icon);
            Set(view, "titleText", title);
            Set(view, "descriptionText", desc);
            Set(view, "buyButton", buy);
            Set(view, "priceText", price);
            card.gameObject.SetActive(false);
            return view;
        }

        // Thẻ No Ads 1000×420 (ShopRemoveAdsCard): icon + ánh sáng trái, tiêu đề, ô mô tả, nút mua
        private static ShopCardView NoAdsCard(Transform parent)
        {
            RectTransform card = New("NoAdsCardTemplate", parent);
            card.gameObject.AddComponent<LayoutElement>().preferredHeight = 420f;
            Img(card, "SH_NoAdsBG", 1f);
            Pattern(card);
            Img(Place(New("Light", card), new Vector2(0f, 0.5f), new Vector2(215f, 10f), new Vector2(420f, 420f)), "FX_Light", 0f).color = new Color(1f, 1f, 1f, 0.8f);
            Image icon = Img(Place(New("Icon", card), new Vector2(0f, 0.5f), new Vector2(215f, 10f), new Vector2(270f, 270f)), "SH_NoAds", 0f);
            icon.preserveAspect = true;
            TMP_Text title = Text(card, "Title", "No Ads", 72f, "Outline Purple", Color.white, TextAlignmentOptions.Center);
            Place(title.rectTransform, new Vector2(1f, 1f), new Vector2(-290f, -70f), new Vector2(520f, 90f));
            RectTransform info = Place(New("Info", card), new Vector2(1f, 1f), new Vector2(-290f, -180f), new Vector2(520f, 120f));
            Img(info, "SH_NoAdsTile", 1f);
            TMP_Text desc = Text(info, "Description", "No more ads", 42f, "Outline Purple", Color.white, TextAlignmentOptions.Center);
            Stretch(desc.rectTransform, 20f, 20f, 10f, 16f);
            AutoSize(desc, 26f, 42f);
            Button buy = KitButton(card, "BuyButton", "UI_ButtonGreen", "49.000đ", "Outline Green", new Vector2(1f, 0f), new Vector2(-290f, 80f), new Vector2(320f, 120f), out TMP_Text price);

            var view = card.gameObject.AddComponent<ShopCardView>();
            Set(view, "iconImage", icon);
            Set(view, "titleText", title);
            Set(view, "descriptionText", desc);
            Set(view, "buyButton", buy);
            Set(view, "priceText", price);
            card.gameObject.SetActive(false);
            return view;
        }

        private static void Pattern(RectTransform card)
        {
            RectTransform rt = New("PatternFx", card);
            Stretch(rt, 14f, 14f, 14f, 22f);
            Image img = Img(rt, "FX_Diamond", 0f);
            img.type = Image.Type.Tiled;
            img.color = new Color(1f, 1f, 1f, 0.35f);
        }

        private static LeaderboardPanel BuildLeaderboard(GameObject go)
        {
            Transform zone = Prepare(go);
            Header(zone, "Leaderboard");

            Button weeklyBtn = SubTab(zone, "BtnWeekly", "Weekly", -300f, out GameObject weeklyOn);
            RectTransform timer = Place(New("Timer", weeklyBtn.transform), new Vector2(0.5f, 0.5f), new Vector2(0f, -64f), new Vector2(200f, 64f));
            Img(timer, "LB_TimerBar", 1f);
            Img(Place(New("Clock", timer), new Vector2(0.5f, 0.5f), new Vector2(-70f, 3f), new Vector2(58f, 64f)), "LB_Clock", 0f).preserveAspect = true;
            TMP_Text timerText = Text(timer, "Time", "1d 18h", 34f, "Plain", Cocoa, TextAlignmentOptions.Center);
            Place(timerText.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(20f, 0f), new Vector2(120f, 44f));
            AutoSize(timerText, 20f, 34f);
            Button playersBtn = SubTab(zone, "BtnPlayers", "Players", 0f, out GameObject playersOn);
            Button teamsBtn = SubTab(zone, "BtnTeams", "Teams", 300f, out GameObject teamsOn);

            // Khung cuộc thi tuần: nền xanh viền vàng, rèm 2 bên, tia sáng, bục 3 người, bảng tên trên
            RectTransform card = New("WeeklyCard", zone);
            card.anchorMin = new Vector2(0f, 1f);
            card.anchorMax = new Vector2(1f, 1f);
            card.pivot = new Vector2(0.5f, 1f);
            card.anchoredPosition = new Vector2(0f, -440f);
            card.sizeDelta = new Vector2(-40f, 674f);
            RectTransform bg = New("BG", card);
            StretchFull(bg);
            Img(bg, "LB_WeeklyBG", 1f);
            RectTransform curtainL = Place(New("CurtainLeft", card), new Vector2(0f, 0.5f), new Vector2(100f, 0f), new Vector2(170f, 630f));
            Img(curtainL, "LB_Curtain", 0f);
            RectTransform curtainR = Place(New("CurtainRight", card), new Vector2(1f, 0.5f), new Vector2(-100f, 0f), new Vector2(170f, 630f));
            Img(curtainR, "LB_Curtain", 0f);
            curtainR.localScale = new Vector3(-1f, 1f, 1f);
            RectTransform inner = New("Inner", card);
            Stretch(inner, 25f, 25f, 25f, 25f);
            Img(Place(New("Glow", inner), new Vector2(0.5f, 0.5f), new Vector2(0f, -40f), new Vector2(1000f, 1000f)), "FX_GlowRays", 0f).color = new Color(1f, 1f, 1f, 0.35f);
            RectTransform podium = Place(New("Podium", inner), new Vector2(0.5f, 0f), new Vector2(0f, 300f), new Vector2(990f, 600f));

            var names = new TMP_Text[3];
            var scores = new TMP_Text[3];
            var avatars = new Image[3];
            // thứ tự dựng 2, 3, 1 để hạng 1 vẽ trên cùng (như bản gốc); mảng vẫn theo hạng 1, 2, 3
            int[] order = { 1, 2, 0 };
            float[] x = { 0f, -320f, 320f };
            float[] h = { 442f, 345f, 321f };
            string[] chest = { "LB_ChestGold", "LB_ChestSilver", "LB_ChestBronze" };
            foreach (int i in order)
            {
                RectTransform top = New("Top" + (i + 1), podium);
                top.anchorMin = top.anchorMax = new Vector2(0.5f, 0f);
                top.pivot = new Vector2(0.5f, 0f);
                top.anchoredPosition = new Vector2(x[i], 0f);
                top.sizeDelta = new Vector2(300f, h[i]);
                Img(top, "LB_Podium" + (i + 1), 0f);
                float lift = i == 0 ? -19f : 0f; // hạng 1 cao hơn: avatar / tên lệch xuống như bản gốc
                float cy = h[i] * 0.5f;
                Img(Place(New("Chest", top), new Vector2(0.5f, 0.5f), new Vector2(0f, cy + 88f), new Vector2(240f, 185f)), chest[i], 0f).preserveAspect = true;
                avatars[i] = Avatar(top, new Vector2(0f, 58f + lift), 124f);
                Img(Place(New("Tag", top), new Vector2(0.5f, 0.5f), new Vector2(82f, 120f + lift), new Vector2(66f, 90f)), "LB_Tag" + (i + 1), 0f).preserveAspect = true;
                names[i] = Text(top, "Name", "Player", 40f, "Plain", Cocoa, TextAlignmentOptions.Center);
                Place(names[i].rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0f, -48f + lift * 2f), new Vector2(260f, 56f));
                AutoSize(names[i], 24f, 40f);
                RectTransform pill = Place(New("ScoreBg", top), new Vector2(0.5f, 0.5f), new Vector2(0f, -115f + lift * 1.1f), new Vector2(160f, 56f));
                Img(pill, "LB_ScorePill", 1f);
                scores[i] = Text(pill, "Score", "0", 36f, "Plain", Cocoa, TextAlignmentOptions.Center);
                Stretch(scores[i].rectTransform, 8f, 8f, 4f, 8f);
            }
            RectTransform plaque = Place(New("Header", card), new Vector2(0.5f, 1f), new Vector2(0f, 0f), new Vector2(658f, 143f));
            Img(plaque, "LB_Plaque", 1f);
            TMP_Text plaqueText = Text(plaque, "Title", "Weekly Contest", 64f, "Outline Navy", Color.white, TextAlignmentOptions.Center);
            Stretch(plaqueText.rectTransform, 40f, 40f, 14f, 30f);
            AutoSize(plaqueText, 40f, 64f);

            RectTransform list = StretchArea(zone, "List", -1125f);
            RectTransform content = Scroll(list, 12f, false, false);
            LeaderboardRow row = Row(content);

            var panel = Swap<LeaderboardPanel>(go);
            SetArray(panel, "tabButtons", new UnityEngine.Object[] { weeklyBtn, playersBtn, teamsBtn });
            SetArray(panel, "tabActive", new UnityEngine.Object[] { weeklyOn, playersOn, teamsOn });
            Set(panel, "podium", card.gameObject);
            Set(panel, "listArea", list);
            SetFloat(panel, "listTopWeekly", -1125f);
            SetFloat(panel, "listTopAllTime", -440f);
            SetArray(panel, "podiumNames", names);
            SetArray(panel, "podiumScores", scores);
            SetArray(panel, "podiumAvatars", avatars);
            Set(panel, "rowTemplate", row);
            Set(panel, "timerText", timerText);
            SetArray(panel, "avatars", new UnityEngine.Object[] { Sprite("UI_AvatarDefault") });
            return panel;
        }

        // Dòng xếp hạng 182 (PosBar): ô hạng, avatar, tên, ô điểm, viền sáng người chơi
        private static LeaderboardRow Row(RectTransform content)
        {
            RectTransform row = RowBase(content, "RowTemplate", 182f, out GameObject hl, out TMP_Text rank);
            Image avatar = Avatar(row, Vector2.zero, 124f);
            Left((RectTransform)avatar.transform.parent.parent, 185f, 5f);
            TMP_Text name = Text(row, "Name", "Player", 46f, "Plain", Cocoa, TextAlignmentOptions.Left);
            Stretch(name.rectTransform, 265f, 230f, 50f, 60f);
            AutoSize(name, 28f, 46f);
            RectTransform point = Place(New("Point", row), new Vector2(1f, 0.5f), new Vector2(-105f, 0f), new Vector2(170f, 136f));
            Img(point, "LB_PointSlot", 1f);
            TMP_Text score = Text(point, "Score", "0", 50f, "Outline Brown", Color.white, TextAlignmentOptions.Center);
            Stretch(score.rectTransform, 10f, 10f, 10f, 16f);
            AutoSize(score, 28f, 50f);
            var view = row.gameObject.AddComponent<LeaderboardRow>();
            Set(view, "rankText", rank);
            Set(view, "avatar", avatar);
            Set(view, "nameText", name);
            Set(view, "scoreText", score);
            Set(view, "highlight", hl);
            row.gameObject.SetActive(false);
            return view;
        }

        /// <summary>Nền dòng (PosBar) + ô hạng bên trái + viền sáng (tắt sẵn).</summary>
        private static RectTransform RowBase(RectTransform content, string name, float height, out GameObject highlight, out TMP_Text rank)
        {
            RectTransform row = New(name, content);
            Size(row, 0f, height);
            Img(row, "LB_RowBar", 1f);
            RectTransform frame = Place(New("RankFrame", row), new Vector2(0f, 0.5f), new Vector2(65f, 7f), new Vector2(100f, height - 26f));
            Img(frame, "LB_RankBox", 1f);
            rank = Text(frame, "Rank", "4", 54f, "Outline Brown", Color.white, TextAlignmentOptions.Center);
            Stretch(rank.rectTransform, 4f, 4f, 10f, 16f);
            AutoSize(rank, 28f, 54f);
            RectTransform hl = New("Highlight", row);
            Stretch(hl, -15f, -15f, -15f, -15f);
            Img(hl, "LB_Highlight", 1f);
            hl.gameObject.SetActive(false);
            highlight = hl.gameObject;
            return row;
        }

        private static TeamsPanel BuildTeams(GameObject go)
        {
            Transform zone = Prepare(go);
            RectTransform header = Header(zone, "Teams");

            RectTransform tabs = New("Tabs", zone);
            StretchFull(tabs);
            Button btnTeams = SubTab(tabs, "BtnTeams", "Teams", -300f, out GameObject teamsOn);
            Button btnSearch = SubTab(tabs, "BtnSearch", "Search", 0f, out GameObject searchOn);
            Button btnCreate = SubTab(tabs, "BtnCreate", "Create", 300f, out GameObject createOn);

            RectTransform pages = New("Pages", zone);
            StretchFull(pages);

            // --- Trang Teams: danh sách đội
            RectTransform teamsPage = Page(pages, "TeamsPage", -400f);
            RectTransform teamsContent = Scroll(teamsPage, 12f, false, false);
            TeamRow rowTemplate = TeamRowTemplate(teamsContent);

            // --- Trang Search
            RectTransform searchPage = Page(pages, "SearchPage", -400f);
            RectTransform bar = New("Searchbar", searchPage);
            bar.anchorMin = new Vector2(0f, 1f);
            bar.anchorMax = new Vector2(1f, 1f);
            bar.pivot = new Vector2(0.5f, 0.5f);
            bar.anchoredPosition = new Vector2(0f, -90f);
            bar.sizeDelta = new Vector2(0f, 170f);
            Img(bar, "TM_SearchBar", 1f);
            TMP_InputField searchInput = Input(bar, "Input", "Team name...", false, 24);
            Stretch((RectTransform)searchInput.transform, 40f, 360f, 35f, 35f);
            Button searchButton = KitButton(bar, "SearchButton", "UI_ButtonGreen", "Search", "Outline Green", new Vector2(1f, 0.5f), new Vector2(-175f, 4f), new Vector2(285f, 110f), out TMP_Text _);
            RectTransform results = New("Results", searchPage);
            Stretch(results, 0f, 0f, 190f, 0f);
            RectTransform searchContent = Scroll(results, 12f, false, false);
            TMP_Text empty = Text(results, "Empty", "No team found", 46f, "Plain", CocoaSoft, TextAlignmentOptions.Center);
            empty.rectTransform.anchorMin = new Vector2(0f, 1f);
            empty.rectTransform.anchorMax = new Vector2(1f, 1f);
            empty.rectTransform.anchoredPosition = new Vector2(0f, -120f);
            empty.rectTransform.sizeDelta = new Vector2(0f, 100f);
            empty.gameObject.SetActive(false);

            // --- Trang Create: form tạo đội
            RectTransform createPage = Page(pages, "CreatePage", -400f);
            RectTransform form = New("Form", createPage);
            form.anchorMin = form.anchorMax = new Vector2(0.5f, 1f);
            form.pivot = new Vector2(0.5f, 1f);
            form.anchoredPosition = new Vector2(0f, -40f);
            form.sizeDelta = new Vector2(1010f, 1020f);
            Img(form, "TM_Form", 1f);
            FormLabel(form, "TeamLogo", "Team Logo", -110f);
            RectTransform logoRt = Place(New("Logo", form), new Vector2(0.5f, 1f), new Vector2(120f, -110f), new Vector2(160f, 176f));
            Image createLogo = Img(logoRt, "TM_Logo01", 0f);
            createLogo.preserveAspect = true;
            createLogo.raycastTarget = true;
            Button logoButton = logoRt.gameObject.AddComponent<Button>();
            logoButton.targetGraphic = createLogo;
            logoRt.gameObject.AddComponent<ButtonPress>();
            Img(Place(New("Edit", logoRt), new Vector2(1f, 0f), new Vector2(-10f, 25f), new Vector2(60f, 60f)), "UI_RoundGreen", 0f).preserveAspect = true;
            FormLabel(form, "TeamName", "Team Name", -270f);
            TMP_InputField nameInput = Input(form, "NameInput", "Team name", false, 20);
            RightTop((RectTransform)nameInput.transform, -40f, -218f, 600f, 104f);
            FormLabel(form, "Description", "Description", -370f);
            TMP_InputField descInput = Input(form, "DescriptionInput", "Say hi to your team", true, 120);
            RightTop((RectTransform)descInput.transform, -40f, -335f, 600f, 240f);
            FormLabel(form, "RequiredLevel", "Required Level", -680f);
            RectTransform levelBox = Place(New("LevelBox", form), new Vector2(1f, 1f), new Vector2(-248f, -680f), new Vector2(260f, 104f));
            Img(levelBox, "TM_DetailSlot", 1f);
            TMP_Text levelText = Text(levelBox, "Value", "1", 54f, "Outline Brown", Color.white, TextAlignmentOptions.Center);
            Stretch(levelText.rectTransform, 10f, 10f, 6f, 14f);
            Button levelPrev = ArrowButton(form, "LevelPrev", "<", -444f, -680f);
            Button levelNext = ArrowButton(form, "LevelNext", ">", -60f, -680f);
            Button createButton = KitButton(form, "CreateButton", "UI_ButtonGreen", "Create", "Outline Green", new Vector2(0.5f, 0f), new Vector2(0f, 140f), new Vector2(430f, 172f), out TMP_Text createLabel);
            Place(createLabel.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0f, 30f), new Vector2(380f, 70f));
            TMP_Text createCost = Text(createButton.transform, "Cost", "1,000", 44f, "Outline Green", Color.white, TextAlignmentOptions.Center);
            Place(createCost.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(24f, -32f), new Vector2(300f, 60f));
            Img(Place(New("Coin", createButton.transform), new Vector2(0.5f, 0.5f), new Vector2(-90f, -30f), new Vector2(56f, 56f)), "UI_IconCoin", 0f).preserveAspect = true;

            // --- Trang Team Info
            RectTransform infoPage = Page(pages, "InfoPage", -225f);
            RectTransform infoCard = New("Card", infoPage);
            infoCard.anchorMin = new Vector2(0f, 1f);
            infoCard.anchorMax = new Vector2(1f, 1f);
            infoCard.pivot = new Vector2(0.5f, 1f);
            infoCard.anchoredPosition = Vector2.zero;
            infoCard.sizeDelta = new Vector2(0f, 600f);
            Img(infoCard, "TM_InfoCard", 1f);
            Image infoLogo = Img(Place(New("Logo", infoCard), new Vector2(0f, 1f), new Vector2(125f, -110f), new Vector2(156f, 172f)), "TM_Logo01", 0f);
            infoLogo.preserveAspect = true;
            TMP_Text infoName = Text(infoCard, "Name", "Team", 58f, "Outline Brown", Color.white, TextAlignmentOptions.Left);
            TopStrip(infoName.rectTransform, 230f, 260f, -80f, 80f);
            AutoSize(infoName, 34f, 58f);
            TMP_Text infoDesc = Text(infoCard, "Description", "-", 34f, "Plain", Cocoa, TextAlignmentOptions.Left);
            TopStrip(infoDesc.rectTransform, 230f, 260f, -150f, 70f);
            AutoSize(infoDesc, 22f, 34f);
            RectTransform cap = Place(New("Capacity", infoCard), new Vector2(1f, 1f), new Vector2(-140f, -110f), new Vector2(200f, 170f));
            TMP_Text capLabel = Text(cap, "Label", "Capacity", 36f, "Plain", Cocoa, TextAlignmentOptions.Center);
            Place(capLabel.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0f, 48f), new Vector2(200f, 60f));
            RectTransform capBox = Place(New("Box", cap), new Vector2(0.5f, 0.5f), new Vector2(0f, -35f), new Vector2(192f, 92f));
            Img(capBox, "TM_OpacitySlot", 1f);
            TMP_Text infoMembers = Text(capBox, "Value", "0/50", 46f, "Outline Brown", Color.white, TextAlignmentOptions.Center);
            Stretch(infoMembers.rectTransform, 8f, 8f, 6f, 12f);
            RectTransform stats = New("Stats", infoCard);
            TopStrip(stats, 25f, 25f, -335f, 190f);
            Img(stats, "TM_DetailSlot", 1f);
            StatLabel(stats, "TeamScore", "Team Score", 30f, 42f);
            TMP_Text infoScore = StatValue(stats, "ScoreValue", 300f, 42f);
            StatLabel(stats, "RequiredLevel", "Required Level", 30f, -42f);
            TMP_Text infoLevel = StatValue(stats, "LevelValue", 300f, -42f);
            StatLabel(stats, "Activity", "Activity", 500f, 42f);
            RectTransform dot = Place(New("ActivityDot", stats), new Vector2(0f, 0.5f), new Vector2(720f, 42f), new Vector2(40f, 40f));
            Image infoDot = Img(dot, "UI_CircleMask", 0f);
            TMP_Text infoActivity = StatValue(stats, "ActivityValue", 750f, 42f);
            StatLabel(stats, "TeamRank", "Team Rank", 500f, -42f);
            TMP_Text infoRank = StatValue(stats, "RankValue", 750f, -42f);
            Button actionButton = KitButton(infoCard, "ActionButton", "UI_ButtonGreen", "Join", "Outline Green", new Vector2(0.5f, 0f), new Vector2(0f, 85f), new Vector2(330f, 125f), out TMP_Text actionLabel);
            RectTransform members = New("Members", infoPage);
            Stretch(members, 0f, 0f, 620f, 0f);
            RectTransform memberContent = Scroll(members, 10f, false, false);
            TeamMemberRow memberTemplate = MemberRowTemplate(memberContent);
            RectTransform blocker = New("MemberMenuBlocker", infoPage);
            Stretch(blocker, -40f, -40f, -400f, -400f);
            Image blockImg = Img(blocker, null, 0f);
            blockImg.color = new Color(0f, 0f, 0f, 0f);
            blockImg.raycastTarget = true;
            Button blockerButton = blocker.gameObject.AddComponent<Button>();
            blockerButton.transition = Selectable.Transition.None;
            blocker.gameObject.AddComponent<ButtonPress>();
            blocker.gameObject.SetActive(false);
            RectTransform menu = Place(New("MemberMenu", infoPage), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(380f, 380f));
            menu.pivot = new Vector2(0.5f, 1f);
            Img(menu, "TM_MenuBox", 1f);
            Button viewProfile = KitButton(menu, "ViewProfileButton", "UI_ButtonGreen", "View Profile", "Outline Green", new Vector2(0.5f, 1f), new Vector2(0f, -110f), new Vector2(320f, 130f), out TMP_Text _);
            Button removeMember = KitButton(menu, "RemoveMemberButton", "UI_ButtonRed", "Remove", "Outline Red", new Vector2(0.5f, 1f), new Vector2(0f, -260f), new Vector2(320f, 130f), out TMP_Text _);
            menu.gameObject.SetActive(false);

            // --- Trang My Team
            RectTransform myPage = Page(pages, "MyTeamPage", -225f);
            RectTransform feed = New("Feed", myPage);
            Stretch(feed, 0f, 0f, 205f, 280f);
            RectTransform feedContent = Scroll(feed, 16f, false, false);
            var feedScroll = feed.GetComponentInChildren<NestedScrollRect>(true);
            TeamFeedRow notice = NoticeTemplate(feedContent);
            TeamFeedRow chatOther = ChatTemplate(feedContent, "ChatOtherTemplate", false);
            TeamFeedRow chatMine = ChatTemplate(feedContent, "ChatMineTemplate", true);
            TeamFeedRow request = RequestTemplate(feedContent);
            RectTransform banner = New("Banner", myPage);
            TopStrip(banner, 0f, 0f, 0f, 190f);
            banner.pivot = new Vector2(0.5f, 1f);
            banner.anchoredPosition = Vector2.zero;
            Img(banner, "UI_ButtonYellow", 244f / 190f);
            Image myLogo = Img(Place(New("Logo", banner), new Vector2(0f, 0.5f), new Vector2(115f, 4f), new Vector2(150f, 165f)), "TM_Logo01", 0f);
            myLogo.preserveAspect = true;
            TMP_Text myName = Text(banner, "Name", "Team", 58f, "Outline Brown", Color.white, TextAlignmentOptions.Left);
            Stretch(myName.rectTransform, 210f, 320f, 50f, 60f);
            AutoSize(myName, 32f, 58f);
            Button myInfo = KitButton(banner, "InfoButton", "UI_ButtonGreen", "Team Info", "Outline Green", new Vector2(1f, 0.5f), new Vector2(-160f, 4f), new Vector2(270f, 112f), out TMP_Text _);
            RectTransform chatBar = New("ChatBar", myPage);
            chatBar.anchorMin = new Vector2(0f, 0f);
            chatBar.anchorMax = new Vector2(1f, 0f);
            chatBar.pivot = new Vector2(0.5f, 0.5f);
            chatBar.anchoredPosition = new Vector2(0f, 195f);
            chatBar.sizeDelta = new Vector2(0f, 150f);
            Img(chatBar, "TM_SearchBar", 1f);
            TMP_InputField chatInput = Input(chatBar, "Input", "Say something...", false, 80);
            Stretch((RectTransform)chatInput.transform, 30f, 300f, 28f, 28f);
            Button send = KitButton(chatBar, "SendButton", "UI_ButtonGreen", "Send", "Outline Green", new Vector2(1f, 0.5f), new Vector2(-150f, 4f), new Vector2(250f, 104f), out TMP_Text _);
            chatBar.gameObject.SetActive(false);
            Button message = BigButton(myPage, "MessageButton", "UI_ButtonYellow", "Message", "Outline Brown", "TM_IconChat", new Vector2(0f, 0f), new Vector2(200f, 90f), out TMP_Text _);
            Button requestBtn = BigButton(myPage, "RequestButton", "UI_ButtonGreen", "Request", "Outline Green", "UI_IconHeart", new Vector2(1f, 0f), new Vector2(-200f, 90f), out TMP_Text requestLabel);
            Place(requestLabel.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(60f, 26f), new Vector2(230f, 70f));
            RectTransform reqTimer = Place(New("Timer", requestBtn.transform), new Vector2(0.5f, 0.5f), new Vector2(60f, -34f), new Vector2(230f, 56f));
            Img(Place(New("Clock", reqTimer), new Vector2(0f, 0.5f), new Vector2(30f, 0f), new Vector2(50f, 56f)), "LB_Clock", 0f).preserveAspect = true;
            TMP_Text reqTimerText = Text(reqTimer, "Text", "3h59m", 38f, "Outline Green", Color.white, TextAlignmentOptions.Left);
            Stretch(reqTimerText.rectTransform, 64f, 0f, 0f, 4f);
            reqTimer.gameObject.SetActive(false);

            // Đầu trang Team Info / My Team (thay Header + tab)
            RectTransform plate = Header(zone, "Team Info");
            plate.name = "TitlePlate";
            plate.sizeDelta = new Vector2(0f, 330f);
            TMP_Text plateText = plate.Find("Title").GetComponent<TMP_Text>();
            plate.gameObject.SetActive(false);
            RectTransform close = Place(New("CloseButton", zone), new Vector2(1f, 1f), new Vector2(-90f, -119f), new Vector2(100f, 100f));
            Image closeImg = Img(close, "TM_IconClose", 0f);
            closeImg.preserveAspect = true;
            closeImg.raycastTarget = true;
            Button closeButton = close.gameObject.AddComponent<Button>();
            closeButton.targetGraphic = closeImg;
            close.gameObject.AddComponent<ButtonPress>();
            close.gameObject.SetActive(false);

            searchPage.gameObject.SetActive(false);
            createPage.gameObject.SetActive(false);
            infoPage.gameObject.SetActive(false);
            myPage.gameObject.SetActive(false);

            var panel = Swap<TeamsPanel>(go);
            SetArray(panel, "avatars", new UnityEngine.Object[] { Sprite("UI_AvatarDefault") });
            SetArray(panel, "tabButtons", new UnityEngine.Object[] { btnTeams, btnSearch, btnCreate });
            SetArray(panel, "tabActive", new UnityEngine.Object[] { teamsOn, searchOn, createOn });
            Set(panel, "tabsRoot", tabs.gameObject);
            Set(panel, "listHeader", header.gameObject);
            Set(panel, "titlePlate", plate.gameObject);
            Set(panel, "titlePlateText", plateText);
            Set(panel, "closeButton", closeButton);
            Set(panel, "teamsPage", teamsPage.GetComponent<CanvasGroup>());
            Set(panel, "searchPage", searchPage.GetComponent<CanvasGroup>());
            Set(panel, "createPage", createPage.GetComponent<CanvasGroup>());
            Set(panel, "infoPage", infoPage.GetComponent<CanvasGroup>());
            Set(panel, "myTeamPage", myPage.GetComponent<CanvasGroup>());
            Set(panel, "rowTemplate", rowTemplate);
            Set(panel, "teamsContent", teamsContent);
            Set(panel, "searchContent", searchContent);
            Set(panel, "searchInput", searchInput);
            Set(panel, "searchButton", searchButton);
            Set(panel, "searchEmpty", empty.gameObject);
            Set(panel, "createLogo", createLogo);
            Set(panel, "logoButton", logoButton);
            Set(panel, "nameInput", nameInput);
            Set(panel, "descriptionInput", descInput);
            Set(panel, "levelPrev", levelPrev);
            Set(panel, "levelNext", levelNext);
            Set(panel, "levelText", levelText);
            Set(panel, "createButton", createButton);
            Set(panel, "createCostText", createCost);
            Set(panel, "infoLogo", infoLogo);
            Set(panel, "infoName", infoName);
            Set(panel, "infoMembers", infoMembers);
            Set(panel, "infoLevel", infoLevel);
            Set(panel, "infoDescription", infoDesc);
            Set(panel, "infoScore", infoScore);
            Set(panel, "infoRank", infoRank);
            Set(panel, "infoActivity", infoActivity);
            Set(panel, "infoActivityDot", infoDot);
            Set(panel, "memberTemplate", memberTemplate);
            Set(panel, "memberContent", memberContent);
            Set(panel, "actionButton", actionButton);
            Set(panel, "actionLabel", actionLabel);
            Set(panel, "joinSprite", Sprite("UI_ButtonGreen"));
            Set(panel, "leaveSprite", Sprite("UI_ButtonRed"));
            Set(panel, "joinLabelMaterial", Mat("Outline Green"));
            Set(panel, "leaveLabelMaterial", Mat("Outline Red"));
            Set(panel, "memberMenuBlocker", blockerButton);
            Set(panel, "memberMenu", menu);
            Set(panel, "viewProfileButton", viewProfile);
            Set(panel, "removeMemberButton", removeMember);
            Set(panel, "myLogo", myLogo);
            Set(panel, "myName", myName);
            Set(panel, "myInfoButton", myInfo);
            Set(panel, "feedScroll", feedScroll);
            Set(panel, "feedContent", feedContent);
            Set(panel, "noticeTemplate", notice);
            Set(panel, "chatOtherTemplate", chatOther);
            Set(panel, "chatMineTemplate", chatMine);
            Set(panel, "requestTemplate", request);
            Set(panel, "messageButton", message);
            Set(panel, "chatBar", chatBar.gameObject);
            Set(panel, "chatInput", chatInput);
            Set(panel, "sendButton", send);
            Set(panel, "requestButton", requestBtn);
            Set(panel, "requestReadySprite", Sprite("UI_ButtonGreen"));
            Set(panel, "requestWaitSprite", Sprite("UI_ButtonCream"));
            Set(panel, "requestTimer", reqTimer.gameObject);
            Set(panel, "requestTimerText", reqTimerText);
            return panel;
        }

        private static TeamRow TeamRowTemplate(RectTransform content)
        {
            RectTransform row = RowBase(content, "RowTemplate", 182f, out GameObject hl, out TMP_Text rank);
            Image logo = Img(Place(New("Logo", row), new Vector2(0f, 0.5f), new Vector2(185f, 5f), new Vector2(140f, 154f)), "TM_Logo01", 0f);
            logo.preserveAspect = true;
            TMP_Text name = Text(row, "Name", "Team", 46f, "Plain", Cocoa, TextAlignmentOptions.Left);
            Stretch(name.rectTransform, 270f, 460f, 50f, 60f);
            AutoSize(name, 26f, 46f);
            RectTransform cap = Place(New("Capacity", row), new Vector2(1f, 0.5f), new Vector2(-345f, 0f), new Vector2(190f, 150f));
            TMP_Text capLabel = Text(cap, "Label", "Capacity", 32f, "Plain", Cocoa, TextAlignmentOptions.Center);
            Place(capLabel.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0f, 36f), new Vector2(190f, 50f));
            RectTransform box = Place(New("Box", cap), new Vector2(0.5f, 0.5f), new Vector2(0f, -28f), new Vector2(150f, 64f));
            Img(box, "TM_OpacitySlot", 1f);
            TMP_Text value = Text(box, "Value", "0/50", 38f, "Outline Brown", Color.white, TextAlignmentOptions.Center);
            Stretch(value.rectTransform, 6f, 6f, 4f, 8f);
            Button view = KitButton(row, "ViewButton", "UI_ButtonGreen", "View", "Outline Green", new Vector2(1f, 0.5f), new Vector2(-125f, 0f), new Vector2(210f, 120f), out TMP_Text _);
            hl.transform.SetAsLastSibling();
            var tr = row.gameObject.AddComponent<TeamRow>();
            Set(tr, "rankText", rank);
            Set(tr, "logo", logo);
            Set(tr, "nameText", name);
            Set(tr, "capacityText", value);
            Set(tr, "viewButton", view);
            Set(tr, "mineHighlight", hl);
            Set(tr, "group", row.gameObject.AddComponent<CanvasGroup>());
            row.gameObject.SetActive(false);
            return tr;
        }

        private static TeamMemberRow MemberRowTemplate(RectTransform content)
        {
            RectTransform row = RowBase(content, "MemberTemplate", 160f, out GameObject hl, out TMP_Text rank);
            // RowBase đã có ô hạng; huy hiệu top 3 đè lên ô hạng
            RectTransform medal = Place(New("Medal", row), new Vector2(0f, 0.5f), new Vector2(65f, 6f), new Vector2(90f, 124f));
            Image medalImg = Img(medal, "LB_Tag1", 0f);
            medalImg.preserveAspect = true;
            Image avatar = Avatar(row, Vector2.zero, 112f);
            Left((RectTransform)avatar.transform.parent.parent, 180f, 4f);
            TMP_Text name = Text(row, "Name", "Player", 44f, "Plain", Cocoa, TextAlignmentOptions.Left);
            Stretch(name.rectTransform, 250f, 240f, 24f, 72f);
            AutoSize(name, 26f, 44f);
            RectTransform leader = Place(New("Leader", row), new Vector2(0f, 0.5f), new Vector2(400f, -32f), new Vector2(300f, 54f));
            TMP_Text leaderText = Text(leader, "Text", "Leader", 36f, "Outline Brown", new Color32(0xFF, 0xC8, 0x3C, 0xFF), TextAlignmentOptions.Left);
            StretchFull(leaderText.rectTransform);
            RectTransform seen = Place(New("Seen", row), new Vector2(0f, 0.5f), new Vector2(400f, -32f), new Vector2(300f, 54f));
            Img(Place(New("Dot", seen), new Vector2(0f, 0.5f), new Vector2(18f, 0f), new Vector2(30f, 30f)), "UI_CircleMask", 0f).color = new Color32(0x6C, 0xD9, 0x2E, 0xFF);
            TMP_Text seenText = Text(seen, "Text", "Online", 32f, "Plain", CocoaSoft, TextAlignmentOptions.Left);
            Stretch(seenText.rectTransform, 46f, 0f, 0f, 0f);
            TMP_Text level = Text(row, "Level", "Lv 10", 44f, "Outline Brown", Color.white, TextAlignmentOptions.Center);
            Place(level.rectTransform, new Vector2(1f, 0.5f), new Vector2(-120f, 4f), new Vector2(200f, 70f));
            hl.transform.SetAsLastSibling();
            Image bg = row.GetComponent<Image>();
            bg.raycastTarget = true;
            Button button = row.gameObject.AddComponent<Button>();
            button.targetGraphic = bg;
            row.gameObject.AddComponent<ButtonPress>();
            var mr = row.gameObject.AddComponent<TeamMemberRow>();
            Set(mr, "rankText", rank);
            Set(mr, "medal", medalImg);
            SetArray(mr, "medalSprites", new UnityEngine.Object[] { Sprite("LB_Tag1"), Sprite("LB_Tag2"), Sprite("LB_Tag3") });
            Set(mr, "avatar", avatar);
            Set(mr, "nameText", name);
            Set(mr, "levelText", level);
            Set(mr, "leaderLine", leader.gameObject);
            Set(mr, "seenLine", seen.gameObject);
            Set(mr, "seenText", seenText);
            Set(mr, "localHighlight", hl);
            Set(mr, "button", button);
            row.gameObject.SetActive(false);
            return mr;
        }

        private static TeamFeedRow NoticeTemplate(RectTransform content)
        {
            RectTransform row = New("NoticeTemplate", content);
            Size(row, 0f, 100f);
            RectTransform pill = Place(New("Bg", row), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(760f, 84f));
            Img(pill, "LB_ScorePill", 1f);
            TMP_Text msg = Text(pill, "Message", "Player joined the team.", 36f, "Plain", Cocoa, TextAlignmentOptions.Center);
            Stretch(msg.rectTransform, 30f, 30f, 6f, 10f);
            AutoSize(msg, 22f, 36f);
            var fr = row.gameObject.AddComponent<TeamFeedRow>();
            Set(fr, "messageText", msg);
            row.gameObject.SetActive(false);
            return fr;
        }

        private static TeamFeedRow ChatTemplate(RectTransform content, string name, bool mine)
        {
            RectTransform row = New(name, content);
            Size(row, 0f, 180f);
            float side = mine ? 1f : 0f;
            float sign = mine ? -1f : 1f;
            Image avatar = Avatar(row, Vector2.zero, 110f);
            RectTransform av = (RectTransform)avatar.transform.parent.parent;
            av.anchorMin = av.anchorMax = new Vector2(side, 1f);
            av.anchoredPosition = new Vector2(60f * sign, -62f);
            RectTransform bubble = New("Bubble", row);
            bubble.anchorMin = bubble.anchorMax = new Vector2(side, 1f);
            bubble.pivot = new Vector2(side, 1f);
            bubble.anchoredPosition = new Vector2(125f * sign, 0f);
            bubble.sizeDelta = new Vector2(640f, 170f);
            RectTransform bg = New("Bg", bubble);
            StretchFull(bg);
            Img(bg, mine ? "LB_TabOn" : "TM_Input", 1f);
            TMP_Text who = Text(bubble, "Name", "Player", 36f, "Plain", mine ? CocoaSoft : Cocoa, mine ? TextAlignmentOptions.Right : TextAlignmentOptions.Left);
            TopStrip(who.rectTransform, mine ? 190f : 36f, mine ? 36f : 190f, -42f, 56f);
            TMP_Text time = Text(bubble, "Time", "Just now", 28f, "Plain", CocoaSoft, mine ? TextAlignmentOptions.Left : TextAlignmentOptions.Right);
            time.rectTransform.anchorMin = time.rectTransform.anchorMax = new Vector2(1f - side, 1f);
            time.rectTransform.anchoredPosition = new Vector2(-120f * sign, -42f);
            time.rectTransform.sizeDelta = new Vector2(200f, 44f);
            TMP_Text msg = Text(bubble, "Message", "Hi", 40f, "Plain", Cocoa, mine ? TextAlignmentOptions.Right : TextAlignmentOptions.Left);
            TopStrip(msg.rectTransform, 36f, 36f, -112f, 80f);
            AutoSize(msg, 24f, 40f);
            var fr = row.gameObject.AddComponent<TeamFeedRow>();
            Set(fr, "avatar", avatar);
            Set(fr, "nameText", who);
            Set(fr, "messageText", msg);
            Set(fr, "timeText", time);
            row.gameObject.SetActive(false);
            return fr;
        }

        private static TeamFeedRow RequestTemplate(RectTransform content)
        {
            RectTransform row = New("RequestTemplate", content);
            Size(row, 0f, 300f);
            Image avatar = Avatar(row, Vector2.zero, 110f);
            RectTransform av = (RectTransform)avatar.transform.parent.parent;
            av.anchorMin = av.anchorMax = new Vector2(1f, 1f);
            av.anchoredPosition = new Vector2(-60f, -62f);
            RectTransform card = New("Card", row);
            TopStrip(card, 0f, 130f, 0f, 290f);
            card.pivot = new Vector2(0.5f, 1f);
            card.anchoredPosition = new Vector2(-65f, 0f);
            Img(card, "TM_MenuBox", 1f);
            TMP_Text asking = Text(card, "Asking", "Asking for lives!", 42f, "Plain", Cocoa, TextAlignmentOptions.Left);
            asking.rectTransform.anchorMin = asking.rectTransform.anchorMax = new Vector2(0f, 1f);
            asking.rectTransform.pivot = new Vector2(0f, 0.5f);
            asking.rectTransform.anchoredPosition = new Vector2(45f, -55f);
            asking.rectTransform.sizeDelta = new Vector2(400f, 60f);
            TMP_Text who = Text(card, "Name", "Player", 38f, "Plain", CocoaSoft, TextAlignmentOptions.Right);
            who.rectTransform.anchorMin = who.rectTransform.anchorMax = new Vector2(1f, 1f);
            who.rectTransform.pivot = new Vector2(1f, 0.5f);
            who.rectTransform.anchoredPosition = new Vector2(-45f, -55f);
            who.rectTransform.sizeDelta = new Vector2(360f, 60f);
            Img(Place(New("Heart", card), new Vector2(0f, 0f), new Vector2(100f, 95f), new Vector2(100f, 100f)), "UI_IconHeart", 0f).preserveAspect = true;
            RectTransform bar = Place(New("Bar", card), new Vector2(0f, 0f), new Vector2(460f, 95f), new Vector2(560f, 86f));
            Img(bar, "TM_DetailSlot", 1f);
            RectTransform fill = New("Fill", bar);
            fill.anchorMin = Vector2.zero;
            fill.anchorMax = new Vector2(0.4f, 1f);
            fill.offsetMin = new Vector2(8f, 8f);
            fill.offsetMax = new Vector2(-8f, -8f);
            Img(fill, "SH_SectionGreen", 1.4f);
            TMP_Text progress = Text(bar, "Text", "0/5", 44f, "Outline Brown", Color.white, TextAlignmentOptions.Center);
            Stretch(progress.rectTransform, 0f, 0f, 4f, 10f);
            var fr = row.gameObject.AddComponent<TeamFeedRow>();
            Set(fr, "avatar", avatar);
            Set(fr, "nameText", who);
            Set(fr, "progressFill", fill);
            Set(fr, "progressText", progress);
            row.gameObject.SetActive(false);
            return fr;
        }

        private static AlbumPanel BuildAlbum(GameObject go)
        {
            Transform zone = Prepare(go);
            Header(zone, "Album");
            RectTransform pill = Place(New("Progress", zone), new Vector2(0.5f, 1f), new Vector2(0f, -330f), new Vector2(330f, 96f));
            Img(pill, "UI_PillCream", 2.2f);
            RectTransform star = Place(New("Icon", pill), new Vector2(0f, 0.5f), new Vector2(30f, 4f), new Vector2(96f, 96f));
            Img(star, "UI_StarFull", 0f).preserveAspect = true;
            TMP_Text progress = Text(pill, "Count", "0/30", 46f, "Plain", Cocoa, TextAlignmentOptions.Center);
            Stretch(progress.rectTransform, 70f, 16f, 0f, 4f);

            RectTransform content = Scroll(Card(zone, -430f), 24f, true, true);
            RectTransform cell = New("CellTemplate", content);
            Img(cell, "UI_PanelCream", 3.2f);
            RectTransform picBox = Place(New("Picture", cell), new Vector2(0.5f, 1f), new Vector2(0f, -136f), new Vector2(236f, 236f));
            var raw = picBox.gameObject.AddComponent<RawImage>();
            raw.raycastTarget = false;
            RectTransform lockIcon = Place(New("Lock", cell), new Vector2(0.5f, 1f), new Vector2(0f, -136f), new Vector2(96f, 110f));
            Img(lockIcon, "UI_IconLock", 0f).preserveAspect = true;
            TMP_Text level = Text(cell, "Level", "1", 40f, "Plain", Cocoa, TextAlignmentOptions.Center);
            Place(level.rectTransform, new Vector2(0.5f, 0f), new Vector2(0f, 40f), new Vector2(240f, 56f));
            var albumCell = cell.gameObject.AddComponent<AlbumCell>();
            Set(albumCell, "picture", raw);
            Set(albumCell, "levelText", level);
            Set(albumCell, "lockIcon", lockIcon.gameObject);
            cell.gameObject.SetActive(false);

            var panel = Swap<AlbumPanel>(go);
            Set(panel, "cellTemplate", albumCell);
            Set(panel, "progressText", progress);
            return panel;
        }

        // ---------- Khung chung ----------

        private static GameObject Panel(SerializedProperty panels, int index)
        {
            var c = panels.GetArrayElementAtIndex(index).objectReferenceValue as Component;
            if (c == null) throw new InvalidOperationException("[MenuTabsBuilder] menuPanels[" + index + "] trống");
            GameObject go = c.gameObject;
            // tab khóa cũ là prefab lồng CollectionPanel: gỡ lồng để sửa cây con
            if (PrefabUtility.IsAnyPrefabInstanceRoot(go))
            {
                PrefabUtility.UnpackPrefabInstance(go, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
            }
            return go;
        }

        /// <summary>Nền (ảnh Home phủ kem), xóa nội dung cũ trong UIZone. Trả về UIZone.</summary>
        private static Transform Prepare(GameObject go)
        {
            _layer = go.layer;
            Transform zone = go.transform.Find("UIZone");
            if (zone == null) throw new InvalidOperationException("[MenuTabsBuilder] " + go.name + " thiếu UIZone");
            for (int i = zone.childCount - 1; i >= 0; i--) UnityEngine.Object.DestroyImmediate(zone.GetChild(i).gameObject);

            Transform oldBg = go.transform.Find("Background");
            if (oldBg != null) UnityEngine.Object.DestroyImmediate(oldBg.gameObject);
            RectTransform bg = New("Background", go.transform);
            bg.SetAsFirstSibling();
            StretchFull(bg);
            Image bgImg = Img(bg, null, 0f);
            bgImg.sprite = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/_Project/Source/Art/UI/Home/HomeBackground.png");
            bgImg.type = Image.Type.Simple;
            bgImg.preserveAspect = false;
            bgImg.raycastTarget = true; // nền nhận kéo để vuốt tab
            RectTransform tint = New("Tint", bg);
            StretchFull(tint);
            Image tintImg = Img(tint, null, 0f);
            tintImg.color = Tint;
            return zone;
        }

        /// <summary>Đầu trang (LeaderboardHeader): khung phủ mép trên, cao 530, nhô lên 110; tiêu đề cách mép trên 119.</summary>
        private static RectTransform Header(Transform zone, string title)
        {
            RectTransform header = New("Header", zone);
            header.anchorMin = new Vector2(0f, 1f);
            header.anchorMax = new Vector2(1f, 1f);
            header.pivot = new Vector2(0.5f, 1f);
            header.anchoredPosition = new Vector2(0f, 110f);
            header.sizeDelta = new Vector2(0f, 530f);
            Img(header, "LB_Header", 0.4f);
            TMP_Text t = Text(header, "Title", title, 96f, "Outline Brown", Color.white, TextAlignmentOptions.Center);
            Place(t.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -229f), new Vector2(860f, 130f));
            AutoSize(t, 56f, 96f);
            return header;
        }

        /// <summary>Vùng giãn ngang (lề 20) từ <paramref name="top"/> tới trên thanh tab.</summary>
        private static RectTransform StretchArea(Transform parent, string name, float top)
        {
            RectTransform rt = New(name, parent);
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.offsetMin = new Vector2(20f, BottomMargin);
            rt.offsetMax = new Vector2(-20f, top);
            return rt;
        }

        /// <summary>Trang con của tab Đội (CanvasGroup để mờ dần khi đổi trang).</summary>
        private static RectTransform Page(Transform parent, string name, float top)
        {
            RectTransform rt = StretchArea(parent, name, top);
            rt.gameObject.AddComponent<CanvasGroup>();
            return rt;
        }
        /// <summary>Thay script gốc của tab (LockedTabPanel hoặc bản dựng cũ) bằng <typeparamref name="T"/>.</summary>
        private static T Swap<T>(GameObject go) where T : MenuPanel
        {
            foreach (MenuPanel old in go.GetComponents<MenuPanel>())
            {
                if (!(old is T)) UnityEngine.Object.DestroyImmediate(old);
            }
            T panel = go.GetComponent<T>();
            if (panel == null) panel = go.AddComponent<T>();
            Set(panel, "rect", go.transform);
            return panel;
        }

        /// <summary>Khung kem từ <paramref name="top"/> tới trên thanh tab, lề ngang 40.</summary>
        private static RectTransform Card(Transform parent, float top)
        {
            RectTransform card = New("Card", parent);
            card.anchorMin = new Vector2(0f, 0f);
            card.anchorMax = new Vector2(1f, 1f);
            card.pivot = new Vector2(0.5f, 1f);
            card.offsetMin = new Vector2(40f, BottomMargin);
            card.offsetMax = new Vector2(-40f, top);
            Img(card, "UI_PanelCream", 1.4f);
            return card;
        }

        /// <summary>Danh sách cuộn dọc (NestedScrollRect: kéo ngang chuyển cho vuốt tab), trả về Content.</summary>
        private static RectTransform Scroll(RectTransform card, float spacing, bool grid, bool inset)
        {
            RectTransform scroll = New("Scroll", card);
            if (inset) Stretch(scroll, 30f, 30f, 36f, 40f);
            else StretchFull(scroll);
            RectTransform viewport = New("Viewport", scroll);
            StretchFull(viewport);
            // mờ dần ở mép cắt thay vì cắt phụt
            viewport.gameObject.AddComponent<RectMask2D>().softness = new Vector2Int(0, 60);
            Image hit = viewport.gameObject.AddComponent<Image>();
            hit.color = new Color(1f, 1f, 1f, 0f);
            RectTransform content = New("Content", viewport);
            content.anchorMin = new Vector2(0f, 1f);
            content.anchorMax = new Vector2(1f, 1f);
            content.pivot = new Vector2(0.5f, 1f);
            content.offsetMin = Vector2.zero;
            content.offsetMax = Vector2.zero;
            if (grid)
            {
                var g = content.gameObject.AddComponent<GridLayoutGroup>();
                g.cellSize = new Vector2(280f, 330f);
                g.spacing = new Vector2(spacing, spacing);
                g.padding = new RectOffset(10, 10, 10, 20);
                g.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
                g.constraintCount = 3;
                g.childAlignment = TextAnchor.UpperCenter;
            }
            else
            {
                var v = content.gameObject.AddComponent<VerticalLayoutGroup>();
                v.spacing = spacing;
                v.padding = new RectOffset(6, 6, 10, 20);
                v.childControlWidth = true;
                v.childControlHeight = false;
                v.childForceExpandWidth = true;
                v.childForceExpandHeight = false;
            }
            content.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            var sr = scroll.gameObject.AddComponent<NestedScrollRect>();
            sr.horizontal = false;
            sr.vertical = true;
            sr.viewport = viewport;
            sr.content = content;
            sr.movementType = ScrollRect.MovementType.Elastic;
            sr.scrollSensitivity = 30f;
            return content;
        }

        /// <summary>Avatar tròn: mặt nạ tròn + ảnh, vòng viền phía trên. Trả về Image ảnh avatar (cha: Mask, ông: Avatar).</summary>
        private static Image Avatar(Transform parent, Vector2 pos, float size)
        {
            RectTransform root = Place(New("Avatar", parent), new Vector2(0.5f, 0.5f), pos, new Vector2(size, size));
            RectTransform mask = Place(New("Mask", root), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(size * 0.8f, size * 0.8f));
            Img(mask, "UI_CircleMask", 0f).preserveAspect = false;
            mask.gameObject.AddComponent<Mask>().showMaskGraphic = true;
            RectTransform portrait = Place(New("Image", mask), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(size * 0.86f, size * 0.86f));
            Image img = Img(portrait, "UI_AvatarDefault", 0f);
            img.preserveAspect = true;
            RectTransform ring = Place(New("Frame", root), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(size, size));
            Img(ring, "UI_AvatarRing", 0f).preserveAspect = true;
            return img;
        }

        /// <summary>Nút tab con 300×130 tại x trên hàng y -300: nền nâu, Active vàng kem, chữ trắng viền nâu.</summary>
        private static Button SubTab(Transform parent, string name, string label, float x, out GameObject active)
        {
            RectTransform rt = Place(New(name, parent), new Vector2(0.5f, 1f), new Vector2(x, -300f), new Vector2(300f, 130f));
            Image img = Img(rt, "LB_TabOff", 1f);
            img.raycastTarget = true;
            Button b = rt.gameObject.AddComponent<Button>();
            b.targetGraphic = img;
            rt.gameObject.AddComponent<ButtonPress>();
            RectTransform on = New("Active", rt);
            StretchFull(on);
            Img(on, "LB_TabOn", 1f);
            TMP_Text t = Text(rt, "Label", label, 54f, "Outline Brown", Color.white, TextAlignmentOptions.Center);
            Stretch(t.rectTransform, 15f, 15f, 15f, 25f);
            AutoSize(t, 30f, 54f);
            active = on.gameObject;
            return b;
        }

        private static Button BigButton(Transform parent, string name, string sprite, string label, string mat, string icon, Vector2 anchor, Vector2 pos, out TMP_Text text)
        {
            Button b = KitButton(parent, name, sprite, label, mat, anchor, pos, new Vector2(400f, 175f), out text);
            Img(Place(New("Icon", b.transform), new Vector2(0f, 0.5f), new Vector2(90f, 6f), new Vector2(120f, 100f)), icon, 0f).preserveAspect = true;
            Place(text.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(60f, 8f), new Vector2(230f, 90f));
            return b;
        }

        private static Button ArrowButton(Transform parent, string name, string label, float x, float y)
        {
            Button b = KitButton(parent, name, "UI_RoundGreen", label, "Outline Green", new Vector2(1f, 1f), new Vector2(x, y), new Vector2(96f, 104f), out TMP_Text t);
            Image img = b.GetComponent<Image>();
            img.type = Image.Type.Simple;
            img.preserveAspect = true;
            t.fontSizeMax = 60f;
            return b;
        }

        private static void FormLabel(RectTransform form, string name, string text, float y)
        {
            TMP_Text t = Text(form, name, text, 44f, "Plain", Cocoa, TextAlignmentOptions.Left);
            t.rectTransform.anchorMin = t.rectTransform.anchorMax = new Vector2(0f, 1f);
            t.rectTransform.pivot = new Vector2(0f, 0.5f);
            t.rectTransform.anchoredPosition = new Vector2(40f, y);
            t.rectTransform.sizeDelta = new Vector2(330f, 90f);
        }

        private static void StatLabel(RectTransform parent, string name, string text, float x, float y)
        {
            TMP_Text t = Text(parent, name, text, 36f, "Plain", Cocoa, TextAlignmentOptions.Left);
            Left(t.rectTransform, x, y);
            t.rectTransform.pivot = new Vector2(0f, 0.5f);
            t.rectTransform.anchoredPosition = new Vector2(x, y);
            t.rectTransform.sizeDelta = new Vector2(260f, 60f);
            AutoSize(t, 24f, 36f);
        }

        private static TMP_Text StatValue(RectTransform parent, string name, float x, float y)
        {
            TMP_Text t = Text(parent, name, "0", 42f, "Outline Brown", Color.white, TextAlignmentOptions.Left);
            t.rectTransform.anchorMin = t.rectTransform.anchorMax = new Vector2(0f, 0.5f);
            t.rectTransform.pivot = new Vector2(0f, 0.5f);
            t.rectTransform.anchoredPosition = new Vector2(x, y);
            t.rectTransform.sizeDelta = new Vector2(170f, 64f);
            return t;
        }

        /// <summary>Ô nhập TMP: nền TM_Input, vùng chữ có mặt nạ, chữ gợi ý mờ.</summary>
        private static TMP_InputField Input(Transform parent, string name, string placeholder, bool multiLine, int limit)
        {
            RectTransform rt = New(name, parent);
            Image bg = Img(rt, "TM_Input", 1f);
            bg.raycastTarget = true;
            RectTransform area = New("Text Area", rt);
            Stretch(area, 24f, 24f, 10f, 10f);
            area.gameObject.AddComponent<RectMask2D>();
            TMP_Text ph = Text(area, "Placeholder", placeholder, 40f, "Plain", new Color(CocoaSoft.r, CocoaSoft.g, CocoaSoft.b, 0.6f), multiLine ? TextAlignmentOptions.TopLeft : TextAlignmentOptions.Left);
            StretchFull(ph.rectTransform);
            TMP_Text txt = Text(area, "Text", "", 40f, "Plain", Cocoa, multiLine ? TextAlignmentOptions.TopLeft : TextAlignmentOptions.Left);
            StretchFull(txt.rectTransform);
            txt.overflowMode = TextOverflowModes.Overflow;
            if (multiLine)
            {
                ph.enableWordWrapping = true;
                txt.enableWordWrapping = true;
            }
            var input = rt.gameObject.AddComponent<TMP_InputField>();
            input.targetGraphic = bg;
            input.textViewport = area;
            input.textComponent = txt;
            input.placeholder = ph;
            input.fontAsset = _font;
            input.pointSize = 40f;
            input.characterLimit = limit;
            input.lineType = multiLine ? TMP_InputField.LineType.MultiLineNewline : TMP_InputField.LineType.SingleLine;
            return input;
        }

        /// <summary>Đặt theo mép trái giữa (neo (0, 0.5)), tâm tại x.</summary>
        private static void Left(RectTransform rt, float x, float y)
        {
            rt.anchorMin = rt.anchorMax = new Vector2(0f, 0.5f);
            rt.anchoredPosition = new Vector2(x, y);
        }

        /// <summary>Neo góc phải trên, pivot (1, 1).</summary>
        private static void RightTop(RectTransform rt, float x, float y, float w, float h)
        {
            rt.anchorMin = rt.anchorMax = new Vector2(1f, 1f);
            rt.pivot = new Vector2(1f, 1f);
            rt.anchoredPosition = new Vector2(x, y);
            rt.sizeDelta = new Vector2(w, h);
        }

        /// <summary>Dải giãn ngang neo mép trên: lề trái / phải, tâm cách mép trên y, cao h.</summary>
        private static void TopStrip(RectTransform rt, float left, float right, float y, float h)
        {
            rt.anchorMin = new Vector2(0f, 1f);
            rt.anchorMax = new Vector2(1f, 1f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = new Vector2((left - right) * 0.5f, y);
            rt.sizeDelta = new Vector2(-(left + right), h);
        }

        private static void AutoSize(TMP_Text t, float min, float max)
        {
            t.enableAutoSizing = true;
            t.fontSizeMin = min;
            t.fontSizeMax = max;
        }

        private static Material Mat(string name) => AssetDatabase.LoadAssetAtPath<Material>(FontDir + "VN-Lilita-One SDF - " + name + ".mat");

        private static Button KitButton(Transform parent, string name, string sprite, string label, string mat, Vector2 anchor, Vector2 pos, Vector2 size, out TMP_Text text)
        {
            RectTransform rt = Place(New(name, parent), anchor, pos, size);
            Image img = Img(rt, sprite, 244f / size.y);
            img.raycastTarget = true;
            Button b = rt.gameObject.AddComponent<Button>();
            b.targetGraphic = img;
            var colors = b.colors;
            colors.disabledColor = new Color(0.75f, 0.75f, 0.75f, 0.8f);
            b.colors = colors;
            rt.gameObject.AddComponent<ButtonPress>();
            text = Text(rt, "Label", label, Mathf.Min(48f, size.y * 0.42f), mat, Color.white, TextAlignmentOptions.Center);
            Stretch(text.rectTransform, 16f, 16f, 8f, 20f);
            text.enableAutoSizing = true;
            text.fontSizeMin = 24f;
            text.fontSizeMax = Mathf.Min(48f, size.y * 0.42f);
            return b;
        }

        private static void EnsureTeamsDatabase(GameBootstrap boot)
        {
            var db = AssetDatabase.LoadAssetAtPath<TeamsDatabase>(TeamsDbPath);
            if (db == null)
            {
                db = ScriptableObject.CreateInstance<TeamsDatabase>();
                db.teamNames = new[] { "Snake Squad", "Noodle Gang", "Pixel Eaters", "Wiggle Crew", "Hiss Club", "Coil Kings", "Tail Chasers", "Sly Scales", "Zigzag", "Mango Bites", "Slither Stars", "Pretzel Pals", "Lucky Loops", "Bubble Boas", "Sunny Slinks", "Jelly Jaws" };
                db.teamDescriptions = new[] { "Play every day, help each other!", "Chill team, all welcome.", "We clear hard levels together.", "Active players only :)" };
                db.memberNames = new[] { "Noodle", "Ziggy", "Mango", "Pickle", "Slinky", "Biscuit", "Wasabi", "Coco", "Sprout", "Taffy", "Kiwi", "Doodle", "Pretzel", "Jelly", "Nori", "Peanut", "Bean", "Mochi", "Tofu", "Olive" };
                db.greetings = new[] { "Hi!", "Welcome!", "Hello :)", "Glad you're here!" };
                db.avatarCount = 1;
                AssetDatabase.CreateAsset(db, TeamsDbPath);
            }
            var logos = new Sprite[12];
            for (int i = 0; i < logos.Length; i++) logos[i] = Sprite("TM_Logo" + (i + 1).ToString("00"));
            db.logos = logos;
            EditorUtility.SetDirty(db);

            var bootSo = new SerializedObject(boot);
            var config = bootSo.FindProperty("config").objectReferenceValue as GameConfig;
            if (config != null && config.teams == null)
            {
                config.teams = db;
                EditorUtility.SetDirty(config);
            }
            AssetDatabase.SaveAssets();
        }

        /// <summary>Icon gói Shop theo ảnh mới: gói xu tăng dần cọc xu, No Ads, Starter = linh vật rắn.</summary>
        private static void SetShopIcons(GameBootstrap boot)
        {
            var config = new SerializedObject(boot).FindProperty("config").objectReferenceValue as GameConfig;
            if (config == null || config.shop == null) return;
            string[] coinArt = { "SH_Coin2", "SH_Coin4", "SH_Coin6" };
            int coin = 0;
            foreach (ShopProduct p in config.shop.products)
            {
                if (p == null) continue;
                if (p.kind == ShopProductKind.Coins) p.icon = Sprite(coinArt[Mathf.Min(coin++, coinArt.Length - 1)]);
                else if (p.kind == ShopProductKind.NoAds) p.icon = Sprite("SH_NoAds");
                else p.icon = Sprite("SH_Mascot");
            }
            EditorUtility.SetDirty(config.shop);
            AssetDatabase.SaveAssets();
        }

        // ---------- Tiện ích ----------

        private static RectTransform New(string name, Transform parent)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.layer = _layer;
            go.transform.SetParent(parent, false);
            return (RectTransform)go.transform;
        }

        private static RectTransform Place(RectTransform rt, Vector2 anchor, Vector2 pos, Vector2 size)
        {
            rt.anchorMin = rt.anchorMax = anchor;
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
            return rt;
        }

        private static void Size(RectTransform rt, float w, float h)
        {
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 1f);
            rt.pivot = new Vector2(0.5f, 1f);
            rt.sizeDelta = new Vector2(w, h);
        }

        private static void StretchFull(RectTransform rt) => Stretch(rt, 0f, 0f, 0f, 0f);

        private static void Stretch(RectTransform rt, float left, float right, float top, float bottom)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.offsetMin = new Vector2(left, bottom);
            rt.offsetMax = new Vector2(-right, -top);
        }

        // ảnh tab menu (MenuTabs) trước, rồi bộ kit chung
        private static Sprite Sprite(string name) =>
            AssetDatabase.LoadAssetAtPath<Sprite>(MenuArt + name + ".png") ?? AssetDatabase.LoadAssetAtPath<Sprite>(Kit + name + ".png");

        /// <summary>Ảnh kit; <paramref name="ppu"/> &gt; 0 thì cắt 9 mảnh với pixelsPerUnitMultiplier này.</summary>
        private static Image Img(RectTransform rt, string sprite, float ppu)
        {
            Image img = rt.gameObject.AddComponent<Image>();
            img.sprite = sprite != null ? Sprite(sprite) : null;
            img.raycastTarget = false;
            if (ppu > 0f)
            {
                img.type = Image.Type.Sliced;
                img.pixelsPerUnitMultiplier = ppu;
            }
            return img;
        }

        private static TMP_Text Text(Transform parent, string name, string text, float size, string mat, Color color, TextAlignmentOptions align)
        {
            RectTransform rt = New(name, parent);
            var t = rt.gameObject.AddComponent<TextMeshProUGUI>();
            t.font = _font;
            Material m = Mat(mat);
            if (m != null) t.fontSharedMaterial = m;
            t.fontSize = size;
            t.color = color;
            t.alignment = align;
            t.enableWordWrapping = false;
            t.overflowMode = TextOverflowModes.Ellipsis;
            t.raycastTarget = false;
            t.text = text;
            return t;
        }

        private static void Set(UnityEngine.Object target, string prop, UnityEngine.Object value)
        {
            var so = new SerializedObject(target);
            SerializedProperty p = so.FindProperty(prop);
            if (p == null)
            {
                Debug.LogError("[MenuTabsBuilder] " + target.GetType().Name + " không có field " + prop);
                return;
            }
            p.objectReferenceValue = value;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void SetArray(UnityEngine.Object target, string prop, UnityEngine.Object[] values)
        {
            var so = new SerializedObject(target);
            SerializedProperty p = so.FindProperty(prop);
            p.arraySize = values.Length;
            for (int i = 0; i < values.Length; i++) p.GetArrayElementAtIndex(i).objectReferenceValue = values[i];
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void SetFloat(UnityEngine.Object target, string prop, float value)
        {
            var so = new SerializedObject(target);
            so.FindProperty(prop).floatValue = value;
            so.ApplyModifiedPropertiesWithoutUndo();
        }
    }
}
