using System;
using System.Collections.Generic;
using DG.Tweening;
using SnackyGo.Core.Foundation;
using UnityEngine;
using UnityEngine.UI;

namespace SnackyGo.Features.Gameplay
{
    /// <summary>
    /// Hiệu ứng chữ khen dạng ảnh nháy lên nhanh (pop) kèm 6 ngôi sao nhỏ,
    /// thay cho khung toast chữ đối với các lời khen combo và kết thúc tutorial.
    /// </summary>
    [RequireComponent(typeof(CanvasGroup))]
    public class PraisePopView : MonoBehaviour
    {
        private const float DefaultBadgeAspect = 64f / 308f;
        private const float TierScaleStep = 0.12f;

        private const float BadgeStartScale = 0.3f;
        private const float BadgeOvershootScale = 1.1f;
        private const float BadgePopUpDuration = 0.1f;
        private const float BadgeSettleDuration = 0.06f;
        private const float BadgeStartAngleZ = -6f;
        private const float BadgeRotateDuration = 0.16f;

        private const float SparkleAngleJitter = 20f;
        private const float SparkleMinRadius = 90f;
        private const float SparkleMaxRadius = 130f;
        private const float SparkleMoveDuration = 0.3f;
        private const float SparkleScaleInDuration = 0.08f;
        private const float SparkleScaleOutStart = 0.18f;
        private const float SparkleScaleOutDuration = 0.15f;
        private const float SparkleMinSize = 26f;
        private const float SparkleMaxSize = 38f;

        private const float ExitStartTime = 0.38f;
        private const float ExitDuration = 0.16f;
        private const float ExitFlyUpOffset = 24f;
        // Chữ nằm cao hơn miệng lỗ một đoạn để không che con tắc kè đang chui.
        private const float HoleMouthOffsetY = 60f;

        private static readonly Color SparkleGoldColor = new Color32(0xFF, 0xE0, 0x66, 0xFF);

        // Bậc khen theo bảng PawShika2D: càng cao lời khen càng mạnh và phóng to hơn.
        private static readonly string[][] PraiseTiers =
        {
            new[] { "Nice", "Like" },
            new[] { "Great", "Wow" },
            new[] { "Beauty", "Amazing" },
            new[] { "Perfect" }
        };

        [SerializeField] private RectTransform root;
        [SerializeField] private CanvasGroup group;
        [SerializeField] private Image badge;
        [SerializeField] private Image[] sparkles;
        [SerializeField] private Sprite[] badgeSprites;
        [SerializeField] private float badgeWidth = 340f;

        private readonly List<Sprite> _tierBuffer = new List<Sprite>(4);

        private Sequence _seq;
        private Vector2 _basePos;
        private Vector2 _playPos;
        private bool _baseYCaptured;

        /// <summary>
        /// Chuẩn hóa chuỗi lời khen: chỉ giữ các ký tự chữ cái và đưa về chữ thường
        /// (vd <c>"Perfect!"</c> → <c>"perfect"</c>, <c>"  Wow!! "</c> → <c>"wow"</c>, <c>null</c> → <c>""</c>).
        /// </summary>
        public static string NormalizeWord(string word)
        {
            if (string.IsNullOrEmpty(word))
            {
                return string.Empty;
            }

            char[] buffer = new char[word.Length];
            int count = 0;
            for (int i = 0; i < word.Length; i++)
            {
                char c = word[i];
                if (char.IsLetter(c))
                {
                    buffer[count++] = char.ToLowerInvariant(c);
                }
            }

            return count == 0 ? string.Empty : new string(buffer, 0, count);
        }

        /// <summary>Kẹp chỉ số bậc khen về phạm vi hợp lệ <c>0..3</c>.</summary>
        public static int ClampTier(int tier)
        {
            return Mathf.Clamp(tier, 0, PraiseTiers.Length - 1);
        }

        /// <summary>
        /// Tìm ảnh chữ khen khớp <paramref name="word"/> (bỏ dấu câu / khoảng trắng, không phân biệt hoa thường).
        /// Nếu khớp thì phát hiệu ứng pop với hệ số kích cỡ 1 và trả về <c>true</c>; không khớp thì trả về <c>false</c>.
        /// </summary>
        public bool TryShow(string word)
        {
            string normalized = NormalizeWord(word);
            if (string.IsNullOrEmpty(normalized))
            {
                return false;
            }

            Sprite sprite = FindSpriteByNormalizedName(normalized);
            if (sprite == null)
            {
                return false;
            }

            Play(sprite, 1f);
            return true;
        }

        /// <summary>
        /// Chọn ngẫu nhiên một ảnh chữ khen trong bậc <paramref name="tier"/> (kẹp <c>0..3</c>)
        /// và phát hiệu ứng pop phóng to theo bậc.
        /// </summary>
        public void ShowTier(int tier)
        {
            int clamped = ClampTier(tier);
            Sprite sprite = PickSpriteForTier(clamped);
            if (sprite == null)
            {
                return;
            }

            Play(sprite, 1f + (clamped * TierScaleStep));
        }

