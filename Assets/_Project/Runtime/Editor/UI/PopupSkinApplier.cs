using System;
using System.IO;
using SnackyGo.Game;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

namespace SnackyGo.Shared
{
    /// <summary>
    /// Công cụ Editor áp giao diện popup ColorBlast (theo mẫu <c>SettingsPopup.prefab</c>) cho các popup prefab
    /// và <see cref="LevelSelectPopup"/> trong scene đang mở. Hàm <see cref="ApplyToPopup"/> có tính lũy đẳng
    /// (chạy nhiều lần không hỏng bố cục và không nhân đôi object).
    /// </summary>
    public static class PopupSkinApplier
    {
        private const string LogTag = "PopupSkinApplier";
        private const string PopupPrefabFolder = "Assets/_Project/Prefabs/UI/Popups";
        private const string SpriteFolder = "Assets/_Project/Source/Art/UI/Settings/ColorBlast/";
        private const string OutlineNavyMaterialPath = "Assets/_Project/Source/Art/Fonts/VN-Lilita-One SDF - Outline Navy.mat";
        private const string PlainMaterialPath = "Assets/_Project/Source/Art/UI/Menu/UI/Home/HalloweenRip/Font/VN-Lilita-One SDF - Plain.mat";

        private const string PopupBlueSpriteName = "UI_PopupBlue";
        private const string TitleBlueSpriteName = "UI_TitleBlue";
        private const string CloseRedSpriteName = "UI_CloseRed";
        private const string BoxCreamSpriteName = "UI_BoxCream";
        private const string ButtonGreenSpriteName = "UI_ButtonGreen";
        private const string ButtonRedSpriteName = "UI_ButtonRed";
        private const string ButtonYellowSpriteName = "UI_ButtonYellow";

        private static readonly Color ContentTextColor = new Color32(0x2A, 0x33, 0x7A, 0xFF);

        private readonly struct SkinAssets
        {
            public readonly Sprite PopupBlue;
            public readonly Sprite TitleBlue;
            public readonly Sprite CloseRed;
            public readonly Sprite BoxCream;
            public readonly Sprite ButtonGreen;
            public readonly Sprite ButtonRed;
            public readonly Sprite ButtonYellow;
            public readonly Material OutlineNavyMaterial;
            public readonly Material PlainMaterial;

            public SkinAssets(
                Sprite popupBlue,
                Sprite titleBlue,
                Sprite closeRed,
                Sprite boxCream,
                Sprite buttonGreen,
                Sprite buttonRed,
                Sprite buttonYellow,
                Material outlineNavyMaterial,
                Material plainMaterial)
            {
                PopupBlue = popupBlue;
                TitleBlue = titleBlue;
                CloseRed = closeRed;
                BoxCream = boxCream;
                ButtonGreen = buttonGreen;
                ButtonRed = buttonRed;
                ButtonYellow = buttonYellow;
                OutlineNavyMaterial = outlineNavyMaterial;
                PlainMaterial = plainMaterial;
            }
        }

        [MenuItem("Tools/SnackyGo/UI/Apply ColorBlast Popup Skin")]
        public static void ApplyAll()
        {
            SkinAssets assets = LoadSkinAssets();
            int prefabCount = ApplyToPopupPrefabs(assets);
            int sceneCount = ApplyToSceneLevelSelectPopups(assets);
            int totalCount = prefabCount + sceneCount;

            Debug.Log($"[{LogTag}] Đã áp skin ColorBlast cho {totalCount} popup ({prefabCount} prefab, {sceneCount} trong scene).");
        }

        /// <summary>
        /// Áp skin ColorBlast lên một popup cụ thể (lũy đẳng: chạy lại nhiều lần giữ nguyên cấu trúc hợp lệ).
        /// </summary>
        public static void ApplyToPopup(GameObject root)
        {
            if (root == null)
            {
                return;
            }

            SkinAssets assets = LoadSkinAssets();
            ApplyToPopup(root, assets);
        }

