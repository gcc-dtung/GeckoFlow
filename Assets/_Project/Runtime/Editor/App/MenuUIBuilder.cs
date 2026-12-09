using System;
using SnackyGo.Core.Foundation;
using SnackyGo.Features.Gameplay;
using SnackyGo.Features.Settings;
using SnackyGo.Shared;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace SnackyGo.Game
{
    /// <summary>
    /// Công cụ Editor đảm bảo các popup prefab dùng chung (<see cref="NoticePopup"/>, <see cref="SettingsPopup"/>,
    /// <see cref="QuitLevelPopup"/>) và dựng <see cref="LevelSelectPopup"/> dưới <c>Canvas_Popup/Popups</c>,
    /// gắn <see cref="ScreenFlow"/> dưới <c>---- APP ----/ScreenFlow</c>, nối <c>ScreenFlow.navigator</c> với
    /// <see cref="MainMenuNavigator"/> tìm thấy dưới <c>Canvas_Menu</c> (không xóa / sửa con của <c>Canvas_Menu</c>),
    /// thu tham chiếu Bootstrap / ButtonPress và lưu scene.
    /// </summary>
    public static class MenuUIBuilder
    {
        private const string LogTag = "MenuUIBuilder";
        private const string MenuCanvasName = "Canvas_Menu";
        private const string HudCanvasName = "Canvas_HUD";
        private const string PopupCanvasName = "Canvas_Popup";
        private const string PopupsRootName = "Popups";
        private const string AppGroupName = "---- APP ----";
        private const string ScreenFlowName = "ScreenFlow";

        private static readonly Color StarEarnedColor = new Color32(0xFF, 0xD2, 0x3F, 0xFF);
        private static readonly Color HardBadgeColor = new Color32(0xE5, 0x39, 0x35, 0xFF);
        private static readonly Color FallbackMechanicBadgeColor = new Color32(0x2F, 0x80, 0xED, 0xFF);

        private readonly struct PopupSprites
        {
            public readonly Sprite ButtonCircleBlue;
            public readonly Sprite ButtonOrange;
            public readonly Sprite FrameBlue;
            public readonly Sprite FrameBlueDark;
            public readonly Sprite IconLock;
            public readonly Sprite Star;

            public PopupSprites(
                Sprite buttonCircleBlue,
                Sprite buttonOrange,
                Sprite frameBlue,
                Sprite frameBlueDark,
                Sprite iconLock,
                Sprite star)
            {
                ButtonCircleBlue = buttonCircleBlue;
                ButtonOrange = buttonOrange;
                FrameBlue = frameBlue;
                FrameBlueDark = frameBlueDark;
                IconLock = iconLock;
                Star = star;
            }
        }

        [MenuItem("Tools/SnackyGo/UI/Build Menu Popups", priority = 103)]
        public static void BuildMenuPopups()
        {
            Scene activeScene = SceneManager.GetActiveScene();
            if (!activeScene.IsValid() || !activeScene.isLoaded
                || !string.Equals(activeScene.name, UIBuildKit.RequiredSceneName, StringComparison.Ordinal))
            {
                Debug.LogError(
                    $"[{LogTag}] Hãy mở scene '{UIBuildKit.RequiredSceneName}' trước khi chạy Build Menu Popups (đang mở: '{activeScene.name}').");
                return;
            }

            Transform popupCanvas = UIBuildKit.FindInScene(activeScene, PopupCanvasName);
            if (popupCanvas == null)
            {
                Debug.LogError($"[{LogTag}] Không tìm thấy '{PopupCanvasName}' trong scene '{activeScene.name}'.");
                return;
            }

            Transform menuCanvas = UIBuildKit.FindInScene(activeScene, MenuCanvasName);
            Transform hudCanvas = UIBuildKit.FindInScene(activeScene, HudCanvasName);
            MainMenuNavigator navigator = menuCanvas != null
                ? menuCanvas.GetComponentInChildren<MainMenuNavigator>(true)
                : null;

            if (navigator == null)
            {
                Debug.LogWarning(
                    $"[{LogTag}] Không tìm thấy MainMenuNavigator dưới '{MenuCanvasName}'. Hãy đặt instance prefab MainMenu vào '{MenuCanvasName}' rồi chạy lại nếu cần nối ScreenFlow.navigator.");
            }

            PopupSprites sprites = LoadSprites();
            UIBuildKit.UiTextAssets textAssets = UIBuildKit.PrepareTextAssets("MenuUI");

            Undo.IncrementCurrentGroup();
            int undoGroup = Undo.GetCurrentGroup();
            Undo.SetCurrentGroupName("Build Menu Popups");

            RectTransform popupsRoot = UIBuildKit.EnsurePopupsRoot(popupCanvas);
            NoticePopup noticePopup = UIBuildKit.EnsurePopupPrefab<NoticePopup>(popupsRoot, "NoticePopup", LogTag);
            SettingsPopup settingsPopup = UIBuildKit.EnsurePopupPrefab<SettingsPopup>(popupsRoot, "SettingsPopup", LogTag);
            QuitLevelPopup quitLevelPopup = UIBuildKit.EnsurePopupPrefab<QuitLevelPopup>(popupsRoot, "QuitLevelPopup", LogTag);
            LevelSelectPopup levelSelectPopup = BuildLevelSelectPopup(popupCanvas, sprites, textAssets);
            ScreenFlow screenFlow = EnsureScreenFlow(
                activeScene,
                menuCanvas != null ? menuCanvas.gameObject : null,
                hudCanvas != null ? hudCanvas.gameObject : null,
                navigator,
                noticePopup,
                levelSelectPopup,
                settingsPopup,
                quitLevelPopup);

            UIAutoSetup.SetupIn(activeScene);
            GameBootstrapCollector.CollectIn(activeScene);

            Undo.CollapseUndoOperations(undoGroup);
            EditorSceneManager.MarkSceneDirty(activeScene);
            EditorSceneManager.SaveScene(activeScene);
            Selection.activeGameObject = screenFlow.gameObject;

            Debug.Log(
                $"[{LogTag}] Đã nối NoticePopup, SettingsPopup, QuitLevelPopup (prefab), dựng LevelSelectPopup dưới Canvas_Popup/Popups, nối ScreenFlow (navigator: {(navigator != null ? navigator.name : "null")}) và lưu scene Main.");
        }

        private static PopupSprites LoadSprites()
        {
            return new PopupSprites(
                buttonCircleBlue: UIBuildKit.LoadGameplaySprite("UI_ButtonCircleBlue.png", LogTag),
                buttonOrange: UIBuildKit.LoadGameplaySprite("UI_ButtonOrange.png", LogTag),
                frameBlue: UIBuildKit.LoadGameplaySprite("UI_FrameBlue.png", LogTag),
                frameBlueDark: UIBuildKit.LoadGameplaySprite("UI_FrameBlueDark.png", LogTag),
                iconLock: UIBuildKit.LoadGameplaySprite("UI_Lock.png", LogTag),
                star: FindStarSprite());
        }

        private static Sprite FindStarSprite()
        {
            string folder = UIBuildKit.GameplaySpriteFolder.TrimEnd('/');
            string[] guids = AssetDatabase.FindAssets("Star t:Sprite", new[] { folder });
            for (int i = 0; i < guids.Length; i++)
            {
                string path = AssetDatabase.GUIDToAssetPath(guids[i]);
                // Chỉ nhận file tên "UI_Star…": tìm theo chữ "Star" sẽ khớp nhầm "UI_IconRestart".
                if (!System.IO.Path.GetFileNameWithoutExtension(path).StartsWith("UI_Star", StringComparison.Ordinal))
                {
                    continue;
                }

                Sprite sprite = AssetDatabase.LoadAssetAtPath<Sprite>(path);
                if (sprite != null)
                {
                    return sprite;
                }
            }

            return null;
        }

        private static LevelSelectPopup BuildLevelSelectPopup(
            Transform popupCanvas,
            PopupSprites sprites,
            UIBuildKit.UiTextAssets textAssets)
        {
            if (popupCanvas == null)
            {
                return null;
            }

            Transform popupsRoot = popupCanvas.Find(PopupsRootName);
            if (popupsRoot == null)
            {
                RectTransform created = EditorChildren.Rect(popupCanvas, PopupsRootName);
                UIBuildKit.StretchFull(created);
                popupsRoot = created;
            }

            RectTransform root = UIBuildKit.RecreateChild(popupsRoot, "LevelSelectPopup");
            UIBuildKit.StretchFull(root);

            // Cấu trúc chuẩn PopupView (ProjectConventions mục 12): CanvasGroup + Canvas + GraphicRaycaster.
            CanvasGroup group = EditorChildren.On<CanvasGroup>(root.gameObject);
            group.alpha = 1f;
            group.interactable = true;
            group.blocksRaycasts = true;

            Canvas subCanvas = EditorChildren.On<Canvas>(root.gameObject);
            subCanvas.overrideSorting = false;
            EditorChildren.On<GraphicRaycaster>(root.gameObject);

            // Lớp nền tối bấm vào để đóng popup (tắt ButtonPress + NoClickSound để không lún cả Dim và không phát trùng âm).
            RectTransform dimRect = EditorChildren.Rect(root, "Dim");
            UIBuildKit.StretchFull(dimRect);
            Image dimImage = EditorChildren.On<Image>(dimRect.gameObject);
            dimImage.sprite = null;
            dimImage.color = UIBuildKit.DimColor;
            dimImage.raycastTarget = true;
            Button dimButton = UIBuildKit.ConfigureButton(dimRect.gameObject, dimImage);
            dimButton.transition = Selectable.Transition.None;
            ButtonPress dimPress = EditorChildren.On<ButtonPress>(dimRect.gameObject);
            dimPress.enabled = false;
            EditorChildren.On<NoClickSound>(dimRect.gameObject);

            RectTransform panel = EditorChildren.Rect(root, "Panel");
            panel.anchorMin = new Vector2(0.5f, 0.5f);
            panel.anchorMax = new Vector2(0.5f, 0.5f);
            panel.pivot = new Vector2(0.5f, 0.5f);
            panel.anchoredPosition = Vector2.zero;
            panel.sizeDelta = new Vector2(920f, 1280f);

            Image panelImage = EditorChildren.On<Image>(panel.gameObject);
            UIBuildKit.ApplySlicedImage(panelImage, sprites.FrameBlue, 1.5f, UIBuildKit.FallbackPanelColor, raycastTarget: true);

            // Tiêu đề "Chọn màn" ở giữa phía trên.
            TextMeshProUGUI titleText = UIBuildKit.CreateText(
                panel,
                "Title",
                "Chọn màn",
                fontSize: 54f,
                Color.white,
                TextAlignmentOptions.Center,
                textAssets.Font,
                textAssets.TitleMaterial);
            RectTransform titleRect = titleText.rectTransform;
            titleRect.anchorMin = new Vector2(0f, 1f);
            titleRect.anchorMax = new Vector2(1f, 1f);
            titleRect.pivot = new Vector2(0.5f, 1f);
            titleRect.anchoredPosition = new Vector2(0f, -42f);
            titleRect.sizeDelta = new Vector2(-380f, 84f);

            // Huy hiệu tổng sao góc trên trái.
            RectTransform starsPill = EditorChildren.Rect(panel, "TotalStarsBadge");
            starsPill.anchorMin = new Vector2(0f, 1f);
            starsPill.anchorMax = new Vector2(0f, 1f);
            starsPill.pivot = new Vector2(0f, 1f);
            starsPill.anchoredPosition = new Vector2(36f, -48f);
            starsPill.sizeDelta = new Vector2(188f, 70f);

            Image starsPillBg = EditorChildren.On<Image>(starsPill.gameObject);
            UIBuildKit.ApplySlicedImage(starsPillBg, sprites.FrameBlueDark, 2.5f, UIBuildKit.FallbackPillColor, raycastTarget: false);

            RectTransform totalStarIconRect = EditorChildren.Rect(starsPill, "StarIcon");
            totalStarIconRect.anchorMin = new Vector2(0f, 0.5f);
            totalStarIconRect.anchorMax = new Vector2(0f, 0.5f);
            totalStarIconRect.pivot = new Vector2(0.5f, 0.5f);
            totalStarIconRect.anchoredPosition = new Vector2(34f, 0f);
            totalStarIconRect.sizeDelta = new Vector2(38f, 38f);

            Image totalStarsIcon = EditorChildren.On<Image>(totalStarIconRect.gameObject);
            totalStarsIcon.sprite = sprites.Star;
            totalStarsIcon.type = Image.Type.Simple;
            totalStarsIcon.preserveAspect = true;
            totalStarsIcon.color = StarEarnedColor;
            totalStarsIcon.raycastTarget = false;

            TextMeshProUGUI totalStarsText = UIBuildKit.CreateText(
                starsPill,
                "TotalStarsText",
                "0/0",
                fontSize: 30f,
                Color.white,
                TextAlignmentOptions.Center,
                textAssets.Font,
                textAssets.BodyMaterial);
            RectTransform totalStarsTextRect = totalStarsText.rectTransform;
            totalStarsTextRect.anchorMin = Vector2.zero;
            totalStarsTextRect.anchorMax = Vector2.one;
            totalStarsTextRect.pivot = new Vector2(0.5f, 0.5f);
            totalStarsTextRect.offsetMin = new Vector2(58f, 4f);
            totalStarsTextRect.offsetMax = new Vector2(-12f, -4f);

            // Nút đóng góc trên phải.
            Button closeButton = UIBuildKit.CreateSlicedButton(
                panel,
                "CloseButton",
                "X",
                sprites.ButtonOrange,
                ppuMultiplier: 2.5f,
                fontSize: 40f,
                textAssets,
                out _);
            RectTransform closeRect = (RectTransform)closeButton.transform;
            closeRect.anchorMin = new Vector2(1f, 1f);
            closeRect.anchorMax = new Vector2(1f, 1f);
            closeRect.pivot = new Vector2(1f, 1f);
            closeRect.anchoredPosition = new Vector2(-36f, -42f);
            closeRect.sizeDelta = new Vector2(82f, 82f);

            // Vùng cuộn dọc lưới 4 cột.
            RectTransform scrollRoot = EditorChildren.Rect(panel, "ScrollView");
            scrollRoot.anchorMin = Vector2.zero;
            scrollRoot.anchorMax = Vector2.one;
            scrollRoot.pivot = new Vector2(0.5f, 0.5f);
            scrollRoot.offsetMin = new Vector2(36f, 36f);
            scrollRoot.offsetMax = new Vector2(-36f, -148f);

            Image scrollBg = EditorChildren.On<Image>(scrollRoot.gameObject);
            scrollBg.sprite = null;
            scrollBg.color = new Color(0f, 0f, 0f, 0f);
            scrollBg.raycastTarget = true;

            RectTransform viewport = EditorChildren.Rect(scrollRoot, "Viewport");
            UIBuildKit.StretchFull(viewport);
            EditorChildren.On<RectMask2D>(viewport.gameObject);

            RectTransform content = EditorChildren.Rect(viewport, "Content");
            content.anchorMin = new Vector2(0f, 1f);
            content.anchorMax = new Vector2(1f, 1f);
            content.pivot = new Vector2(0.5f, 1f);
            content.anchoredPosition = Vector2.zero;
            content.sizeDelta = Vector2.zero;

            GridLayoutGroup grid = EditorChildren.On<GridLayoutGroup>(content.gameObject);
            grid.padding = new RectOffset(14, 14, 16, 24);
            grid.cellSize = new Vector2(192f, 208f);
            grid.spacing = new Vector2(16f, 18f);
            grid.startCorner = GridLayoutGroup.Corner.UpperLeft;
            grid.startAxis = GridLayoutGroup.Axis.Horizontal;
            grid.childAlignment = TextAnchor.UpperCenter;
            grid.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
            grid.constraintCount = 4;

            ContentSizeFitter fitter = EditorChildren.On<ContentSizeFitter>(content.gameObject);
            fitter.horizontalFit = ContentSizeFitter.FitMode.Unconstrained;
            fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            ScrollRect scrollRect = EditorChildren.On<ScrollRect>(scrollRoot.gameObject);
            scrollRect.viewport = viewport;
            scrollRect.content = content;
            scrollRect.horizontal = false;
            scrollRect.vertical = true;
            scrollRect.movementType = ScrollRect.MovementType.Elastic;
            scrollRect.inertia = true;

            LevelSelectCellView cellTemplate = CreateLevelSelectCellTemplate(content, sprites, textAssets);
            cellTemplate.gameObject.SetActive(false);

            LevelSelectPopup popup = EditorChildren.On<LevelSelectPopup>(root.gameObject);
            SerializedObject so = new SerializedObject(popup);
            UIBuildKit.SetObject(so, "group", group, LogTag);
            UIBuildKit.SetObject(so, "panel", panel, LogTag);
            UIBuildKit.SetObject(so, "titleText", titleText, LogTag);
            UIBuildKit.SetObject(so, "totalStarsIcon", totalStarsIcon, LogTag);
            UIBuildKit.SetObject(so, "totalStarsText", totalStarsText, LogTag);
            UIBuildKit.SetObject(so, "closeButton", closeButton, LogTag);
            UIBuildKit.SetObject(so, "dimCloseButton", dimButton, LogTag);
            UIBuildKit.SetObject(so, "scrollRect", scrollRect, LogTag);
            UIBuildKit.SetObject(so, "gridContent", content, LogTag);
            UIBuildKit.SetObject(so, "cellTemplate", cellTemplate, LogTag);
            so.ApplyModifiedProperties();
            EditorUtility.SetDirty(popup);

            root.gameObject.SetActive(false);
            return popup;
        }

        private static LevelSelectCellView CreateLevelSelectCellTemplate(
            Transform parent,
            PopupSprites sprites,
            UIBuildKit.UiTextAssets textAssets)
        {
            RectTransform cell = EditorChildren.Rect(parent, "LevelCellTemplate");
            cell.sizeDelta = new Vector2(192f, 208f);

            Image bgImage = EditorChildren.On<Image>(cell.gameObject);
            UIBuildKit.ApplySlicedImage(bgImage, sprites.FrameBlueDark, 2.5f, UIBuildKit.FallbackPillColor, raycastTarget: true);
            Button button = UIBuildKit.ConfigureButton(cell.gameObject, bgImage);

            // Nhóm nội dung chịu mờ khi màn bị khóa (giữ LockOverlay bên ngoài sáng rõ).
            RectTransform contentRect = EditorChildren.Rect(cell, "Content");
            UIBuildKit.StretchFull(contentRect);
            CanvasGroup contentGroup = EditorChildren.On<CanvasGroup>(contentRect.gameObject);
            contentGroup.alpha = 1f;
            contentGroup.interactable = true;
            contentGroup.blocksRaycasts = false;

            TextMeshProUGUI numberText = UIBuildKit.CreateText(
                contentRect,
                "LevelNumber",
                "1",
                fontSize: 54f,
                Color.white,
                TextAlignmentOptions.Center,
                textAssets.Font,
                textAssets.TitleMaterial);
            RectTransform numRect = numberText.rectTransform;
            numRect.anchorMin = new Vector2(0f, 0.5f);
            numRect.anchorMax = new Vector2(1f, 0.5f);
            numRect.pivot = new Vector2(0.5f, 0.5f);
            numRect.anchoredPosition = new Vector2(0f, 14f);
            numRect.sizeDelta = new Vector2(-16f, 78f);

            // Hàng 3 sao nhỏ ở cạnh dưới ô.
            RectTransform starsRow = EditorChildren.Rect(contentRect, "StarsRow");
            starsRow.anchorMin = new Vector2(0.5f, 0f);
            starsRow.anchorMax = new Vector2(0.5f, 0f);
            starsRow.pivot = new Vector2(0.5f, 0.5f);
            starsRow.anchoredPosition = new Vector2(0f, 36f);
            starsRow.sizeDelta = new Vector2(156f, 42f);

            HorizontalLayoutGroup starsLayout = EditorChildren.On<HorizontalLayoutGroup>(starsRow.gameObject);
            starsLayout.spacing = 8f;
            starsLayout.childAlignment = TextAnchor.MiddleCenter;
            starsLayout.childControlWidth = false;
            starsLayout.childControlHeight = false;
            starsLayout.childForceExpandWidth = false;
            starsLayout.childForceExpandHeight = false;

            UnityEngine.Object[] starImages = new UnityEngine.Object[3];
            for (int i = 0; i < 3; i++)
            {
                RectTransform starRect = EditorChildren.Rect(starsRow, $"Star_{i}");
                starRect.sizeDelta = new Vector2(38f, 38f);
                Image starImg = EditorChildren.On<Image>(starRect.gameObject);
                starImg.sprite = sprites.Star;
                starImg.type = Image.Type.Simple;
                starImg.preserveAspect = true;
                starImg.color = StarEarnedColor;
                starImg.raycastTarget = false;
                starImages[i] = starImg;
            }

            // Huy hiệu cơ chế giới thiệu ở góc trên trái (ảnh icon hoặc ô màu + chữ cái đầu).
            RectTransform mechBadge = EditorChildren.Rect(contentRect, "MechanicBadge");
            mechBadge.anchorMin = new Vector2(0f, 1f);
            mechBadge.anchorMax = new Vector2(0f, 1f);
            mechBadge.pivot = new Vector2(0f, 1f);
            mechBadge.anchoredPosition = new Vector2(10f, -10f);
            mechBadge.sizeDelta = new Vector2(48f, 48f);

            Image mechBg = EditorChildren.On<Image>(mechBadge.gameObject);
            mechBg.sprite = sprites.ButtonCircleBlue;
            mechBg.type = Image.Type.Simple;
            mechBg.preserveAspect = true;
            mechBg.color = FallbackMechanicBadgeColor;
            mechBg.raycastTarget = false;

            RectTransform mechIconRect = EditorChildren.Rect(mechBadge, "Icon");
            UIBuildKit.StretchWithPadding(mechIconRect, 6f, 6f);
            Image mechIcon = EditorChildren.On<Image>(mechIconRect.gameObject);
            mechIcon.sprite = null;
            mechIcon.type = Image.Type.Simple;
            mechIcon.preserveAspect = true;
            mechIcon.color = Color.white;
            mechIcon.raycastTarget = false;
            mechIconRect.gameObject.SetActive(false);

            TextMeshProUGUI mechInitial = UIBuildKit.CreateText(
                mechBadge,
                "Initial",
                "?",
                fontSize: 26f,
                Color.white,
                TextAlignmentOptions.Center,
                textAssets.Font,
                textAssets.BodyMaterial);
            UIBuildKit.StretchFull(mechInitial.rectTransform);
            mechBadge.gameObject.SetActive(false);

            // Huy hiệu màn khó ở góc trên phải (vòng đỏ + biểu tượng đầu lâu ProceduralSprites.Skull).
            RectTransform hardBadge = EditorChildren.Rect(contentRect, "HardBadge");
            hardBadge.anchorMin = new Vector2(1f, 1f);
            hardBadge.anchorMax = new Vector2(1f, 1f);
            hardBadge.pivot = new Vector2(1f, 1f);
            hardBadge.anchoredPosition = new Vector2(-10f, -10f);
            hardBadge.sizeDelta = new Vector2(46f, 46f);

            Image hardBg = EditorChildren.On<Image>(hardBadge.gameObject);
            hardBg.sprite = sprites.ButtonCircleBlue;
            hardBg.type = Image.Type.Simple;
            hardBg.preserveAspect = true;
            hardBg.color = HardBadgeColor;
            hardBg.raycastTarget = false;

            RectTransform skullRect = EditorChildren.Rect(hardBadge, "SkullIcon");
            UIBuildKit.StretchWithPadding(skullRect, 7f, 7f);
            Image hardIcon = EditorChildren.On<Image>(skullRect.gameObject);
            hardIcon.sprite = null; // LevelSelectCellView.Awake tự gắn ProceduralSprites.Skull.
            hardIcon.type = Image.Type.Simple;
            hardIcon.preserveAspect = true;
            hardIcon.color = Color.white;
            hardIcon.raycastTarget = false;
            hardBadge.gameObject.SetActive(false);

            // Ổ khóa cho màn chưa mở (nằm ngoài Content để không bị mờ theo alpha).
            RectTransform lockRect = EditorChildren.Rect(cell, "LockOverlay");
            lockRect.anchorMin = new Vector2(0.5f, 0f);
            lockRect.anchorMax = new Vector2(0.5f, 0f);
            lockRect.pivot = new Vector2(0.5f, 0.5f);
            lockRect.anchoredPosition = new Vector2(0f, 38f);
            lockRect.sizeDelta = new Vector2(52f, 52f);

            Image lockImg = EditorChildren.On<Image>(lockRect.gameObject);
            lockImg.sprite = sprites.IconLock;
            lockImg.type = Image.Type.Simple;
            lockImg.preserveAspect = true;
            lockImg.color = Color.white;
            lockImg.raycastTarget = false;
            lockRect.gameObject.SetActive(false);

            UIBuildKit.AttachButtonPress(cell.gameObject);

            LevelSelectCellView view = EditorChildren.On<LevelSelectCellView>(cell.gameObject);
            SerializedObject so = new SerializedObject(view);
            UIBuildKit.SetObject(so, "button", button, LogTag);
            UIBuildKit.SetObject(so, "backgroundImage", bgImage, LogTag);
            UIBuildKit.SetObject(so, "contentGroup", contentGroup, LogTag);
            UIBuildKit.SetObject(so, "numberText", numberText, LogTag);
            UIBuildKit.SetObject(so, "starsRow", starsRow.gameObject, LogTag);
            UIBuildKit.SetObjectArray(so, "starImages", starImages, LogTag);
            UIBuildKit.SetObject(so, "lockOverlay", lockRect.gameObject, LogTag);
            UIBuildKit.SetObject(so, "mechanicBadgeRoot", mechBadge.gameObject, LogTag);
            UIBuildKit.SetObject(so, "mechanicBadgeBg", mechBg, LogTag);
            UIBuildKit.SetObject(so, "mechanicIconImage", mechIcon, LogTag);
            UIBuildKit.SetObject(so, "mechanicInitialText", mechInitial, LogTag);
            UIBuildKit.SetObject(so, "hardBadgeRoot", hardBadge.gameObject, LogTag);
            UIBuildKit.SetObject(so, "hardIconImage", hardIcon, LogTag);
            so.ApplyModifiedProperties();
            EditorUtility.SetDirty(view);

            return view;
        }

        private static ScreenFlow EnsureScreenFlow(
            Scene activeScene,
            GameObject menuCanvas,
            GameObject hudCanvas,
            MainMenuNavigator navigator,
            NoticePopup noticePopup,
            LevelSelectPopup levelSelectPopup,
            SettingsPopup settingsPopup,
            QuitLevelPopup quitLevelPopup)
        {
            Transform appGroup = UIBuildKit.FindInScene(activeScene, AppGroupName);
            if (appGroup == null)
            {
                GameObject groupObj = new GameObject(AppGroupName);
                Undo.RegisterCreatedObjectUndo(groupObj, "Create ---- APP ----");
                appGroup = groupObj.transform;
            }

            Transform flowTransform = appGroup.Find(ScreenFlowName);
            if (flowTransform == null)
            {
                GameObject flowObj = new GameObject(ScreenFlowName);
                Undo.RegisterCreatedObjectUndo(flowObj, "Create ScreenFlow");
                flowObj.transform.SetParent(appGroup, false);
                flowTransform = flowObj.transform;
            }

            ScreenFlow screenFlow = EditorChildren.On<ScreenFlow>(flowTransform.gameObject);
            SerializedObject so = new SerializedObject(screenFlow);
            UIBuildKit.SetObject(so, "menuCanvas", menuCanvas, LogTag);
            UIBuildKit.SetObject(so, "hudCanvas", hudCanvas, LogTag);
            UIBuildKit.SetObject(so, "navigator", navigator, LogTag);
            UIBuildKit.SetObject(so, "noticePopup", noticePopup, LogTag);
            UIBuildKit.SetObject(so, "levelSelectPopup", levelSelectPopup, LogTag);
            UIBuildKit.SetObject(so, "settingsPopup", settingsPopup, LogTag);
            UIBuildKit.SetObject(so, "quitLevelPopup", quitLevelPopup, LogTag);
            UIBuildKit.SetBool(so, "startInMenu", true);
            so.ApplyModifiedProperties();
            EditorUtility.SetDirty(screenFlow);

            return screenFlow;
        }
    }
}