        /// <summary>
        /// Như <see cref="ShowTier"/> nhưng chữ hiện ngay trên điểm màn hình <paramref name="screenPos"/>
        /// (miệng lỗ tắc kè vừa chui vào), kẹp ngang để ảnh không tràn khỏi màn.
        /// </summary>
        public void ShowTierAt(int tier, Vector2 screenPos)
        {
            int clamped = ClampTier(tier);
            Sprite sprite = PickSpriteForTier(clamped);
            RectTransform parent = root != null ? root.parent as RectTransform : null;
            if (sprite == null || parent == null)
            {
                ShowTier(tier);
                return;
            }

            float sizeMul = 1f + (clamped * TierScaleStep);
            // Canvas_HUD là Screen Space Overlay nên camera = null.
            RectTransformUtility.ScreenPointToLocalPointInRectangle(parent, screenPos, null, out Vector2 local);
            Rect rect = parent.rect;
            Vector2 anchorRef = rect.min + Vector2.Scale(rect.size, root.anchorMin);
            Vector2 target = local + new Vector2(0f, HoleMouthOffsetY) - anchorRef;
            float halfWidth = badgeWidth * sizeMul * 0.5f;
            target.x = ClampCenter(target.x, rect.xMin - anchorRef.x, rect.xMax - anchorRef.x, halfWidth);
            Play(sprite, sizeMul, target);
        }

        /// <summary>Kẹp tâm <paramref name="x"/> để đoạn rộng <c>2 * halfWidth</c> nằm trong [min, max]; khoảng hẹp hơn thì lấy giữa.</summary>
        public static float ClampCenter(float x, float min, float max, float halfWidth)
        {
            float lo = min + halfWidth;
            float hi = max - halfWidth;
            return lo > hi ? (min + max) * 0.5f : Mathf.Clamp(x, lo, hi);
        }

        private void Awake()
        {
            EnsureBaseY();
            ConfigureGraphics();
            ResetVisuals();
        }

        private void OnDisable()
        {
            KillSequence();
            ResetVisuals();
        }

        private void OnDestroy()
        {
            KillSequence();
        }

        private void Play(Sprite sprite, float sizeMul)
        {
            EnsureBaseY();
            Play(sprite, sizeMul, _basePos);
        }

        private void Play(Sprite sprite, float sizeMul, Vector2 anchoredPos)
        {
            if (sprite == null || badge == null || group == null || root == null)
            {
                return;
            }

            if (!gameObject.activeSelf)
            {
                gameObject.SetActive(true);
            }

            EnsureBaseY();
            ConfigureGraphics();
            KillSequence();

            // Đưa về trạng thái khởi đầu của nhịp pop.
            group.alpha = 1f;
            group.interactable = false;
            group.blocksRaycasts = false;

            _playPos = anchoredPos;
            root.anchoredPosition = _playPos;
            root.localScale = Vector3.one;

            float width = badgeWidth * sizeMul;
            float aspect = sprite.rect.width > 0f ? sprite.rect.height / sprite.rect.width : DefaultBadgeAspect;
            float height = width * aspect;

            RectTransform badgeRect = badge.rectTransform;
            badge.sprite = sprite;
            badge.preserveAspect = true;
            badgeRect.sizeDelta = new Vector2(width, height);
            badgeRect.localScale = Vector3.one * BadgeStartScale;
            badgeRect.localRotation = Quaternion.Euler(0f, 0f, BadgeStartAngleZ);

            Sequence seq = DOTween.Sequence().SetUpdate(true).SetLink(gameObject);

            // Ảnh chữ bật to vượt rồi thu về 1, đồng thời xoay nhẹ về 0°.
            seq.Insert(0f, badgeRect.DOScale(BadgeOvershootScale, BadgePopUpDuration).SetEase(Ease.OutQuad));
            seq.Insert(BadgePopUpDuration, badgeRect.DOScale(1f, BadgeSettleDuration).SetEase(Ease.InOutQuad));
            seq.Insert(0f, badgeRect.DOLocalRotate(Vector3.zero, BadgeRotateDuration).SetEase(Ease.OutBack));

            // Các ngôi sao tỏa đều 360° kèm lệch ngẫu nhiên ±20°, bung ra rồi thu nhỏ biến mất.
            if (sparkles != null && sparkles.Length > 0)
            {
                float angleStep = 360f / sparkles.Length;
                for (int i = 0; i < sparkles.Length; i++)
                {
                    Image sparkle = sparkles[i];
                    if (sparkle == null)
                    {
                        continue;
                    }

                    RectTransform spRect = sparkle.rectTransform;
                    float size = UnityEngine.Random.Range(SparkleMinSize, SparkleMaxSize);
                    spRect.sizeDelta = new Vector2(size, size);
                    spRect.anchoredPosition = Vector2.zero;
                    spRect.localScale = Vector3.zero;
                    spRect.localRotation = Quaternion.identity;
                    sparkle.color = (i % 2 == 0) ? SparkleGoldColor : Color.white;

                    float angleDeg = (i * angleStep) + UnityEngine.Random.Range(-SparkleAngleJitter, SparkleAngleJitter);
                    float rad = angleDeg * Mathf.Deg2Rad;
                    float radius = UnityEngine.Random.Range(SparkleMinRadius, SparkleMaxRadius);
                    Vector2 targetPos = new Vector2(Mathf.Cos(rad), Mathf.Sin(rad)) * radius;

                    seq.Insert(0f, spRect.DOAnchorPos(targetPos, SparkleMoveDuration).SetEase(Ease.OutQuad));
                    seq.Insert(0f, spRect.DOScale(1f, SparkleScaleInDuration).SetEase(Ease.OutQuad));
                    seq.Insert(SparkleScaleOutStart, spRect.DOScale(0f, SparkleScaleOutDuration).SetEase(Ease.InQuad));
                }
            }

            // Đoạn tắt: cả khối nhích lên một chút và mờ nhanh về 0.
            seq.Insert(ExitStartTime, root.DOAnchorPosY(_playPos.y + ExitFlyUpOffset, ExitDuration).SetEase(Ease.InQuad));
            seq.Insert(ExitStartTime, group.DOFade(0f, ExitDuration).SetEase(Ease.InQuad));

            seq.OnKill(() =>
            {
                if (_seq == seq)
                {
                    _seq = null;
                    ResetVisuals();
                }
            });

            _seq = seq;
        }

