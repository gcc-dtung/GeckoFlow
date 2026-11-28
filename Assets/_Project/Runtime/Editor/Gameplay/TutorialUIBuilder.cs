using System;
using GeckoGo.Core.Foundation;
using GeckoGo.Shared;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace GeckoGo.Features.Gameplay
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

        private static readonly Color TapHintColor = new Color32(0xC7, 0xE2, 0xFF, 0xFF);

        private readonly struct TutorialSprites
        {
            public readonly Sprite FrameBlueDark;
            public readonly Sprite ButtonOrange;
            public readonly Sprite HandSprite;

            public TutorialSprites(Sprite frameBlueDark, Sprite buttonOrange, Sprite handSprite)
            {
                FrameBlueDark = frameBlueDark;
                ButtonOrange = buttonOrange;
                HandSprite = handSprite;
            }
        }

        [MenuItem("Tools/GeckoGo/Gameplay/Build Tutorial UI", priority = 104)]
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
            UIBuildKit.UiTextAssets textAssets = UIBuildKit.PrepareTextAssets("TutorialUI");

            Undo.IncrementCurrentGroup();
            int undoGroup = Undo.GetCurrentGroup();
            Undo.SetCurrentGroupName("Build Tutorial UI");

            TutorialView tutorialView = BuildTutorialView(hudCanvas, sprites, textAssets);
            TutorialHand tutorialHand = BuildTutorialHand(hudCanvas, sprites);

            RectTransform popupsRoot = UIBuildKit.EnsurePopupsRoot(popupCanvas);
            MechanicIntroPopup mechanicPopup = UIBuildKit.EnsurePopupPrefab<MechanicIntroPopup>(
                popupsRoot,
                "MechanicIntroPopup",
                LogTag);

            AttachGameplayIntroComponents(gameplay.gameObject, mechanicPopup, tutorialView, tutorialHand);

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
            Sprite handSprite = AssetDatabase.LoadAssetAtPath<Sprite>(UIBuildKit.GameplaySpriteFolder + "UI_Hand.png");
            return new TutorialSprites(
                frameBlueDark: UIBuildKit.LoadGameplaySprite("UI_FrameBlueDark.png", LogTag),
                buttonOrange: UIBuildKit.LoadGameplaySprite("UI_ButtonOrange.png", LogTag),
                handSprite: handSprite);
        }

        private static TutorialView BuildTutorialView(
            Transform hudCanvas,
            TutorialSprites sprites,
            UIBuildKit.UiTextAssets textAssets)
        {
            RectTransform root = UIBuildKit.RecreateChild(hudCanvas, "TutorialView");
            UIBuildKit.StretchFull(root);

            CanvasGroup group = EditorChildren.On<CanvasGroup>(root.gameObject);
            group.alpha = 1f;
            group.interactable = true;
            group.blocksRaycasts = true;

            // Lớp bắt chạm toàn màn hình (chỉ bật trong bước info có duration = 0), đặt dưới nút Bỏ qua.
            RectTransform tapRect = EditorChildren.Rect(root, "TapCatcher");
            UIBuildKit.StretchFull(tapRect);
            Image tapImg = EditorChildren.On<Image>(tapRect.gameObject);
            tapImg.sprite = null;
            tapImg.color = new Color(0f, 0f, 0f, 0f);
            tapImg.raycastTarget = true;
            Button tapButton = UIBuildKit.ConfigureButton(tapRect.gameObject, tapImg);
            tapButton.transition = Selectable.Transition.None;
            ButtonPress tapPress = EditorChildren.On<ButtonPress>(tapRect.gameObject);
            tapPress.enabled = false;
            tapRect.gameObject.SetActive(false);

            // SafeArea chứa bảng câu hướng dẫn và nút Bỏ qua.
            RectTransform safeRect = EditorChildren.Rect(root, "SafeArea");
            UIBuildKit.StretchFull(safeRect);
            SafeAreaZone safeArea = EditorChildren.On<SafeAreaZone>(safeRect.gameObject);
            SerializedObject safeSo = new SerializedObject(safeArea);
            UIBuildKit.SetBool(safeSo, "top", true);
            UIBuildKit.SetBool(safeSo, "bottom", true);
            UIBuildKit.SetBool(safeSo, "left", true);
            UIBuildKit.SetBool(safeSo, "right", true);
            safeSo.ApplyModifiedProperties();

            // Khung câu hướng dẫn đặt giữa vùng tranh / khay và bảng (raycastTarget = false để không chắn kéo thả).
            RectTransform messageBox = EditorChildren.Rect(safeRect, "MessageBox");
            messageBox.anchorMin = new Vector2(0.5f, 0.1f); // Dưới bảng (màn tutorial bảng nhỏ): không che khay / tranh.
            messageBox.anchorMax = new Vector2(0.5f, 0.1f);
            messageBox.pivot = new Vector2(0.5f, 0.5f);
            messageBox.anchoredPosition = Vector2.zero;
            messageBox.sizeDelta = new Vector2(920f, 168f);

            Image boxBg = EditorChildren.On<Image>(messageBox.gameObject);
            UIBuildKit.ApplySlicedImage(
                boxBg,
                sprites.FrameBlueDark,
                ppuMultiplier: 2.2f,
                UIBuildKit.FallbackPillColor,
                raycastTarget: false);

            TextMeshProUGUI messageText = UIBuildKit.CreateText(
                messageBox,
                "MessageText",
                "Kéo tắc kè vào lỗ cùng màu!",
                fontSize: 36f,
                Color.white,
                TextAlignmentOptions.Center,
                textAssets.Font,
                textAssets.BodyMaterial);
            messageText.enableWordWrapping = true;
            RectTransform msgRect = messageText.rectTransform;
            msgRect.anchorMin = Vector2.zero;
            msgRect.anchorMax = Vector2.one;
            msgRect.pivot = new Vector2(0.5f, 0.5f);
            msgRect.offsetMin = new Vector2(32f, 34f);
            msgRect.offsetMax = new Vector2(-32f, -14f);

            TextMeshProUGUI tapHintText = UIBuildKit.CreateText(
                messageBox,
                "TapHintText",
                "Chạm màn hình để tiếp tục",
                fontSize: 24f,
                TapHintColor,
                TextAlignmentOptions.Center,
                textAssets.Font,
                textAssets.BodyMaterial);
            RectTransform hintRect = tapHintText.rectTransform;
            hintRect.anchorMin = new Vector2(0f, 0f);
            hintRect.anchorMax = new Vector2(1f, 0f);
            hintRect.pivot = new Vector2(0.5f, 0f);
            hintRect.anchoredPosition = new Vector2(0f, 8f);
            hintRect.sizeDelta = new Vector2(-40f, 34f);
            tapHintText.gameObject.SetActive(false);

            // Nút "Bỏ qua" ở góc trên bên phải (ngay dưới thanh HUD 124 px để không đè lên ProgressPill).
            Button skipButton = UIBuildKit.CreateSlicedButton(
                safeRect,
                "SkipButton",
                "Bỏ qua",
                sprites.ButtonOrange,
                ppuMultiplier: 2.2f,
                fontSize: 32f,
                textAssets,
                out _);
            RectTransform skipRect = (RectTransform)skipButton.transform;
            skipRect.anchorMin = new Vector2(1f, 1f);
            skipRect.anchorMax = new Vector2(1f, 1f);
            skipRect.pivot = new Vector2(1f, 1f);
            skipRect.anchoredPosition = new Vector2(-24f, -138f);
            skipRect.sizeDelta = new Vector2(216f, 78f);

            TutorialView view = EditorChildren.On<TutorialView>(root.gameObject);
            SerializedObject so = new SerializedObject(view);
            UIBuildKit.SetObject(so, "group", group, LogTag);
            UIBuildKit.SetObject(so, "messageBox", messageBox, LogTag);
            UIBuildKit.SetObject(so, "messageText", messageText, LogTag);
            UIBuildKit.SetObject(so, "skipButton", skipButton, LogTag);
            UIBuildKit.SetObject(so, "tapCatcher", tapButton, LogTag);
            UIBuildKit.SetObject(so, "tapHintText", tapHintText, LogTag);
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
            TutorialHand tutorialHand)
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
