using System;
using SnackyGo.Core.Foundation;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace SnackyGo.Shared
{
    /// <summary>
    /// Bộ hàm tiện ích Editor dựng UI dùng chung cho <c>GameplayUIBuilder</c> và <c>MenuUIBuilder</c>:
    /// nạp sprite / font Baloo 2, tạo material TMP Mobile đúng không gian màu Linear, dựng nút / nhãn / khung Sliced,
    /// gắn <see cref="ButtonPress"/> và gán tham chiếu qua <see cref="SerializedObject"/>.
    /// </summary>
    public static class UIBuildKit
    {
        public const string RequiredSceneName = "Main";
        public const string GameplaySpriteFolder = "Assets/_Project/Source/Art/UI/Gameplay/";
        public const string PopupPrefabFolder = "Assets/_Project/Prefabs/UI/Popups/";
        public const string PopupsRootName = "Popups";
        public const string TmpMobileShaderPath = "Assets/TextMesh Pro/Shaders/TMP_SDF-Mobile.shader";
        public const string FallbackFontPath = "Assets/_Project/Source/Art/Fonts/Baloo2/Baloo2 SDF.asset";

        public static readonly Color GameBackgroundColor = new Color32(0xD7, 0xE5, 0xEE, 0xFF);
        public static readonly Color FallbackPanelColor = new Color32(0x1E, 0x3F, 0x9E, 0xFF);
        public static readonly Color FallbackPillColor = new Color32(0x12, 0x1B, 0x36, 0xE6);
        public static readonly Color FallbackButtonColor = new Color32(0x2E, 0xB8, 0x5C, 0xFF);
        public static readonly Color DimColor = new Color(0f, 0f, 0f, 0.65f);
        public static readonly Color DisabledButtonColor = new Color(0.55f, 0.55f, 0.55f, 0.55f);

        public static readonly Color TextOutlineColor = new Color32(0x0D, 0x1B, 0x4C, 0xCC);
        public static readonly Color TextUnderlayColor = new Color(0.04f, 0.08f, 0.24f, 0.55f);
        public static readonly Color TitleOutlineColor = new Color32(0x0B, 0x26, 0x6E, 0xE6);
        public static readonly Color TitleUnderlayColor = new Color(0.04f, 0.10f, 0.30f, 0.72f);

        /// <summary>Gói font và material chữ (body / title) dùng chung khi dựng UI.</summary>
        public readonly struct UiTextAssets
        {
            public readonly TMP_FontAsset Font;
            public readonly Material BodyMaterial;
            public readonly Material TitleMaterial;

            public UiTextAssets(TMP_FontAsset font, Material bodyMaterial, Material titleMaterial)
            {
                Font = font;
                BodyMaterial = bodyMaterial;
                TitleMaterial = titleMaterial;
            }
        }

        /// <summary>Nạp font Baloo 2 SDF mặc định và tạo 2 bản sao material TMP Mobile (Body / Title).</summary>
        public static UiTextAssets PrepareTextAssets(string materialPrefix)
        {
            TMP_FontAsset font = TMP_Settings.defaultFontAsset;
            if (font == null)
            {
                font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(FallbackFontPath);
            }

            Shader mobileShader = AssetDatabase.LoadAssetAtPath<Shader>(TmpMobileShaderPath);
            Material bodyMaterial = CreateTextMaterial(
                font,
                mobileShader,
                $"Baloo2 SDF - {materialPrefix} Body",
                TextOutlineColor,
                outlineWidth: 0.14f,
                TextUnderlayColor,
                underlayOffsetY: -0.35f,
                underlayDilate: 0.12f,
                underlaySoftness: 0.25f);

            Material titleMaterial = CreateTextMaterial(
                font,
                mobileShader,
                $"Baloo2 SDF - {materialPrefix} Title",
                TitleOutlineColor,
                outlineWidth: 0.16f,
                TitleUnderlayColor,
                underlayOffsetY: -0.55f,
                underlayDilate: 0.18f,
                underlaySoftness: 0.30f);

            return new UiTextAssets(font, bodyMaterial, titleMaterial);
        }

        /// <summary>Tạo bản sao material TMP Mobile với viền và bóng đổ chuyển qua <see cref="TextColor.Display"/>.</summary>
        public static Material CreateTextMaterial(
            TMP_FontAsset font,
            Shader mobileShader,
            string materialName,
            Color outlineColor,
            float outlineWidth,
            Color underlayColor,
            float underlayOffsetY,
            float underlayDilate,
            float underlaySoftness)
        {
            if (font == null || font.material == null)
            {
                return null;
            }

            ShaderUtilities.GetShaderPropertyIDs();

            Material mat = new Material(font.material)
            {
                name = materialName
            };

            if (mobileShader != null && mat.shader != mobileShader)
            {
                mat.shader = mobileShader;
            }

            if (font.atlasTexture != null)
            {
                mat.SetTexture(ShaderUtilities.ID_MainTex, font.atlasTexture);
            }

            mat.EnableKeyword(ShaderUtilities.Keyword_Outline);
            mat.SetColor(ShaderUtilities.ID_OutlineColor, TextColor.Display(outlineColor));
            mat.SetFloat(ShaderUtilities.ID_OutlineWidth, outlineWidth);
            mat.SetFloat(ShaderUtilities.ID_OutlineSoftness, 0.05f);

            mat.EnableKeyword(ShaderUtilities.Keyword_Underlay);
            mat.SetColor(ShaderUtilities.ID_UnderlayColor, TextColor.Display(underlayColor));
            mat.SetFloat(ShaderUtilities.ID_UnderlayOffsetX, 0f);
            mat.SetFloat(ShaderUtilities.ID_UnderlayOffsetY, underlayOffsetY);
            mat.SetFloat(ShaderUtilities.ID_UnderlayDilate, underlayDilate);
            mat.SetFloat(ShaderUtilities.ID_UnderlaySoftness, underlaySoftness);

            ShaderUtilities.UpdateShaderRatios(mat);
            return mat;
        }

        /// <summary>Cấu hình <see cref="CanvasScaler"/> chuẩn 1080×1920 khớp theo chiều rộng.</summary>
        public static void ConfigureCanvasScalerMatchWidth(Transform canvasTransform, string logTag)
        {
            CanvasScaler scaler = canvasTransform.GetComponent<CanvasScaler>();
            if (scaler == null)
            {
                Debug.LogWarning($"[{logTag}] Không tìm thấy CanvasScaler trên '{canvasTransform.name}'.");
                return;
            }

            Undo.RecordObject(scaler, $"Configure {canvasTransform.name} CanvasScaler");
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1080f, 1920f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0f;
            EditorUtility.SetDirty(scaler);
        }

        /// <summary>Xóa toàn bộ con trực tiếp của <paramref name="parent"/> (có ghi nhận Undo).</summary>
        public static void ClearChildren(Transform parent)
        {
            for (int i = parent.childCount - 1; i >= 0; i--)
            {
                Undo.DestroyObjectImmediate(parent.GetChild(i).gameObject);
            }
        }

        /// <summary>Xóa con trùng tên (nếu có) rồi tạo mới <see cref="RectTransform"/> con.</summary>
        public static RectTransform RecreateChild(Transform parent, string name)
        {
            Transform existing = parent.Find(name);
            if (existing != null)
            {
                Undo.DestroyObjectImmediate(existing.gameObject);
            }

            return EditorChildren.Rect(parent, name);
        }

        /// <summary>Giãn kín <see cref="RectTransform"/> theo cha.</summary>
        public static void StretchFull(RectTransform rect)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
            rect.localScale = Vector3.one;
        }

        /// <summary>Giãn <see cref="RectTransform"/> theo cha với lề ngang / dọc.</summary>
        public static void StretchWithPadding(RectTransform rect, float horizontalPadding, float verticalPadding)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.offsetMin = new Vector2(horizontalPadding, verticalPadding);
            rect.offsetMax = new Vector2(-horizontalPadding, -verticalPadding);
            rect.localScale = Vector3.one;
        }

        /// <summary>Áp sprite 9-slice cho <see cref="Image"/> kèm màu dự phòng khi thiếu sprite.</summary>
        public static void ApplySlicedImage(
            Image image,
            Sprite sprite,
            float ppuMultiplier,
            Color fallbackColor,
            bool raycastTarget)
        {
            image.sprite = sprite;
            image.type = sprite != null ? Image.Type.Sliced : Image.Type.Simple;
            image.pixelsPerUnitMultiplier = ppuMultiplier;
            image.color = sprite != null ? Color.white : fallbackColor;
            image.raycastTarget = raycastTarget;
        }

        /// <summary>Gắn và cấu hình màu trạng thái cho <see cref="Button"/>.</summary>
        public static Button ConfigureButton(GameObject buttonObject, Graphic targetGraphic)
        {
            Button button = EditorChildren.On<Button>(buttonObject);
            button.targetGraphic = targetGraphic;
            ColorBlock colors = button.colors;
            colors.normalColor = Color.white;
            colors.highlightedColor = new Color(1f, 1f, 1f, 0.95f);
            colors.pressedColor = new Color(0.85f, 0.85f, 0.85f, 1f);
            colors.selectedColor = Color.white;
            colors.disabledColor = DisabledButtonColor;
            button.colors = colors;
            return button;
        }

        /// <summary>Gắn <see cref="ButtonPress"/> và thu tham chiếu con ngay trong Editor.</summary>
        public static void AttachButtonPress(GameObject buttonObject)
        {
            ButtonPress press = EditorChildren.On<ButtonPress>(buttonObject);
            press.EditorCollect();
            EditorUtility.SetDirty(press);
        }

        /// <summary>Tạo <see cref="TextMeshProUGUI"/> dùng font Baloo 2 (không bật Bold giả).</summary>
        public static TextMeshProUGUI CreateText(
            Transform parent,
            string name,
            string content,
            float fontSize,
            Color color,
            TextAlignmentOptions alignment,
            TMP_FontAsset font,
            Material sharedMaterial)
        {
            RectTransform rect = EditorChildren.Rect(parent, name);
            TextMeshProUGUI tmp = EditorChildren.On<TextMeshProUGUI>(rect.gameObject);
            if (font != null)
            {
                tmp.font = font;
            }

            if (sharedMaterial != null)
            {
                tmp.fontSharedMaterial = sharedMaterial;
            }

            tmp.text = content;
            tmp.fontSize = fontSize;
            tmp.color = color;
            tmp.alignment = alignment;
            tmp.fontStyle = FontStyles.Normal;
            tmp.enableWordWrapping = false;
            tmp.raycastTarget = false;
            return tmp;
        }

        /// <summary>Tạo nút Sliced chuẩn kèm nhãn chữ và <see cref="ButtonPress"/>.</summary>
        public static Button CreateSlicedButton(
            Transform parent,
            string name,
            string label,
            Sprite sprite,
            float ppuMultiplier,
            float fontSize,
            UiTextAssets textAssets,
            out TextMeshProUGUI labelText)
        {
            RectTransform rect = EditorChildren.Rect(parent, name);

            Image image = EditorChildren.On<Image>(rect.gameObject);
            ApplySlicedImage(image, sprite, ppuMultiplier, FallbackButtonColor, raycastTarget: true);

            Button button = ConfigureButton(rect.gameObject, image);

            labelText = CreateText(
                rect,
                "Label",
                label,
                fontSize,
                Color.white,
                TextAlignmentOptions.Center,
                textAssets.Font,
                textAssets.BodyMaterial);
            StretchWithPadding(labelText.rectTransform, horizontalPadding: 24f, verticalPadding: 8f);

            AttachButtonPress(rect.gameObject);
            return button;
        }

        /// <summary>Tìm một Transform theo tên trong toàn bộ scene (kể cả object đang tắt).</summary>
        public static Transform FindInScene(Scene scene, string objectName)
        {
            GameObject[] roots = scene.GetRootGameObjects();
            for (int i = 0; i < roots.Length; i++)
            {
                Transform[] transforms = roots[i].GetComponentsInChildren<Transform>(true);
                for (int j = 0; j < transforms.Length; j++)
                {
                    if (string.Equals(transforms[j].name, objectName, StringComparison.Ordinal))
                    {
                        return transforms[j];
                    }
                }
            }

            return null;
        }

        /// <summary>Đảm bảo con <c>Popups</c> phủ kín dưới <paramref name="popupCanvas"/>.</summary>
        public static RectTransform EnsurePopupsRoot(Transform popupCanvas)
        {
            if (popupCanvas == null)
            {
                return null;
            }

            Transform existing = popupCanvas.Find(PopupsRootName);
            if (existing is RectTransform existingRect)
            {
                return existingRect;
            }

            RectTransform created = EditorChildren.Rect(popupCanvas, PopupsRootName);
            StretchFull(created);
            return created;
        }

        /// <summary>
        /// Đảm bảo dưới <paramref name="popupsRoot"/> có instance prefab <c>&lt;popupName&gt;.prefab</c> tắt sẵn:
        /// nếu đã có object cùng tên mang component <typeparamref name="T"/> thì giữ nguyên (chỉ đảm bảo tắt);
        /// ngược lại khởi tạo từ <c>Assets/_Project/Prefabs/UI/Popups/&lt;popupName&gt;.prefab</c>.
        /// </summary>
        public static T EnsurePopupPrefab<T>(Transform popupsRoot, string popupName, string logTag) where T : Component
        {
            if (popupsRoot == null)
            {
                return null;
            }

            Transform existing = popupsRoot.Find(popupName);
            if (existing != null)
            {
                T existingComponent = existing.GetComponent<T>();
                if (existingComponent != null)
                {
                    existing.gameObject.SetActive(false);
                    return existingComponent;
                }

                Undo.DestroyObjectImmediate(existing.gameObject);
            }

            string prefabPath = PopupPrefabFolder + popupName + ".prefab";
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
            if (prefab == null)
            {
                Debug.LogError($"[{logTag}] Không tìm thấy prefab popup tại '{prefabPath}'.");
                return null;
            }

            GameObject instance = PrefabUtility.InstantiatePrefab(prefab, popupsRoot) as GameObject;
            if (instance == null)
            {
                Debug.LogError($"[{logTag}] Không thể khởi tạo prefab '{prefabPath}'.");
                return null;
            }

            instance.name = popupName;
            instance.SetActive(false);
            Undo.RegisterCreatedObjectUndo(instance, "Instantiate " + popupName);

            T component = instance.GetComponent<T>();
            if (component == null)
            {
                Debug.LogError($"[{logTag}] Prefab '{prefabPath}' thiếu component {typeof(T).Name}.", instance);
            }

            return component;
        }

        /// <summary>Nạp sprite trong thư mục <c>Source/Art/UI/Gameplay/</c>.</summary>
        public static Sprite LoadGameplaySprite(string fileName, string logTag)
        {
            string path = GameplaySpriteFolder + fileName;
            Sprite sprite = AssetDatabase.LoadAssetAtPath<Sprite>(path);
            if (sprite == null)
            {
                Debug.LogWarning($"[{logTag}] Không tìm thấy sprite tại '{path}'.");
            }

            return sprite;
        }

        public static void SetObject(SerializedObject so, string propertyName, UnityEngine.Object value, string logTag)
        {
            SerializedProperty prop = so.FindProperty(propertyName);
            if (prop != null)
            {
                prop.objectReferenceValue = value;
            }
            else
            {
                Debug.LogWarning($"[{logTag}] Không tìm thấy field '{propertyName}' trên {so.targetObject.GetType().Name}.");
            }
        }

        public static void SetObjectArray(SerializedObject so, string propertyName, UnityEngine.Object[] values, string logTag)
        {
            SerializedProperty prop = so.FindProperty(propertyName);
            if (prop == null)
            {
                Debug.LogWarning($"[{logTag}] Không tìm thấy mảng '{propertyName}' trên {so.targetObject.GetType().Name}.");
                return;
            }

            prop.arraySize = values != null ? values.Length : 0;
            for (int i = 0; i < prop.arraySize; i++)
            {
                prop.GetArrayElementAtIndex(i).objectReferenceValue = values[i];
            }
        }

        public static void SetBool(SerializedObject so, string propertyName, bool value)
        {
            SerializedProperty prop = so.FindProperty(propertyName);
            if (prop != null)
            {
                prop.boolValue = value;
            }
        }

        public static void SetFloat(SerializedObject so, string propertyName, float value)
        {
            SerializedProperty prop = so.FindProperty(propertyName);
            if (prop != null)
            {
                prop.floatValue = value;
            }
        }

        public static void SetInt(SerializedObject so, string propertyName, int value)
        {
            SerializedProperty prop = so.FindProperty(propertyName);
            if (prop != null)
            {
                prop.intValue = value;
            }
        }
    }
}