        private static int ApplyToPopupPrefabs(SkinAssets assets)
        {
            int appliedCount = 0;
            string[] guids = AssetDatabase.FindAssets("t:Prefab", new[] { PopupPrefabFolder });

            for (int i = 0; i < guids.Length; i++)
            {
                string path = AssetDatabase.GUIDToAssetPath(guids[i]);
                if (string.IsNullOrEmpty(path) || !path.EndsWith(".prefab", StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                // Chỉ xét các prefab nằm trực tiếp trong Assets/_Project/Prefabs/UI/Popups/*.prefab.
                string directory = Path.GetDirectoryName(path);
                if (directory == null
                    || !string.Equals(directory.Replace('\\', '/'), PopupPrefabFolder, StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                string prefabName = Path.GetFileNameWithoutExtension(path);
                if (string.Equals(prefabName, "SettingsPopup", StringComparison.Ordinal)
                    || string.Equals(prefabName, "TutorialPopup", StringComparison.Ordinal))
                {
                    continue;
                }

                GameObject root = PrefabUtility.LoadPrefabContents(path);
                if (root == null)
                {
                    continue;
                }

                try
                {
                    ApplyToPopup(root, assets);
                    PrefabUtility.SaveAsPrefabAsset(root, path);
                    appliedCount++;
                }
                finally
                {
                    PrefabUtility.UnloadPrefabContents(root);
                }
            }

            return appliedCount;
        }

        private static int ApplyToSceneLevelSelectPopups(SkinAssets assets)
        {
            int appliedCount = 0;
            LevelSelectPopup[] popups = UnityEngine.Object.FindObjectsOfType<LevelSelectPopup>(true);

            for (int i = 0; i < popups.Length; i++)
            {
                LevelSelectPopup popup = popups[i];
                if (popup == null || EditorUtility.IsPersistent(popup))
                {
                    continue;
                }

                GameObject go = popup.gameObject;
                if (!go.scene.IsValid() || !go.scene.isLoaded)
                {
                    continue;
                }

                ApplyToPopup(go, assets);
                EditorUtility.SetDirty(go);
                EditorSceneManager.MarkSceneDirty(go.scene);
                appliedCount++;
            }

            return appliedCount;
        }

        private static void ApplyToPopup(GameObject root, SkinAssets assets)
        {
            if (root == null)
            {
                return;
            }

            Transform panel = root.transform.Find("Panel");
            if (panel == null)
            {
                // Popup không có Panel (vd WinPopup): chỉ áp bước Nút trên toàn root.
                ApplyButtons(root.transform, assets);
                return;
            }

            ApplyPanel(panel, assets);
            ApplyTitle(panel, assets);
            ApplyCloseButton(panel, assets);
            ApplyContentAndPanelTexts(panel, assets);
            ApplyButtons(root.transform, assets);
        }

        private static void ApplyPanel(Transform panel, SkinAssets assets)
        {
            if (assets.PopupBlue == null)
            {
                return;
            }

            Image panelImage = panel.GetComponent<Image>();
            if (panelImage == null)
            {
                return;
            }

            panelImage.sprite = assets.PopupBlue;
            panelImage.type = Image.Type.Sliced;
            panelImage.pixelsPerUnitMultiplier = 1f;
            panelImage.color = Color.white;
            panelImage.enabled = true;
        }

        private static void ApplyTitle(Transform panel, SkinAssets assets)
        {
            Transform titleTab = panel.Find("TitleTab");
            TMP_Text titleText = null;

            if (titleTab == null)
            {
                Transform directTitle = panel.Find("Title");
                if (directTitle == null)
                {
                    return;
                }

                titleText = directTitle.GetComponent<TMP_Text>();
                if (titleText == null)
                {
                    return;
                }

                int siblingIndex = directTitle.GetSiblingIndex();
                GameObject tabObject = new GameObject("TitleTab", typeof(RectTransform), typeof(Image));
                tabObject.layer = panel.gameObject.layer;
                tabObject.transform.SetParent(panel, false);
                tabObject.transform.SetSiblingIndex(siblingIndex);
                directTitle.SetParent(tabObject.transform, false);
                titleTab = tabObject.transform;
            }
            else
            {
                Transform titleChild = titleTab.Find("Title");
                titleText = titleChild != null
                    ? titleChild.GetComponent<TMP_Text>()
                    : titleTab.GetComponentInChildren<TMP_Text>(true);
            }

            Image tabImage = titleTab.GetComponent<Image>();
            if (tabImage == null)
            {
                tabImage = titleTab.gameObject.AddComponent<Image>();
            }

            if (assets.TitleBlue != null)
            {
                tabImage.sprite = assets.TitleBlue;
                tabImage.type = Image.Type.Sliced;
                tabImage.pixelsPerUnitMultiplier = 1f;
                tabImage.color = Color.white;
                tabImage.enabled = true;
                tabImage.raycastTarget = false;
            }

            if (titleTab is RectTransform titleTabRect)
            {
                RectTransform panelRect = panel as RectTransform;
                float panelWidth = panelRect != null ? panelRect.rect.width : 0f;
                float tabWidth = Mathf.Max(0f, Mathf.Min(720f, panelWidth - 140f));

                titleTabRect.anchorMin = new Vector2(0.5f, 1f);
                titleTabRect.anchorMax = new Vector2(0.5f, 1f);
                titleTabRect.pivot = new Vector2(0.5f, 0.5f);
                titleTabRect.anchoredPosition = new Vector2(-10f, -30f);
                titleTabRect.sizeDelta = new Vector2(tabWidth, 130f);
                titleTabRect.localScale = Vector3.one;
            }

            if (titleText != null)
            {
                RectTransform titleRect = titleText.rectTransform;
                titleRect.anchorMin = Vector2.zero;
                titleRect.anchorMax = Vector2.one;
                titleRect.pivot = new Vector2(0.5f, 0.5f);
                titleRect.offsetMin = new Vector2(20f, 6f);
                titleRect.offsetMax = new Vector2(-20f, 0f);
                titleRect.localScale = Vector3.one;

                if (assets.OutlineNavyMaterial != null)
                {
                    titleText.fontSharedMaterial = assets.OutlineNavyMaterial;
                }

                titleText.color = Color.white;
                titleText.enableAutoSizing = true;
                titleText.fontSizeMin = 36f;
                titleText.fontSizeMax = 78f;
                titleText.alignment = TextAlignmentOptions.Center;
            }
        }

        private static void ApplyCloseButton(Transform panel, SkinAssets assets)
        {
            Transform closeTransform = panel.Find("CloseButton");
            if (closeTransform == null)
            {
                return;
            }

            Image closeImage = closeTransform.GetComponent<Image>();
            if (closeImage != null && assets.CloseRed != null)
            {
                closeImage.sprite = assets.CloseRed;
                closeImage.type = Image.Type.Simple;
                closeImage.preserveAspect = true;
                closeImage.color = Color.white;
            }

            if (closeTransform is RectTransform closeRect)
            {
                closeRect.anchorMin = Vector2.one;
                closeRect.anchorMax = Vector2.one;
                closeRect.pivot = new Vector2(0.5f, 0.5f);
                closeRect.anchoredPosition = new Vector2(-34f, -30f);
                closeRect.sizeDelta = new Vector2(124f, 124f);
            }

            Transform closeLabel = closeTransform.Find("Label");
            if (closeLabel != null && closeLabel.GetComponent<TMP_Text>() != null)
            {
                closeLabel.gameObject.SetActive(false);
            }

            closeTransform.SetAsLastSibling();
        }

        private static void ApplyContentAndPanelTexts(Transform panel, SkinAssets assets)
        {
            Transform content = panel.Find("Content");
            if (content != null)
            {
                Image contentImage = content.GetComponent<Image>();
                if (contentImage != null)
                {
                    if (assets.BoxCream != null)
                    {
                        contentImage.sprite = assets.BoxCream;
                        contentImage.type = Image.Type.Sliced;
                        contentImage.pixelsPerUnitMultiplier = 1f;
                        contentImage.color = Color.white;
                        contentImage.enabled = true;
                    }

                    TMP_Text[] contentTexts = content.GetComponentsInChildren<TMP_Text>(true);
                    for (int i = 0; i < contentTexts.Length; i++)
                    {
                        TMP_Text tmp = contentTexts[i];
                        if (tmp == null || IsInsideButton(tmp.transform, content))
                        {
                            continue;
                        }

                        if (assets.PlainMaterial != null)
                        {
                            tmp.fontSharedMaterial = assets.PlainMaterial;
                        }

                        tmp.color = ContentTextColor;
                    }
                }
            }

            // Chữ nằm trên nền xanh (con của Panel, kể cả lồng sâu như Clock/Message) đang viền nâu kiểu cũ:
            // trừ tiêu đề, chữ trong nút và chữ trong hộp kem Content.
            TMP_Text[] panelTexts = panel.GetComponentsInChildren<TMP_Text>(true);
            for (int i = 0; i < panelTexts.Length; i++)
            {
                TMP_Text tmp = panelTexts[i];
                Transform t = tmp.transform;
                if (string.Equals(t.name, "Title", StringComparison.Ordinal)
                    || (content != null && t.IsChildOf(content))
                    || IsInsideButton(t, panel)
                    || tmp.fontSharedMaterial == null
                    || !ContainsIgnoreCase(tmp.fontSharedMaterial.name, "Outline"))
                {
                    continue;
                }

                if (assets.OutlineNavyMaterial != null)
                {
                    tmp.fontSharedMaterial = assets.OutlineNavyMaterial;
                }

                tmp.color = Color.white;
            }
        }

        private static void ApplyButtons(Transform root, SkinAssets assets)
        {
            Button[] buttons = root.GetComponentsInChildren<Button>(true);
            for (int i = 0; i < buttons.Length; i++)
            {
                Button button = buttons[i];
                if (button == null || string.Equals(button.name, "CloseButton", StringComparison.Ordinal))
                {
                    continue;
                }

                Image buttonImage = button.GetComponent<Image>();
                if (buttonImage == null)
                {
                    continue;
                }

                Sprite targetSprite = ResolveButtonSprite(button, buttonImage, assets);
                if (targetSprite == null)
                {
                    continue;
                }

                buttonImage.sprite = targetSprite;
                buttonImage.type = Image.Type.Sliced;
                buttonImage.pixelsPerUnitMultiplier = 1f;
                buttonImage.color = Color.white;
                buttonImage.preserveAspect = false;

                // Tắt Image trang trí cũ (Face / Outline / Highlight) mà KHÔNG tắt GameObject để giữ Label con.
                Image[] childImages = button.GetComponentsInChildren<Image>(true);
                for (int j = 0; j < childImages.Length; j++)
                {
                    Image childImage = childImages[j];
                    if (childImage == null || childImage == buttonImage)
                    {
                        continue;
                    }

                    string childName = childImage.name;
                    if (string.Equals(childName, "Face", StringComparison.Ordinal)
                        || string.Equals(childName, "Outline", StringComparison.Ordinal)
                        || string.Equals(childName, "Highlight", StringComparison.Ordinal))
                    {
                        childImage.enabled = false;
                    }
                }
            }
        }

        private static Sprite ResolveButtonSprite(Button button, Image buttonImage, SkinAssets assets)
        {
            if (string.Equals(button.name, "DoubleButton", StringComparison.Ordinal))
            {
                return assets.ButtonYellow;
            }

            if (buttonImage.sprite == null)
            {
                return null;
            }

            string spriteName = buttonImage.sprite.name;
            if (ContainsIgnoreCase(spriteName, "green") || ContainsIgnoreCase(spriteName, "slant"))
            {
                return assets.ButtonGreen;
            }

            if (ContainsIgnoreCase(spriteName, "red"))
            {
                return assets.ButtonRed;
            }

            if (ContainsIgnoreCase(spriteName, "yellow") || ContainsIgnoreCase(spriteName, "orange"))
            {
                return assets.ButtonYellow;
            }

            return null;
        }

        private static bool IsInsideButton(Transform target, Transform stopExclusive)
        {
            Transform current = target;
            while (current != null && current != stopExclusive)
            {
                if (current.GetComponent<Button>() != null)
                {
                    return true;
                }

                current = current.parent;
            }

            return false;
        }

        private static bool ContainsIgnoreCase(string source, string value)
        {
            return !string.IsNullOrEmpty(source)
                && source.IndexOf(value, StringComparison.OrdinalIgnoreCase) >= 0;
        }

        private static SkinAssets LoadSkinAssets()
        {
            return new SkinAssets(
                popupBlue: LoadSprite(PopupBlueSpriteName),
                titleBlue: LoadSprite(TitleBlueSpriteName),
                closeRed: LoadSprite(CloseRedSpriteName),
                boxCream: LoadSprite(BoxCreamSpriteName),
                buttonGreen: LoadSprite(ButtonGreenSpriteName),
                buttonRed: LoadSprite(ButtonRedSpriteName),
                buttonYellow: LoadSprite(ButtonYellowSpriteName),
                outlineNavyMaterial: LoadMaterial(OutlineNavyMaterialPath),
                plainMaterial: LoadMaterial(PlainMaterialPath));
        }

        private static Sprite LoadSprite(string name)
        {
            string path = SpriteFolder + name + ".png";
            Sprite sprite = AssetDatabase.LoadAssetAtPath<Sprite>(path);
            if (sprite == null)
            {
                Debug.LogError($"[{LogTag}] Không tìm thấy sprite tại '{path}'.");
            }

            return sprite;
        }

        private static Material LoadMaterial(string path)
        {
            Material material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                Debug.LogError($"[{LogTag}] Không tìm thấy material tại '{path}'.");
            }

            return material;
        }
    }
}
