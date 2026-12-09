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
    /// Công cụ Editor dựng hệ thống Tutorial và popup giới thiệu cơ chế trên scene <c>Main</c>:
    /// <c>TutorialView</c> và <c>TutorialHand</c> dưới <c>Canvas_HUD</c>, <c>MechanicIntroPopup</c> dưới <c>Canvas_Popup/Popups</c>,
    /// cùng <see cref="LevelIntroSequencer"/>, <see cref="MechanicIntro"/> và <see cref="LevelTutorial"/> trên object chứa <see cref="GameplayController"/>.
    /// Khi lưu scene, <c>GameBootstrapCollector</c> và <c>UIAutoSetup</c> tự động thu tham chiếu.
    /// </summary>
    public static class TutorialUIBuilder
    {
        private const string LogTag = "TutorialUIBuilder";
        private const string HudCanvasName = "Canvas_HUD";
        private const string PopupCanvasName = "Canvas_Popup";
        private const string DimMaterialPath = "Assets/_Project/Source/Effect/Materials/M_TutorialDim.mat";
        private const string DimShaderName = "SnackyGo/UI/TutorialDim";

        private static readonly Color BubbleTextColor = new Color32(0x2B, 0x3A, 0x8C, 0xFF);

        private readonly struct TutorialSprites
        {
            public readonly Sprite BubblePill;
            public readonly Sprite AvatarRing;
            public readonly Sprite TutorialAvatar;
            public readonly Sprite HandSprite;

            public TutorialSprites(Sprite bubblePill, Sprite avatarRing, Sprite tutorialAvatar, Sprite handSprite)
            {
                BubblePill = bubblePill;
                AvatarRing = avatarRing;
                TutorialAvatar = tutorialAvatar;
                HandSprite = handSprite;
            }
        }

        [MenuItem("Tools/SnackyGo/Gameplay/Build Tutorial UI", priority = 104)]
        public static void BuildTutorialUI()
        {
            Scene activeScene = SceneManager.GetActiveScene();
            if (!activeScene.IsValid() || !activeScene.isLoaded
                || !string.Equals(activeScene.name, UIBuildKit.RequiredSceneName, StringComparison.Ordinal))
            {
                Debug.LogError(
                    $"[{LogTag}] Hãy mở scene '{UIBuildKit.RequiredSceneName}' trước khi chạy Build Tutorial UI (đang mở: '{activeScene.name}').");
                return;
            }

            Transform hudCanvas = UIBuildKit.FindInScene(activeScene, HudCanvasName);
            if (hudCanvas == null)
            {
                Debug.LogError($"[{LogTag}] Không tìm thấy '{HudCanvasName}' trong scene '{activeScene.name}'.");
                return;
            }

            Transform popupCanvas = UIBuildKit.FindInScene(activeScene, PopupCanvasName);
            if (popupCanvas == null)
            {
                Debug.LogError($"[{LogTag}] Không tìm thấy '{PopupCanvasName}' trong scene '{activeScene.name}'.");
                return;
            }

            GameplayController gameplay = FindComponentInScene<GameplayController>(activeScene);
            if (gameplay == null)
            {
                Debug.LogError($"[{LogTag}] Không tìm thấy component GameplayController trong scene '{activeScene.name}'.");
                return;
            }

            TutorialSprites sprites = LoadSprites();
            Material dimMaterial = EnsureDimMaterial();
            UIBuildKit.UiTextAssets textAssets = UIBuildKit.PrepareTextAssets("TutorialUI");
            ToastView toastView = hudCanvas.GetComponentInChildren<ToastView>(true);

            Undo.IncrementCurrentGroup();
            int undoGroup = Undo.GetCurrentGroup();
            Undo.SetCurrentGroupName("Build Tutorial UI");

            TutorialView tutorialView = BuildTutorialView(hudCanvas, sprites, dimMaterial, textAssets);
            TutorialHand tutorialHand = BuildTutorialHand(hudCanvas, sprites);

            // Đảm bảo TutorialView rồi TutorialHand là 2 con cuối của Canvas_HUD để bàn tay nằm trên nền tối.
            tutorialView.transform.SetAsLastSibling();
            tutorialHand.transform.SetAsLastSibling();

            RectTransform popupsRoot = UIBuildKit.EnsurePopupsRoot(popupCanvas);
            MechanicIntroPopup mechanicPopup = UIBuildKit.EnsurePopupPrefab<MechanicIntroPopup>(
                popupsRoot,
                "MechanicIntroPopup",
                LogTag);

            AttachGameplayIntroComponents(gameplay.gameObject, mechanicPopup, tutorialView, tutorialHand, toastView);

            UIAutoSetup.SetupIn(activeScene);

            Undo.CollapseUndoOperations(undoGroup);
            EditorSceneManager.MarkSceneDirty(activeScene);
            EditorSceneManager.SaveScene(activeScene);
            Selection.activeGameObject = gameplay.gameObject;

            Debug.Log(
                $"[{LogTag}] Đã dựng xong TutorialView, TutorialHand dưới Canvas_HUD, nối MechanicIntroPopup (prefab) dưới Canvas_Popup/Popups "
                + $"và gắn LevelIntroSequencer + MechanicIntro + LevelTutorial lên '{gameplay.name}'.");
        }

        private static TutorialSprites LoadSprites()
        {
            Sprite tutorialAvatar = AssetDatabase.LoadAssetAtPath<Sprite>(
                UIBuildKit.GameplaySpriteFolder + "UI_TutorialAvatar.png");
            Sprite handSprite = AssetDatabase.LoadAssetAtPath<Sprite>(
                UIBuildKit.GameplaySpriteFolder + "UI_Hand.png");

            return new TutorialSprites(
                bubblePill: UIBuildKit.LoadGameplaySprite("UI_BubblePill.png", LogTag),
                avatarRing: UIBuildKit.LoadGameplaySprite("UI_AvatarRing.png", LogTag),
                tutorialAvatar: tutorialAvatar,
                handSprite: handSprite);
        }

        private static Material EnsureDimMaterial()
        {
            Shader shader = Shader.Find(DimShaderName);
            if (shader == null)
            {
                Debug.LogWarning($"[{LogTag}] Không tìm thấy shader '{DimShaderName}'.");
            }

            Material mat = AssetDatabase.LoadAssetAtPath<Material>(DimMaterialPath);
            if (mat == null)
            {
                mat = new Material(shader != null ? shader : Shader.Find("UI/Default"))
                {
                    name = "M_TutorialDim"
                };
                AssetDatabase.CreateAsset(mat, DimMaterialPath);
                AssetDatabase.SaveAssets();
            }
            else if (shader != null && mat.shader != shader)
            {
                mat.shader = shader;
                EditorUtility.SetDirty(mat);
            }

            return mat;
        }

        private static TutorialView BuildTutorialView(
            Transform hudCanvas,
            TutorialSprites sprites,
            Material dimMaterial,
            UIBuildKit.UiTextAssets textAssets)
        {
            RectTransform root = UIBuildKit.RecreateChild(hudCanvas, "TutorialView");
            UIBuildKit.StretchFull(root);

            CanvasGroup group = EditorChildren.On<CanvasGroup>(root.gameObject);
            group.alpha = 1f;
            group.interactable = true;
            group.blocksRaycasts = true;

            // Nền tối spotlight phủ toàn màn (ngoài SafeArea), là con đầu tiên và chặn chạm nút HUD / booster.
            RectTransform dimRect = EditorChildren.Rect(root, "Dim");
            UIBuildKit.StretchFull(dimRect);
            Image dimImage = EditorChildren.On<Image>(dimRect.gameObject);
            dimImage.sprite = null;
            dimImage.color = new Color(0f, 0f, 0f, 0f);
            dimImage.material = dimMaterial;
            dimImage.raycastTarget = true;
            dimRect.SetAsFirstSibling();

            // SafeArea chứa bong bóng hướng dẫn ở đáy bảng.
            RectTransform safeRect = EditorChildren.Rect(root, "SafeArea");
            UIBuildKit.StretchFull(safeRect);
            SafeAreaZone safeArea = EditorChildren.On<SafeAreaZone>(safeRect.gameObject);
            SerializedObject safeSo = new SerializedObject(safeArea);
            UIBuildKit.SetBool(safeSo, "top", true);
            UIBuildKit.SetBool(safeSo, "bottom", true);
            UIBuildKit.SetBool(safeSo, "left", true);
            UIBuildKit.SetBool(safeSo, "right", true);
            safeSo.ApplyModifiedProperties();

            // Bong bóng chữ có hình đại diện tròn bên trái (raycastTarget = false để không chắn kéo thả).
            RectTransform messageBox = EditorChildren.Rect(safeRect, "MessageBox");
            // Chữ hướng dẫn đặt trên cao (góp ý: đọc trước, không che bảng / tay chỉ).
            messageBox.anchorMin = new Vector2(0.5f, 0.875f);
            messageBox.anchorMax = new Vector2(0.5f, 0.875f);
            messageBox.pivot = new Vector2(0.5f, 0.5f);
            messageBox.anchoredPosition = Vector2.zero;
            messageBox.sizeDelta = new Vector2(600f, 84f);

            Image boxBg = EditorChildren.On<Image>(messageBox.gameObject);
            UIBuildKit.ApplySlicedImage(
                boxBg,
                sprites.BubblePill,
                ppuMultiplier: 1f,
                UIBuildKit.FallbackPillColor,
                raycastTarget: false);

            RectTransform avatarRect = EditorChildren.Rect(messageBox, "Avatar");
            avatarRect.anchorMin = new Vector2(0f, 0.5f);
            avatarRect.anchorMax = new Vector2(0f, 0.5f);
            avatarRect.pivot = new Vector2(0.5f, 0.5f);
            avatarRect.anchoredPosition = new Vector2(-20f, 0f);
            avatarRect.sizeDelta = new Vector2(112f, 112f);
            avatarRect.localScale = Vector3.one;

            Image avatarImage = EditorChildren.On<Image>(avatarRect.gameObject);
            avatarImage.sprite = sprites.AvatarRing;
            avatarImage.type = Image.Type.Simple;
            avatarImage.preserveAspect = true;
            avatarImage.color = Color.white;
            avatarImage.raycastTarget = false;

            RectTransform faceRect = EditorChildren.Rect(avatarRect, "Face");
            faceRect.anchorMin = new Vector2(0.5f, 0.5f);
            faceRect.anchorMax = new Vector2(0.5f, 0.5f);
            faceRect.pivot = new Vector2(0.5f, 0.5f);
            faceRect.anchoredPosition = Vector2.zero;
            faceRect.sizeDelta = new Vector2(84f, 84f);
            faceRect.localScale = Vector3.one;

            Image faceImage = EditorChildren.On<Image>(faceRect.gameObject);
            faceImage.sprite = sprites.TutorialAvatar;
            faceImage.type = Image.Type.Simple;
            faceImage.preserveAspect = true;
            faceImage.color = Color.white;
            faceImage.raycastTarget = false;
            faceRect.gameObject.SetActive(sprites.TutorialAvatar != null);

            // Chữ xanh đậm không viền, căn trái giữa, chừa chỗ cho avatar bên trái.
            Material plainMaterial = textAssets.Font != null ? textAssets.Font.material : null;
            TextMeshProUGUI messageText = UIBuildKit.CreateText(
                messageBox,
                "MessageText",
                "Kéo tắc kè vào lỗ cùng màu",
                fontSize: 30f,
                BubbleTextColor,
                TextAlignmentOptions.MidlineLeft,
                textAssets.Font,
                plainMaterial);
            messageText.enableAutoSizing = true;
            messageText.fontSizeMin = 22f;
            messageText.fontSizeMax = 30f;
            messageText.enableWordWrapping = true;

            RectTransform msgRect = messageText.rectTransform;
            msgRect.anchorMin = Vector2.zero;
            msgRect.anchorMax = Vector2.one;
            msgRect.pivot = new Vector2(0.5f, 0.5f);
            msgRect.offsetMin = new Vector2(100f, 8f);
            msgRect.offsetMax = new Vector2(-24f, -8f);

            TutorialView view = EditorChildren.On<TutorialView>(root.gameObject);
            SerializedObject so = new SerializedObject(view);
            UIBuildKit.SetObject(so, "group", group, LogTag);
            UIBuildKit.SetObject(so, "dim", dimImage, LogTag);
            UIBuildKit.SetObject(so, "avatar", avatarImage, LogTag);
            UIBuildKit.SetObject(so, "messageBox", messageBox, LogTag);
            UIBuildKit.SetObject(so, "messageText", messageText, LogTag);
            UIBuildKit.SetObject(so, "skipButton", null, LogTag);
            UIBuildKit.SetObject(so, "tapCatcher", null, LogTag);
            UIBuildKit.SetObject(so, "tapHintText", null, LogTag);
            so.ApplyModifiedProperties();
            EditorUtility.SetDirty(view);

            root.gameObject.SetActive(false);
            return view;
        }

        private static TutorialHand BuildTutorialHand(Transform hudCanvas, TutorialSprites sprites)
        {
            RectTransform root = UIBuildKit.RecreateChild(hudCanvas, "TutorialHand");
            root.anchorMin = new Vector2(0.5f, 0.5f);
            root.anchorMax = new Vector2(0.5f, 0.5f);
            // Pivot khớp đầu ngón trỏ của ProceduralSprites.HandPointer (0.34, 0.87).
            root.pivot = new Vector2(0.34f, 0.87f);
            root.anchoredPosition = Vector2.zero;
            root.sizeDelta = new Vector2(150f, 150f);
            root.localScale = Vector3.one;

            Image handImage = EditorChildren.On<Image>(root.gameObject);
            handImage.sprite = sprites.HandSprite; // Nếu null, TutorialHand.Awake tự gắn ProceduralSprites.HandPointer.
            handImage.type = Image.Type.Simple;
            handImage.preserveAspect = true;
            handImage.color = Color.white;
            handImage.raycastTarget = false;

            Canvas parentCanvas = hudCanvas.GetComponent<Canvas>();
            RectTransform parentRect = hudCanvas as RectTransform;

            TutorialHand hand = EditorChildren.On<TutorialHand>(root.gameObject);
            SerializedObject so = new SerializedObject(hand);
            UIBuildKit.SetObject(so, "hand", handImage, LogTag);
            UIBuildKit.SetObject(so, "handRect", root, LogTag);
            UIBuildKit.SetObject(so, "parentRect", parentRect, LogTag);
            UIBuildKit.SetObject(so, "parentCanvas", parentCanvas, LogTag);
            so.ApplyModifiedProperties();
            EditorUtility.SetDirty(hand);

            root.gameObject.SetActive(false);
            return hand;
        }

        private static void AttachGameplayIntroComponents(
            GameObject gameplayObject,
            MechanicIntroPopup mechanicPopup,
            TutorialView tutorialView,
            TutorialHand tutorialHand,
            ToastView toastView)
        {
            LevelIntroSequencer sequencer = EditorChildren.On<LevelIntroSequencer>(gameplayObject);
            EditorUtility.SetDirty(sequencer);

            MechanicIntro mechanicIntro = EditorChildren.On<MechanicIntro>(gameplayObject);
            SerializedObject mechSo = new SerializedObject(mechanicIntro);
            UIBuildKit.SetObject(mechSo, "popup", mechanicPopup, LogTag);
            mechSo.ApplyModifiedProperties();
            EditorUtility.SetDirty(mechanicIntro);

            LevelTutorial levelTutorial = EditorChildren.On<LevelTutorial>(gameplayObject);
            SerializedObject tutSo = new SerializedObject(levelTutorial);
            UIBuildKit.SetObject(tutSo, "view", tutorialView, LogTag);
            UIBuildKit.SetObject(tutSo, "hand", tutorialHand, LogTag);
            UIBuildKit.SetObject(tutSo, "toast", toastView, LogTag);
            tutSo.ApplyModifiedProperties();
            EditorUtility.SetDirty(levelTutorial);
        }

        private static T FindComponentInScene<T>(Scene scene) where T : Component
        {
            GameObject[] roots = scene.GetRootGameObjects();
            for (int i = 0; i < roots.Length; i++)
            {
                T found = roots[i].GetComponentInChildren<T>(true);
                if (found != null)
                {
                    return found;
                }
            }

            return null;
        }
    }
}
