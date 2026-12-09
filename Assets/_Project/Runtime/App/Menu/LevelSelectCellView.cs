using System;
using SnackyGo.Core.Foundation;
using SnackyGo.Features.Gameplay;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace SnackyGo.Game
{
    /// <summary>
    /// Một ô màn chơi trong lưới <see cref="LevelSelectPopup"/>: hiển thị số màn, 0–3 sao nhỏ,
    /// huy hiệu cơ chế giới thiệu (<see cref="MechanicInfo"/>), huy hiệu màn khó và trạng thái khóa.
    /// Được dùng theo mẫu template ẩn + pool (không GetComponent lúc chạy).
    /// </summary>
    public class LevelSelectCellView : MonoBehaviour
    {
        private static readonly Color DefaultMechanicBadgeColor = new Color32(0xFF, 0x47, 0x57, 0xFF);
        private const string NewMechanicLabel = "NEW";
        private static readonly Vector2 NewBadgeSize = new Vector2(82f, 34f);
        private static Sprite _newBadgePillSprite;

        [SerializeField] private Button button;
        [SerializeField] private Image backgroundImage;
        [SerializeField] private CanvasGroup contentGroup;
        [SerializeField] private TMP_Text numberText;

        [Header("Sao")]
        [SerializeField] private GameObject starsRow;
        [SerializeField] private Image[] starImages;
        [SerializeField] private Color starEarnedColor = new Color32(0xFF, 0xD2, 0x3F, 0xFF);
        [SerializeField] private Color starEmptyColor = new Color32(0x16, 0x30, 0x6E, 0xB8);

        [Header("Trạng thái ô")]
        [SerializeField] private Color unlockedBgColor = Color.white;
        [SerializeField] private Color currentBgColor = new Color32(0x88, 0xF2, 0xB0, 0xFF);
        [SerializeField] private Color lockedBgColor = new Color32(0x78, 0x8A, 0xA8, 0xFF);
        [SerializeField, Range(0.2f, 1f)] private float lockedContentAlpha = 0.48f;
        [SerializeField] private GameObject lockOverlay;

        [Header("Cơ chế & màn khó")]
        [SerializeField] private GameObject mechanicBadgeRoot;
        [SerializeField] private Image mechanicBadgeBg;
        [SerializeField] private Image mechanicIconImage;
        [SerializeField] private TMP_Text mechanicInitialText;
        [SerializeField] private GameObject hardBadgeRoot;
        [SerializeField] private Image hardIconImage;

        private Action<int> _onClicked;
        private int _levelIndex;
        private bool _unlocked;
        private bool _buttonBound;

        private void Awake()
        {
            EnsureProceduralSprites();
            BindButton();
        }

        private void OnDestroy()
        {
            UnbindButton();
        }

        /// <summary>Gắn dữ liệu hiển thị cho ô màn <paramref name="levelIndex"/> (0-based).</summary>
        public void Bind(
            int levelIndex,
            bool unlocked,
            bool isCurrent,
            int earnedStars,
            bool isHard,
            MechanicInfo introMechanic,
            Action<int> onClicked,
            bool hasNewMechanic = false)
        {
            EnsureProceduralSprites();
            BindButton();

            _levelIndex = levelIndex;
            _unlocked = unlocked;
            _onClicked = onClicked;

            if (numberText != null)
            {
                numberText.SetText((levelIndex + 1).ToString());
            }

            if (button != null)
            {
                button.interactable = unlocked;
            }

            if (contentGroup != null)
            {
                contentGroup.alpha = unlocked ? 1f : lockedContentAlpha;
            }

            if (backgroundImage != null)
            {
                backgroundImage.color = !unlocked
                    ? lockedBgColor
                    : (isCurrent ? currentBgColor : unlockedBgColor);
            }

            if (lockOverlay != null)
            {
                lockOverlay.SetActive(!unlocked);
            }

            ApplyStars(unlocked, earnedStars);
            ApplyMechanicBadge(introMechanic, hasNewMechanic || introMechanic != null);

            if (hardBadgeRoot != null)
            {
                hardBadgeRoot.SetActive(isHard);
            }
        }

        private void ApplyStars(bool unlocked, int earnedStars)
        {
            if (starsRow != null)
            {
                starsRow.SetActive(unlocked);
            }

            if (starImages == null)
            {
                return;
            }

            int clampedStars = Mathf.Clamp(earnedStars, 0, StarRules.MaxStars);
            for (int i = 0; i < starImages.Length; i++)
            {
                Image star = starImages[i];
                if (star == null)
                {
                    continue;
                }

                star.color = i < clampedStars ? starEarnedColor : starEmptyColor;
            }
        }

        private void ApplyMechanicBadge(MechanicInfo info, bool showNewBadge)
        {
            if (mechanicBadgeRoot != null)
            {
                mechanicBadgeRoot.SetActive(showNewBadge);
            }

            if (!showNewBadge)
            {
                return;
            }

            if (mechanicBadgeRoot != null && mechanicBadgeRoot.transform is RectTransform badgeRect
                && badgeRect.sizeDelta.x < NewBadgeSize.x - 1f)
            {
                badgeRect.sizeDelta = NewBadgeSize;
            }

            if (mechanicIconImage != null)
            {
                mechanicIconImage.gameObject.SetActive(false);
            }

            if (mechanicBadgeBg != null)
            {
                mechanicBadgeBg.sprite = GetNewBadgePillSprite();
                mechanicBadgeBg.type = Image.Type.Sliced;
                mechanicBadgeBg.preserveAspect = false;
                mechanicBadgeBg.color = DefaultMechanicBadgeColor;
            }

            if (mechanicInitialText != null)
            {
                mechanicInitialText.gameObject.SetActive(true);
                mechanicInitialText.enableAutoSizing = true;
                mechanicInitialText.fontSizeMin = 13f;
                mechanicInitialText.fontSizeMax = 21f;
                mechanicInitialText.fontStyle = FontStyles.Bold;
                mechanicInitialText.alignment = TextAlignmentOptions.Center;
                mechanicInitialText.margin = Vector4.zero;
                mechanicInitialText.color = Color.white;
                mechanicInitialText.SetText(NewMechanicLabel);
            }
        }

        private static Sprite GetNewBadgePillSprite()
        {
            if (_newBadgePillSprite != null)
            {
                return _newBadgePillSprite;
            }

            const int size = 32;
            const float radius = 14f;
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                name = "LevelSelect_NewPillTex",
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear,
                hideFlags = HideFlags.HideAndDontSave,
            };

            Color32[] pixels = new Color32[size * size];
            float half = (size - 1) * 0.5f;
            float inner = half - radius;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = Mathf.Max(0f, Mathf.Abs(x - half) - inner);
                    float dy = Mathf.Max(0f, Mathf.Abs(y - half) - inner);
                    float dist = Mathf.Sqrt((dx * dx) + (dy * dy));
                    float alpha = Mathf.Clamp01(radius + 0.75f - dist);
                    pixels[(y * size) + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(alpha * 255f));
                }
            }

            tex.SetPixels32(pixels);
            tex.Apply(false, true);
            _newBadgePillSprite = Sprite.Create(
                tex,
                new Rect(0f, 0f, size, size),
                new Vector2(0.5f, 0.5f),
                100f,
                0u,
                SpriteMeshType.FullRect,
                new Vector4(14f, 14f, 14f, 14f));
            _newBadgePillSprite.name = "LevelSelect_NewPillSprite";
            _newBadgePillSprite.hideFlags = HideFlags.HideAndDontSave;
            return _newBadgePillSprite;
        }

        private void EnsureProceduralSprites()
        {
            if (starImages != null)
            {
                Sprite starSprite = null;
                for (int i = 0; i < starImages.Length; i++)
                {
                    Image star = starImages[i];
                    if (star != null && star.sprite == null)
                    {
                        if (starSprite == null)
                        {
                            starSprite = ProceduralSprites.Star;
                        }

                        star.sprite = starSprite;
                    }
                }
            }

            if (hardIconImage != null && hardIconImage.sprite == null)
            {
                hardIconImage.sprite = ProceduralSprites.Skull;
            }
        }

        private void HandleClick()
        {
            if (!_unlocked)
            {
                return;
            }

            _onClicked?.Invoke(_levelIndex);
        }

        private void BindButton()
        {
            if (_buttonBound || button == null)
            {
                return;
            }

            button.onClick.AddListener(HandleClick);
            _buttonBound = true;
        }

        private void UnbindButton()
        {
            if (!_buttonBound || button == null)
            {
                return;
            }

            button.onClick.RemoveListener(HandleClick);
            _buttonBound = false;
        }

        private static string ExtractInitial(string title, string fallbackId)
        {
            string source = !string.IsNullOrWhiteSpace(title) ? title.Trim() : fallbackId;
            if (string.IsNullOrEmpty(source))
            {
                return "?";
            }

            return char.ToUpperInvariant(source[0]).ToString();
        }
    }
}
