using System;
using SnackyGo.Core.Foundation;
using SnackyGo.Shared;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace SnackyGo.Features.Gameplay
{
    /// <summary>
    /// Công cụ Editor dựng hệ thống UI màn chơi trên scene <c>Main</c> đang mở:
    /// dựng <c>GameplayHUD</c>, <c>Toast</c>, <c>GameplayUI</c> dưới <c>Canvas_HUD</c>,
    /// và đảm bảo các popup kết quả (<see cref="WinPopup"/>, <see cref="TrayFullPopup"/>, <see cref="LosePopup"/>,
    /// <see cref="QuitLevelPopup"/>) dưới <c>Canvas_Popup/Popups</c> được khởi tạo từ prefab PawShika (tắt sẵn).
    /// </summary>
    public static class GameplayUIBuilder
    {
        private const string LogTag = "GameplayUIBuilder";
        private const string RequiredSceneName = "Main";
        private const string HudCanvasName = "Canvas_HUD";
        private const string PopupCanvasName = "Canvas_Popup";

        private const string SpriteFolder = "Assets/_Project/Source/Art/UI/Gameplay/";
        private const string PraiseSpriteFolder = "Assets/_Project/Source/Art/UI/Gameplay/Praise/";
        private static readonly string[] PraiseSpriteFileNames =
        {
            "Nice.png",
            "Like.png",
            "Great.png",
            "Wow.png",
            "Beauty.png",
            "Amazing.png",
            "Perfect.png"
        };
        private const string SettingsButtonPrefabPath = "Assets/_Project/Prefabs/UI/Menu/UI/Widgets/SettingsButton.prefab";
        private const string FallbackSettingsButtonBgPath = "Assets/_Project/Source/Art/UI/Menu/UI/Common/Frames_Borders/khung_setting_4.png";
        private const string LevelPillSpritePath = "Assets/_Project/Source/Art/UI/Menu/UI/Common/Frames_Borders/khung_pill_kem.png";
        private const string HudFontPath = "Assets/_Project/Source/Art/Fonts/LilitaOne/VN-Lilita-One SDF.asset";
        private const string HudFontMaterialPath = "Assets/_Project/Source/Art/Fonts/LilitaOne/VN-Lilita-One SDF - Outline Brown.mat";
        private const string BuiltinUiSpritePath = "UI/Skin/UISprite.psd";
        private const string BuiltinUiBackgroundPath = "UI/Skin/Background.psd";
        private const string TmpMobileShaderPath = "Assets/TextMesh Pro/Shaders/TMP_SDF-Mobile.shader";
        private const string FallbackFontPath = "Assets/_Project/Source/Art/Fonts/Baloo2/Baloo2 SDF.asset";

        private static readonly Color FallbackPillColor = new Color32(0x12, 0x1B, 0x36, 0xE6);
        private static readonly Color FallbackButtonColor = new Color32(0x2E, 0xB8, 0x5C, 0xFF);
        private static readonly Color DisabledButtonColor = new Color(0.55f, 0.55f, 0.55f, 0.55f);
        private static readonly Color ProgressTrackColor = new Color32(0x5A, 0x3A, 0x22, 0x99);
        private static readonly Color ProgressFillColor = new Color32(0x7B, 0xD3, 0x5A, 0xFF);

        private static readonly Color TextOutlineColor = new Color32(0x0D, 0x1B, 0x4C, 0xCC);
        private static readonly Color TextUnderlayColor = new Color(0.04f, 0.08f, 0.24f, 0.55f);
        private static readonly Color ToastTextColor = new Color32(0x2B, 0x3A, 0x8C, 0xFF);
        private static readonly Color PraiseSparkleGoldColor = new Color32(0xFF, 0xE0, 0x66, 0xFF);

        private const float HudHeight = 124f;
        private const float HudSidePadding = 24f;
        private const float HudTopPadding = 10f;
        private const float HudButtonSize = 104f;
        private const float SettingsGearSize = 68f;
        private const float RestartIconSize = 64f;
        private const float LevelPillWidth = 300f;
        private const float LevelPillHeight = 68f;
        private const float LevelTextFontSize = 48f;
        private const float ProgressBarWidth = 340f;
        private const float ProgressBarHeight = 26f;
        private const float ProgressBarGap = 10f;
        private const float ProgressFillInset = 3f;
        private const float ProgressTextFontSize = 24f;
        private const float ToastPillPpuMultiplier = 1f;
        private const float PraiseBadgeWidth = 340f;
        private const float PraiseBadgeAspect = 64f / 308f;
        private const int PraiseSparkleCount = 6;
        private const float PraiseSparkleDefaultSize = 54f;

        private readonly struct UiSprites
        {
            public readonly Sprite RestartButtonBg;
            public readonly Sprite IconRestart;
            public readonly Sprite LevelPillFrame;
            public readonly Sprite ProgressRounded;
            public readonly Sprite ToastFrame;

            public UiSprites(
                Sprite restartButtonBg,
                Sprite iconRestart,
                Sprite levelPillFrame,
                Sprite progressRounded,
                Sprite toastFrame)
            {
                RestartButtonBg = restartButtonBg;
                IconRestart = iconRestart;
                LevelPillFrame = levelPillFrame;
                ProgressRounded = progressRounded;
                ToastFrame = toastFrame;
            }
        }

        private readonly struct UiTextAssets
        {
            public readonly TMP_FontAsset Font;
            public readonly Material BodyMaterial;
            public readonly TMP_FontAsset HudFont;
            public readonly Material HudOutlineMaterial;

            public UiTextAssets(
                TMP_FontAsset font,
                Material bodyMaterial,
                TMP_FontAsset hudFont,
                Material hudOutlineMaterial)
            {
                Font = font;
                BodyMaterial = bodyMaterial;
                HudFont = hudFont;
                HudOutlineMaterial = hudOutlineMaterial;
            }
        }

        /// <summary>
        /// Dựng mới (hoặc dựng lại) GameplayHUD / Toast / GameplayUI trên scene <c>Main</c>,
        /// khởi tạo các popup prefab PawShika dưới <c>Canvas_Popup/Popups</c> nếu chưa có,
        /// gán đầy đủ tham chiếu qua <see cref="SerializedObject"/> và đánh dấu scene đã thay đổi.
        /// </summary>
        [MenuItem("Tools/SnackyGo/Gameplay/Build Gameplay UI", priority = 102)]
        public static void BuildGameplayUI()
        {
            Scene activeScene = SceneManager.GetActiveScene();
            if (!activeScene.IsValid() || !activeScene.isLoaded
                || !string.Equals(activeScene.name, RequiredSceneName, StringComparison.Ordinal))
            {
                Debug.LogError(
                    $"[{LogTag}] Hãy mở scene '{RequiredSceneName}' trước khi chạy Build Gameplay UI (đang mở: '{activeScene.name}').");
                return;
            }

            Transform hudCanvas = FindInScene(activeScene, HudCanvasName);
            if (hudCanvas == null)
            {
                Debug.LogError($"[{LogTag}] Không tìm thấy '{HudCanvasName}' trong scene '{activeScene.name}'.");
                return;
            }

            Transform popupCanvas = FindInScene(activeScene, PopupCanvasName);
            if (popupCanvas == null)
            {
                Debug.LogError($"[{LogTag}] Không tìm thấy '{PopupCanvasName}' trong scene '{activeScene.name}'.");
                return;
            }

            GameObject settingsButtonPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(SettingsButtonPrefabPath);
            if (settingsButtonPrefab == null)
            {
                Debug.LogWarning($"[{LogTag}] Không tìm thấy prefab SettingsButton tại '{SettingsButtonPrefabPath}'.");
            }

            UiSprites sprites = LoadUiSprites(settingsButtonPrefab);
            UiTextAssets textAssets = PrepareTextAssets();

            Undo.IncrementCurrentGroup();
            int undoGroup = Undo.GetCurrentGroup();
            Undo.SetCurrentGroupName("Build Gameplay UI");

            ConfigureHudCanvasScaler(hudCanvas);

            GameplayHUD hud = BuildHud(hudCanvas, settingsButtonPrefab, sprites, textAssets);
            ToastView toast = BuildToast(hudCanvas, sprites, textAssets);

            RectTransform popupsRoot = UIBuildKit.EnsurePopupsRoot(popupCanvas);
            WinPopup winPopup = UIBuildKit.EnsurePopupPrefab<WinPopup>(popupsRoot, "WinPopup", LogTag);
            TrayFullPopup trayFullPopup = UIBuildKit.EnsurePopupPrefab<TrayFullPopup>(popupsRoot, "TrayFullPopup", LogTag);
            LosePopup losePopup = UIBuildKit.EnsurePopupPrefab<LosePopup>(popupsRoot, "LosePopup", LogTag);
            UIBuildKit.EnsurePopupPrefab<QuitLevelPopup>(popupsRoot, "QuitLevelPopup", LogTag);

            GameplayUI gameplayUI = BuildGameplayUIRoot(hudCanvas, hud, toast, winPopup, trayFullPopup, losePopup);
            PraisePopView praisePop = BuildPraisePop(hudCanvas);
            BindPraisePop(toast, gameplayUI, praisePop);

            UIAutoSetup.SetupIn(activeScene);

            Undo.CollapseUndoOperations(undoGroup);
            EditorSceneManager.MarkSceneDirty(activeScene);
            Selection.activeGameObject = gameplayUI.gameObject;

            Debug.Log($"[{LogTag}] Đã dựng xong GameplayUI, GameplayHUD, Toast, PraisePop và nối các popup prefab (WinPopup, TrayFullPopup, LosePopup, QuitLevelPopup) trên scene Main.");
        }

        /// <summary>
        /// Dựng riêng <c>PraisePop</c> dưới <c>Canvas_HUD</c> (không dựng lại HUD hay Toast),
        /// nối vào <see cref="ToastView"/> và <see cref="GameplayUI"/> hiện có rồi lưu scene <c>Main</c>.
        /// </summary>
        [MenuItem("Tools/SnackyGo/Gameplay/Build Praise Pop", priority = 103)]
        public static void BuildPraisePopMenu()
        {
            Scene activeScene = SceneManager.GetActiveScene();
            if (!activeScene.IsValid() || !activeScene.isLoaded
                || !string.Equals(activeScene.name, RequiredSceneName, StringComparison.Ordinal))
            {
                Debug.LogError(
                    $"[{LogTag}] Hãy mở scene '{RequiredSceneName}' trước khi chạy Build Praise Pop (đang mở: '{activeScene.name}').");
                return;
            }

            Transform hudCanvas = FindInScene(activeScene, HudCanvasName);
            if (hudCanvas == null)
            {
                Debug.LogError($"[{LogTag}] Không tìm thấy '{HudCanvasName}' trong scene '{activeScene.name}'.");
                return;
            }

            Undo.IncrementCurrentGroup();
            int undoGroup = Undo.GetCurrentGroup();
            Undo.SetCurrentGroupName("Build Praise Pop");

            PraisePopView praisePop = BuildPraisePop(hudCanvas);
            ToastView toast = hudCanvas.GetComponentInChildren<ToastView>(true);
            GameplayUI gameplayUI = hudCanvas.GetComponentInChildren<GameplayUI>(true);
            BindPraisePop(toast, gameplayUI, praisePop);

            Undo.CollapseUndoOperations(undoGroup);
            EditorSceneManager.MarkSceneDirty(activeScene);
            EditorSceneManager.SaveScene(activeScene);
            Selection.activeGameObject = praisePop.gameObject;

            Debug.Log($"[{LogTag}] Đã dựng xong PraisePop dưới {HudCanvasName} và nối vào ToastView / GameplayUI trên scene {RequiredSceneName}.");
        }

        /// <summary>
        /// Dựng mới (hoặc dựng lại) object <c>PraisePop</c> là con cuối cùng của <paramref name="hudCanvas"/>
        /// gồm <c>Sparkles</c> (6 ngôi sao) và <c>Badge</c>, kèm nạp 7 sprite lời khen.
        /// </summary>
        public static PraisePopView BuildPraisePop(Transform hudCanvas)
        {
            RectTransform root = RecreateChild(hudCanvas, "PraisePop");
            root.anchorMin = new Vector2(0.5f, 0.525f);
            root.anchorMax = new Vector2(0.5f, 0.525f);
            root.pivot = new Vector2(0.5f, 0.5f);
            root.anchoredPosition = Vector2.zero;
            root.sizeDelta = new Vector2(600f, 200f);
            root.localScale = Vector3.one;

            CanvasGroup group = EditorChildren.On<CanvasGroup>(root.gameObject);
            group.alpha = 0f;
            group.interactable = false;
            group.blocksRaycasts = false;

            // Con 1: Nhóm 6 ngôi sao bung từ tâm (sprite procedural gán lúc Awake).
            RectTransform sparklesRoot = EditorChildren.Rect(root, "Sparkles");
            CenterRect(sparklesRoot, Vector2.zero);
            Image[] sparkleImages = new Image[PraiseSparkleCount];
            for (int i = 0; i < PraiseSparkleCount; i++)
            {
                RectTransform spRect = EditorChildren.Rect(sparklesRoot, $"Sparkle_{i}");
                CenterRect(spRect, new Vector2(PraiseSparkleDefaultSize, PraiseSparkleDefaultSize));
                spRect.localScale = Vector3.zero;

                Image spImage = EditorChildren.On<Image>(spRect.gameObject);
                spImage.sprite = null;
                spImage.type = Image.Type.Simple;
                spImage.preserveAspect = true;
                spImage.color = (i % 2 == 0) ? PraiseSparkleGoldColor : Color.white;
                spImage.raycastTarget = false;
                sparkleImages[i] = spImage;
            }

            // Nạp 7 ảnh chữ khen từ Assets/_Project/Source/Art/UI/Gameplay/Praise/.
            Sprite[] badgeSprites = new Sprite[PraiseSpriteFileNames.Length];
            Sprite previewSprite = null;
            for (int i = 0; i < PraiseSpriteFileNames.Length; i++)
            {
                Sprite loaded = LoadSpriteAtPath(PraiseSpriteFolder + PraiseSpriteFileNames[i]);
                badgeSprites[i] = loaded;
                if (previewSprite == null && loaded != null)
                {
                    previewSprite = loaded;
                }
            }

            // Con 2: Ảnh chữ khen ở lớp trên cùng, giữ đúng tỉ lệ 308×64.
            RectTransform badgeRect = EditorChildren.Rect(root, "Badge");
            CenterRect(badgeRect, new Vector2(PraiseBadgeWidth, PraiseBadgeWidth * PraiseBadgeAspect));
            Image badgeImage = EditorChildren.On<Image>(badgeRect.gameObject);
            badgeImage.sprite = previewSprite;
            badgeImage.type = Image.Type.Simple;
            badgeImage.preserveAspect = true;
            badgeImage.color = Color.white;
            badgeImage.raycastTarget = false;

            PraisePopView praisePop = EditorChildren.On<PraisePopView>(root.gameObject);
            SerializedObject so = new SerializedObject(praisePop);
            SetObject(so, "root", root);
            SetObject(so, "group", group);
            SetObject(so, "badge", badgeImage);
            SetObjectArray(so, "sparkles", sparkleImages);
            SetObjectArray(so, "badgeSprites", badgeSprites);
            SetFloat(so, "badgeWidth", PraiseBadgeWidth);
            so.ApplyModifiedProperties();
            EditorUtility.SetDirty(praisePop);

            root.SetAsLastSibling();
            return praisePop;
        }

        private static void BindPraisePop(ToastView toast, GameplayUI gameplayUI, PraisePopView praisePop)
        {
            if (toast != null)
            {
                SerializedObject toastSo = new SerializedObject(toast);
                SetObject(toastSo, "praisePop", praisePop);
                toastSo.ApplyModifiedProperties();
                EditorUtility.SetDirty(toast);
            }
            else
            {
                Debug.LogWarning($"[{LogTag}] Không tìm thấy ToastView dưới '{HudCanvasName}' để gán praisePop.");
            }

            if (gameplayUI != null)
            {
                SerializedObject uiSo = new SerializedObject(gameplayUI);
                SetObject(uiSo, "praisePop", praisePop);
                uiSo.ApplyModifiedProperties();
                EditorUtility.SetDirty(gameplayUI);
            }
            else
            {
                Debug.LogWarning($"[{LogTag}] Không tìm thấy GameplayUI dưới '{HudCanvasName}' để gán praisePop.");
            }
        }

        private static UiSprites LoadUiSprites(GameObject settingsButtonPrefab)
        {
            return new UiSprites(
                restartButtonBg: ResolveRestartButtonBackground(settingsButtonPrefab),
                iconRestart: LoadGameplaySprite("UI_IconRestart.png"),
                levelPillFrame: LoadSpriteAtPath(LevelPillSpritePath),
                progressRounded: LoadBuiltinRoundedSprite(),
                toastFrame: LoadGameplaySprite("UI_ToastPill.png"));
        }

        private static Sprite ResolveRestartButtonBackground(GameObject settingsButtonPrefab)
        {
            if (settingsButtonPrefab != null)
            {
                Image rootImage = settingsButtonPrefab.GetComponent<Image>();
                if (rootImage != null && rootImage.sprite != null)
                {
                    return rootImage.sprite;
                }
            }

            return LoadSpriteAtPath(FallbackSettingsButtonBgPath);
        }

        private static Sprite LoadBuiltinRoundedSprite()
        {
            Sprite sprite = AssetDatabase.GetBuiltinExtraResource<Sprite>(BuiltinUiSpritePath);
            if (sprite == null)
            {
                sprite = AssetDatabase.GetBuiltinExtraResource<Sprite>(BuiltinUiBackgroundPath);
            }

            if (sprite == null)
            {
                Debug.LogWarning($"[{LogTag}] Không nạp được sprite UI bo tròn mặc định của Unity.");
            }

            return sprite;
        }

        private static UiTextAssets PrepareTextAssets()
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
                "Baloo2 SDF - GameplayUI Body",
                TextOutlineColor,
                outlineWidth: 0.14f,
                TextUnderlayColor,
                underlayOffsetY: -0.35f,
                underlayDilate: 0.12f,
                underlaySoftness: 0.25f);

            TMP_FontAsset hudFont = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(HudFontPath);
            Material hudMaterial;
            if (hudFont != null)
            {
                hudMaterial = AssetDatabase.LoadAssetAtPath<Material>(HudFontMaterialPath);
                if (hudMaterial == null)
                {
                    Debug.LogWarning($"[{LogTag}] Không tìm thấy material chữ HUD tại '{HudFontMaterialPath}', dùng material mặc định của font.");
                    hudMaterial = hudFont.material;
                }
            }
            else
            {
                Debug.LogWarning($"[{LogTag}] Không tìm thấy font HUD tại '{HudFontPath}', dùng font dự phòng.");
                hudFont = font;
                hudMaterial = bodyMaterial;
            }

            return new UiTextAssets(font, bodyMaterial, hudFont, hudMaterial);
        }

        private static Material CreateTextMaterial(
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

        private static void ConfigureHudCanvasScaler(Transform hudCanvas)
        {
            CanvasScaler scaler = hudCanvas.GetComponent<CanvasScaler>();
            if (scaler == null)
            {
                Debug.LogWarning($"[{LogTag}] Không tìm thấy CanvasScaler trên '{HudCanvasName}'.");
                return;
            }

            // Khớp theo bề rộng (matchWidthOrHeight = 0) để dải HUD 124 px ở 1080 khớp đúng 62 px thiết kế của bố cục 3D.
            Undo.RecordObject(scaler, "Set Canvas_HUD Match Width");
            scaler.matchWidthOrHeight = 0f;
            EditorUtility.SetDirty(scaler);
        }

        private static GameplayHUD BuildHud(
            Transform hudCanvas,
            GameObject settingsButtonPrefab,
            UiSprites sprites,
            UiTextAssets textAssets)
        {
            RectTransform root = RecreateChild(hudCanvas, "GameplayHUD");
            StretchFull(root);

            SafeAreaZone safeArea = EditorChildren.On<SafeAreaZone>(root.gameObject);
            SerializedObject safeSo = new SerializedObject(safeArea);
            SetBool(safeSo, "top", true);
            SetBool(safeSo, "bottom", false);
            SetBool(safeSo, "left", true);
            SetBool(safeSo, "right", true);
            safeSo.ApplyModifiedProperties();

            // Vùng chứa thanh HUD cao 124 px ở cạnh trên bên trong SafeAreaZone, trong suốt để lộ nền camera.
            RectTransform topBar = EditorChildren.Rect(root, "TopBar");
            topBar.anchorMin = new Vector2(0f, 1f);
            topBar.anchorMax = new Vector2(1f, 1f);
            topBar.pivot = new Vector2(0.5f, 1f);
            topBar.anchoredPosition = Vector2.zero;
            topBar.sizeDelta = new Vector2(0f, HudHeight);

            // Trái: instance prefab SettingsButton (cỡ 104×104, GameBootstrapCollector tự gom khi lưu scene / vào Play).
            CreateSettingsButton(topBar, settingsButtonPrefab);

            // Phải: nút chơi lại cùng kiểu nút bánh răng (nền từ SettingsButton prefab + icon chơi lại).
            Button restartButton = CreateRestartButton(topBar, sprites);

            // Giữa trên: khung kem nút bấm 380×68 hiển thị "LEVEL N" để mở popup Chọn màn.
            RectTransform levelPill = EditorChildren.Rect(topBar, "LevelPill");
            levelPill.anchorMin = new Vector2(0.5f, 1f);
            levelPill.anchorMax = new Vector2(0.5f, 1f);
            levelPill.pivot = new Vector2(0.5f, 1f);
            levelPill.anchoredPosition = new Vector2(0f, -HudTopPadding);
            levelPill.sizeDelta = new Vector2(LevelPillWidth, LevelPillHeight);

            Image levelPillBg = EditorChildren.On<Image>(levelPill.gameObject);
            bool levelPillHasBorder = sprites.LevelPillFrame != null && sprites.LevelPillFrame.border != Vector4.zero;
            levelPillBg.sprite = sprites.LevelPillFrame;
            levelPillBg.type = levelPillHasBorder ? Image.Type.Sliced : Image.Type.Simple;
            levelPillBg.pixelsPerUnitMultiplier = 1f;
            levelPillBg.color = sprites.LevelPillFrame != null ? Color.white : FallbackPillColor;
            levelPillBg.raycastTarget = true;

            Button levelButton = ConfigureButton(levelPill.gameObject, levelPillBg);

            TextMeshProUGUI levelText = CreateText(
                levelPill,
                "LevelText",
                "LEVEL 1",
                fontSize: LevelTextFontSize,
                Color.white,
                TextAlignmentOptions.Center,
                textAssets.HudFont,
                textAssets.HudOutlineMaterial);
            StretchWithPadding(levelText.rectTransform, horizontalPadding: 20f, verticalPadding: 4f);

            // Nút ẩn (chạm đúp mở Chọn màn): không lún / tối / âm / rung để người chơi không nhận ra, tránh bấm nhầm
            levelButton.transition = Selectable.Transition.None;
            AttachButtonPress(levelPill.gameObject);
            levelPill.GetComponent<ButtonPress>().enabled = false;
            EditorChildren.On<NoClickSound>(levelPill.gameObject);
            EditorChildren.On<NoClickVibrate>(levelPill.gameObject);

            // Giữa dưới (vẫn nằm gọn trong 124 px): thanh tiến độ 340×26 gồm track tối bo tròn, fill xanh lá và chữ "0%".
            RectTransform progressBar = EditorChildren.Rect(topBar, "ProgressBar");
            progressBar.anchorMin = new Vector2(0.5f, 1f);
            progressBar.anchorMax = new Vector2(0.5f, 1f);
            progressBar.pivot = new Vector2(0.5f, 1f);
            progressBar.anchoredPosition = new Vector2(0f, -(HudTopPadding + LevelPillHeight + ProgressBarGap));
            progressBar.sizeDelta = new Vector2(ProgressBarWidth, ProgressBarHeight);

            Image trackImage = EditorChildren.On<Image>(progressBar.gameObject);
            bool trackHasBorder = sprites.ProgressRounded != null && sprites.ProgressRounded.border != Vector4.zero;
            trackImage.sprite = sprites.ProgressRounded;
            trackImage.type = trackHasBorder ? Image.Type.Sliced : Image.Type.Simple;
            trackImage.pixelsPerUnitMultiplier = 1f;
            trackImage.color = ProgressTrackColor;
            trackImage.raycastTarget = false;

            RectTransform fillRect = EditorChildren.Rect(progressBar, "Fill");
            StretchWithPadding(fillRect, horizontalPadding: ProgressFillInset, verticalPadding: ProgressFillInset);
            Image progressFill = EditorChildren.On<Image>(fillRect.gameObject);
            progressFill.sprite = sprites.ProgressRounded;
            progressFill.type = Image.Type.Filled;
            progressFill.fillMethod = Image.FillMethod.Horizontal;
            progressFill.fillOrigin = (int)Image.OriginHorizontal.Left;
            progressFill.fillAmount = 0f;
            progressFill.color = ProgressFillColor;
            progressFill.raycastTarget = false;

            TextMeshProUGUI progressText = CreateText(
                progressBar,
                "ProgressText",
                "0%",
                fontSize: ProgressTextFontSize,
                Color.white,
                TextAlignmentOptions.Center,
                textAssets.HudFont,
                textAssets.HudOutlineMaterial);
            StretchWithPadding(progressText.rectTransform, horizontalPadding: 8f, verticalPadding: -4f);

            GameplayHUD hud = EditorChildren.On<GameplayHUD>(root.gameObject);
            SerializedObject hudSo = new SerializedObject(hud);
            SetObject(hudSo, "levelText", levelText);
            SetObject(hudSo, "progressText", progressText);
            SetObject(hudSo, "progressFill", progressFill);
            SetObject(hudSo, "levelButton", levelButton);
            SetObject(hudSo, "restartButton", restartButton);
            SetObject(hudSo, "homeButton", null);
            hudSo.ApplyModifiedProperties();
            EditorUtility.SetDirty(hud);

            DataGameThemeBuilder.ApplyHud(hud);
            return hud;
        }

        private static RectTransform CreateSettingsButton(Transform topBar, GameObject settingsButtonPrefab)
        {
            if (settingsButtonPrefab == null)
            {
                Debug.LogError($"[{LogTag}] Không tìm thấy prefab SettingsButton tại '{SettingsButtonPrefabPath}'.");
                return null;
            }

            GameObject instance = PrefabUtility.InstantiatePrefab(settingsButtonPrefab, topBar) as GameObject;
            if (instance == null)
            {
                Debug.LogError($"[{LogTag}] Không thể khởi tạo prefab '{SettingsButtonPrefabPath}'.");
                return null;
            }

            instance.name = "SettingsButton";
            Undo.RegisterCreatedObjectUndo(instance, "Instantiate SettingsButton");

            RectTransform rect = instance.transform as RectTransform;
            if (rect != null)
            {
                rect.anchorMin = new Vector2(0f, 0.5f);
                rect.anchorMax = new Vector2(0f, 0.5f);
                rect.pivot = new Vector2(0f, 0.5f);
                rect.anchoredPosition = new Vector2(HudSidePadding, 0f);
                rect.sizeDelta = new Vector2(HudButtonSize, HudButtonSize);
                rect.localScale = Vector3.one;
                PrefabUtility.RecordPrefabInstancePropertyModifications(rect);

                // Co icon bánh răng con theo tỉ lệ khung nút 104×104 (prefab gốc 150×150, bánh răng 100×100).
                Transform gearTransform = rect.Find("Gear");
                if (gearTransform is RectTransform gearRect)
                {
                    gearRect.sizeDelta = new Vector2(SettingsGearSize, SettingsGearSize);
                    gearRect.anchoredPosition = new Vector2(0f, 1.2f);
                    PrefabUtility.RecordPrefabInstancePropertyModifications(gearRect);

                    LayoutElement gearLayout = gearRect.GetComponent<LayoutElement>();
                    if (gearLayout != null)
                    {
                        gearLayout.preferredWidth = SettingsGearSize;
                        gearLayout.preferredHeight = SettingsGearSize;
                        PrefabUtility.RecordPrefabInstancePropertyModifications(gearLayout);
                    }
                }
            }

            return rect;
        }

        private static Button CreateRestartButton(Transform topBar, UiSprites sprites)
        {
            RectTransform rect = EditorChildren.Rect(topBar, "RestartButton");
            rect.anchorMin = new Vector2(1f, 0.5f);
            rect.anchorMax = new Vector2(1f, 0.5f);
            rect.pivot = new Vector2(1f, 0.5f);
            rect.anchoredPosition = new Vector2(-HudSidePadding, 0f);
            rect.sizeDelta = new Vector2(HudButtonSize, HudButtonSize);

            Image buttonImage = EditorChildren.On<Image>(rect.gameObject);
            bool bgHasBorder = sprites.RestartButtonBg != null && sprites.RestartButtonBg.border != Vector4.zero;
            buttonImage.sprite = sprites.RestartButtonBg;
            buttonImage.type = bgHasBorder ? Image.Type.Sliced : Image.Type.Simple;
            buttonImage.preserveAspect = !bgHasBorder;
            buttonImage.color = sprites.RestartButtonBg != null ? Color.white : FallbackButtonColor;
            buttonImage.raycastTarget = true;

            Button button = ConfigureButton(rect.gameObject, buttonImage);

            RectTransform iconRect = EditorChildren.Rect(rect, "Icon");
            iconRect.anchorMin = new Vector2(0.5f, 0.5f);
            iconRect.anchorMax = new Vector2(0.5f, 0.5f);
            iconRect.pivot = new Vector2(0.5f, 0.5f);
            iconRect.anchoredPosition = Vector2.zero;
            iconRect.sizeDelta = new Vector2(RestartIconSize, RestartIconSize);

            Image iconImage = EditorChildren.On<Image>(iconRect.gameObject);
            iconImage.sprite = sprites.IconRestart;
            iconImage.type = Image.Type.Simple;
            iconImage.preserveAspect = true;
            iconImage.color = Color.white;
            iconImage.raycastTarget = false;

            AttachButtonPress(rect.gameObject);
            return button;
        }

        private static ToastView BuildToast(Transform hudCanvas, UiSprites sprites, UiTextAssets textAssets)
        {
            RectTransform root = RecreateChild(hudCanvas, "Toast");
            root.anchorMin = new Vector2(0.5f, 0.525f);
            root.anchorMax = new Vector2(0.5f, 0.525f);
            root.pivot = new Vector2(0.5f, 0.5f);
            root.anchoredPosition = Vector2.zero;
            root.sizeDelta = new Vector2(440f, 88f);

            Image bg = EditorChildren.On<Image>(root.gameObject);
            ApplySlicedImage(bg, sprites.ToastFrame, ToastPillPpuMultiplier, FallbackPillColor, raycastTarget: false);

            CanvasGroup group = EditorChildren.On<CanvasGroup>(root.gameObject);
            group.alpha = 0f;
            group.interactable = false;
            group.blocksRaycasts = false;

            // Dùng material gốc không viền / không bóng của font để chữ xanh đậm nổi gọn trên khung kem.
            Material plainMaterial = textAssets.Font != null ? textAssets.Font.material : null;
            TextMeshProUGUI messageText = CreateText(
                root,
                "Text",
                string.Empty,
                fontSize: 40f,
                ToastTextColor,
                TextAlignmentOptions.Center,
                textAssets.Font,
                plainMaterial);
            StretchWithPadding(messageText.rectTransform, horizontalPadding: 24f, verticalPadding: 8f);
            messageText.enableWordWrapping = true;

            ToastView toast = EditorChildren.On<ToastView>(root.gameObject);
            SerializedObject so = new SerializedObject(toast);
            SetObject(so, "group", group);
            SetObject(so, "text", messageText);
            SetObject(so, "body", root);
            so.ApplyModifiedProperties();
            EditorUtility.SetDirty(toast);

            return toast;
        }

        private static GameplayUI BuildGameplayUIRoot(
            Transform hudCanvas,
            GameplayHUD hud,
            ToastView toast,
            WinPopup winPopup,
            TrayFullPopup trayFullPopup,
            LosePopup losePopup)
        {
            RectTransform root = RecreateChild(hudCanvas, "GameplayUI");
            StretchFull(root);

            GameplayUI gameplayUI = EditorChildren.On<GameplayUI>(root.gameObject);
            SerializedObject so = new SerializedObject(gameplayUI);
            SetObject(so, "hud", hud);
            SetObject(so, "toast", toast);
            SetObject(so, "winPopup", winPopup);
            SetObject(so, "trayFullPopup", trayFullPopup);
            SetObject(so, "losePopup", losePopup);
            so.ApplyModifiedProperties();
            EditorUtility.SetDirty(gameplayUI);

            return gameplayUI;
        }

        private static Button ConfigureButton(GameObject buttonObject, Graphic targetGraphic)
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

        private static void AttachButtonPress(GameObject buttonObject)
        {
            ButtonPress press = EditorChildren.On<ButtonPress>(buttonObject);
            press.EditorCollect();
            EditorUtility.SetDirty(press);
        }

        private static void ApplySlicedImage(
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

        private static TextMeshProUGUI CreateText(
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

        private static RectTransform RecreateChild(Transform parent, string name)
        {
            Transform existing = parent.Find(name);
            if (existing != null)
            {
                Undo.DestroyObjectImmediate(existing.gameObject);
            }

            return EditorChildren.Rect(parent, name);
        }

        private static void StretchFull(RectTransform rect)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
            rect.localScale = Vector3.one;
        }

        private static void StretchWithPadding(RectTransform rect, float horizontalPadding, float verticalPadding)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.offsetMin = new Vector2(horizontalPadding, verticalPadding);
            rect.offsetMax = new Vector2(-horizontalPadding, -verticalPadding);
            rect.localScale = Vector3.one;
        }

        private static void CenterRect(RectTransform rect, Vector2 sizeDelta)
        {
            rect.anchorMin = new Vector2(0.5f, 0.5f);
            rect.anchorMax = new Vector2(0.5f, 0.5f);
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = Vector2.zero;
            rect.sizeDelta = sizeDelta;
            rect.localScale = Vector3.one;
        }

        private static Transform FindInScene(Scene scene, string objectName)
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

        private static Sprite LoadGameplaySprite(string fileName)
        {
            return LoadSpriteAtPath(SpriteFolder + fileName);
        }

        private static Sprite LoadSpriteAtPath(string assetPath)
        {
            Sprite sprite = AssetDatabase.LoadAssetAtPath<Sprite>(assetPath);
            if (sprite == null)
            {
                Debug.LogWarning($"[{LogTag}] Không tìm thấy sprite tại '{assetPath}'.");
            }

            return sprite;
        }

        private static void SetObject(SerializedObject so, string propertyName, UnityEngine.Object value)
        {
            SerializedProperty prop = so.FindProperty(propertyName);
            if (prop != null)
            {
                prop.objectReferenceValue = value;
            }
            else
            {
                Debug.LogWarning($"[{LogTag}] Không tìm thấy field '{propertyName}' trên {so.targetObject.GetType().Name}.");
            }
        }

        private static void SetBool(SerializedObject so, string propertyName, bool value)
        {
            SerializedProperty prop = so.FindProperty(propertyName);
            if (prop != null)
            {
                prop.boolValue = value;
            }
        }

        private static void SetFloat(SerializedObject so, string propertyName, float value)
        {
            SerializedProperty prop = so.FindProperty(propertyName);
            if (prop != null)
            {
                prop.floatValue = value;
            }
            else
            {
                Debug.LogWarning($"[{LogTag}] Không tìm thấy field '{propertyName}' trên {so.targetObject.GetType().Name}.");
            }
        }

        private static void SetObjectArray<T>(SerializedObject so, string propertyName, T[] values) where T : UnityEngine.Object
        {
            SerializedProperty prop = so.FindProperty(propertyName);
            if (prop == null)
            {
                Debug.LogWarning($"[{LogTag}] Không tìm thấy mảng '{propertyName}' trên {so.targetObject.GetType().Name}.");
                return;
            }

            int length = values != null ? values.Length : 0;
            prop.arraySize = length;
            for (int i = 0; i < length; i++)
            {
                prop.GetArrayElementAtIndex(i).objectReferenceValue = values[i];
            }
        }
    }
}