        private Sprite FindSpriteByNormalizedName(string normalizedWord)
        {
            if (badgeSprites == null)
            {
                return null;
            }

            for (int i = 0; i < badgeSprites.Length; i++)
            {
                Sprite s = badgeSprites[i];
                if (s != null && string.Equals(s.name, normalizedWord, StringComparison.OrdinalIgnoreCase))
                {
                    return s;
                }
            }

            return null;
        }

        private Sprite PickSpriteForTier(int clampedTier)
        {
            if (badgeSprites == null || badgeSprites.Length == 0)
            {
                return null;
            }

            string[] tierNames = PraiseTiers[clampedTier];
            _tierBuffer.Clear();

            for (int i = 0; i < badgeSprites.Length; i++)
            {
                Sprite s = badgeSprites[i];
                if (s == null)
                {
                    continue;
                }

                for (int j = 0; j < tierNames.Length; j++)
                {
                    if (string.Equals(s.name, tierNames[j], StringComparison.OrdinalIgnoreCase))
                    {
                        _tierBuffer.Add(s);
                        break;
                    }
                }
            }

            if (_tierBuffer.Count > 0)
            {
                return _tierBuffer[UnityEngine.Random.Range(0, _tierBuffer.Count)];
            }

            for (int i = 0; i < badgeSprites.Length; i++)
            {
                if (badgeSprites[i] != null)
                {
                    return badgeSprites[i];
                }
            }

            return null;
        }

        private void EnsureBaseY()
        {
            if (_baseYCaptured || root == null)
            {
                return;
            }

            _basePos = root.anchoredPosition;
            _baseYCaptured = true;
        }

        private void ConfigureGraphics()
        {
            // Sprite vẽ bằng code dùng HideFlags.DontSave nên gán lúc Awake khi chưa có sprite art (ProjectConventions 10).
            if (sparkles != null)
            {
                for (int i = 0; i < sparkles.Length; i++)
                {
                    Image sparkle = sparkles[i];
                    if (sparkle == null)
                    {
                        continue;
                    }

                    sparkle.raycastTarget = false;
                    if (sparkle.sprite == null)
                    {
                        sparkle.sprite = ProceduralSprites.Star;
                    }
                }
            }

            if (group != null)
            {
                group.interactable = false;
                group.blocksRaycasts = false;
            }
        }

        private void ResetVisuals()
        {
            if (group != null)
            {
                group.alpha = 0f;
                group.interactable = false;
                group.blocksRaycasts = false;
            }

            if (root != null && _baseYCaptured)
            {
                root.anchoredPosition = _basePos;
            }

            if (badge != null)
            {
                RectTransform badgeRect = badge.rectTransform;
                badgeRect.localScale = Vector3.one;
                badgeRect.localRotation = Quaternion.identity;
            }

            if (sparkles != null)
            {
                for (int i = 0; i < sparkles.Length; i++)
                {
                    Image sparkle = sparkles[i];
                    if (sparkle == null)
                    {
                        continue;
                    }

                    RectTransform spRect = sparkle.rectTransform;
                    spRect.anchoredPosition = Vector2.zero;
                    spRect.localScale = Vector3.zero;
                }
            }
        }

        private void KillSequence()
        {
            if (_seq == null)
            {
                return;
            }

            Sequence current = _seq;
            current.Kill();
            if (_seq == current)
            {
                _seq = null;
            }
        }

#if UNITY_EDITOR
        private void OnValidate()
        {
            if (root == null)
            {
                root = transform as RectTransform;
            }

            if (group == null)
            {
                group = GetComponent<CanvasGroup>();
            }
        }
#endif
    }
}
