using System;
using System.Collections.Generic;
using DG.Tweening;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace SnackyGo.Features.Gameplay
{
    /// <summary>
    /// Giao diện bảng hướng dẫn tutorial trên <c>Canvas_HUD</c>:
    /// lớp nền tối có lỗ sáng (spotlight) chặn nút HUD, bong bóng chữ kèm hình đại diện,
    /// cùng các tham chiếu tùy chọn cho nút "Bỏ qua" / lớp bắt chạm (chịu được null).
    /// </summary>
    public class TutorialView : MonoBehaviour
    {
        private const int MaxHoles = 4;
        private const float FadeDuration = 0.22f;
        private const float BubblePopDuration = 0.28f;
        private const float BubbleStartScale = 0.9f;
        private const float DimFadeInDuration = 0.25f;
        private const float DimFadeOutDuration = 0.2f;

        private static readonly int HoleCountId = Shader.PropertyToID("_HoleCount");
        private static readonly int HolesId = Shader.PropertyToID("_Holes");

        [SerializeField] private CanvasGroup group;
        [SerializeField] private Image dim;
        [SerializeField] private float dimAlpha = 0.85f; // dự án dùng Linear: 0,85 nhìn ra khoảng 60 % tối như video
        [SerializeField] private Image avatar;
        [SerializeField] private RectTransform messageBox;
        [SerializeField] private TMP_Text messageText;
        [SerializeField] private Button skipButton;
        [SerializeField] private Button tapCatcher;
        [SerializeField] private TMP_Text tapHintText;

        private readonly Vector4[] _holeVectors = new Vector4[MaxHoles];

        private Material _dimMat;
        private Tween _fadeTween;
        private Tween _popTween;
        private Tween _dimTween;
        private bool _visible;
        private bool _dimShown;
        private bool _defaultDimRaycast = true;

        /// <summary>Nút "Bỏ qua" góc trên phải (tùy chọn, có thể null).</summary>
        public Button SkipButton => skipButton;

        /// <summary>Đúng nếu đã gắn nút phủ màn hình bắt chạm cho bước <c>info</c>.</summary>
        public bool HasTapCatcher => tapCatcher != null;

        /// <summary>Phát ra khi người chơi bấm nút "Bỏ qua".</summary>
        public event Action SkipClicked;

        /// <summary>Phát ra khi người chơi chạm màn hình lúc đang bật chế độ chờ chạm tiếp tục.</summary>
        public event Action TapClicked;

        private void Awake()
        {
            EnsureDimMaterial();
            if (dim != null)
            {
                _defaultDimRaycast = dim.raycastTarget;
                dim.gameObject.SetActive(false);
            }

            if (skipButton != null)
            {
                skipButton.onClick.AddListener(HandleSkipClicked);
            }

            if (tapCatcher != null)
            {
                tapCatcher.onClick.AddListener(HandleTapClicked);
                tapCatcher.gameObject.SetActive(false);
            }

            if (tapHintText != null)
            {
                tapHintText.gameObject.SetActive(false);
            }
        }

        private void OnDisable()
        {
            KillTweens();
            _visible = false;
            _dimShown = false;
        }

        private void OnDestroy()
        {
            KillTweens();
            if (_dimMat != null)
            {
                if (Application.isPlaying)
                {
                    Destroy(_dimMat);
                }
                else
                {
                    DestroyImmediate(_dimMat);
                }

                _dimMat = null;
            }

            if (skipButton != null)
            {
                skipButton.onClick.RemoveListener(HandleSkipClicked);
            }

            if (tapCatcher != null)
            {
                tapCatcher.onClick.RemoveListener(HandleTapClicked);
            }
        }

        /// <summary>Hiện bảng hướng dẫn với nội dung <paramref name="message"/>.</summary>
        public void Show(string message)
        {
            Show(message, showTapHint: false);
        }

        /// <summary>Hiện bảng hướng dẫn với nội dung <paramref name="message"/> và trạng thái chờ chạm tiếp tục.</summary>
        public void Show(string message, bool showTapHint)
        {
            bool wasVisible = _visible && gameObject.activeSelf;
            gameObject.SetActive(true);
            _visible = true;

            bool hasMessage = !string.IsNullOrEmpty(message);
            if (messageBox != null)
            {
                messageBox.gameObject.SetActive(hasMessage);
            }

            if (messageText != null)
            {
                messageText.text = hasMessage ? message : string.Empty;
            }

            SetTapToContinue(showTapHint);

            if (group != null && !wasVisible)
            {
                KillFadeTween();
                group.alpha = 0f;
                Tween fade = null;
                fade = group.DOFade(1f, FadeDuration)
                    .SetUpdate(true)
                    .SetLink(gameObject)
                    .OnKill(() =>
                    {
                        if (_fadeTween == fade)
                        {
                            _fadeTween = null;
                        }
                    });
                _fadeTween = fade;
            }

            if (hasMessage && messageBox != null)
            {
                KillPopTween();
                messageBox.localScale = Vector3.one * BubbleStartScale;
                Tween pop = null;
                pop = messageBox.DOScale(1f, BubblePopDuration)
                    .SetEase(Ease.OutBack)
                    .SetUpdate(true)
                    .SetLink(messageBox.gameObject)
                    .OnKill(() =>
                    {
                        if (_popTween == pop)
                        {
                            _popTween = null;
                        }
                    });
                _popTween = pop;
            }
        }

        /// <summary>
        /// Bật hoặc cập nhật lớp nền tối với tối đa 4 lỗ sáng (spotlight) theo tọa độ pixel màn hình.
        /// Nếu nền tối đang bật thì chỉ cập nhật lỗ mà không phát lại tween; an toàn gọi mỗi frame (không cấp phát).
        /// </summary>
        public void ShowDim(IReadOnlyList<Rect> screenRects)
        {
            if (dim == null)
            {
                return;
            }

            EnsureDimMaterial();

            bool needFadeIn = !dim.gameObject.activeSelf || !_dimShown;
            if (!dim.gameObject.activeSelf)
            {
                Color c = dim.color;
                c.a = 0f;
                dim.color = c;
                dim.gameObject.SetActive(true);
            }

            UpdateDimHoles(screenRects);

            if (needFadeIn)
            {
                KillDimTween();
                _dimShown = true;
                Tween dimTween = null;
                dimTween = dim.DOFade(dimAlpha, DimFadeInDuration)
                    .SetUpdate(true)
                    .SetLink(dim.gameObject)
                    .OnKill(() =>
                    {
                        if (_dimTween == dimTween)
                        {
                            _dimTween = null;
                        }
                    });
                _dimTween = dimTween;
            }
        }

        /// <summary>Tạm bật / tắt chặn raycast của lớp nền tối (tắt khi tutorial cần bấm vào nút HUD nằm dưới lớp tối).</summary>
        public void SetDimRaycast(bool blocksRaycasts)
        {
            if (dim != null)
            {
                dim.raycastTarget = blocksRaycasts;
            }
        }

        /// <summary>Làm mờ dần lớp nền tối về 0 trong 0,2 s rồi tắt object nền tối.</summary>
        public void HideDim()
        {
            _dimShown = false;
            KillDimTween();

            if (dim != null)
            {
                dim.raycastTarget = _defaultDimRaycast;
            }

            if (dim == null || !dim.gameObject.activeSelf)
            {
                return;
            }

            if (!gameObject.activeInHierarchy || dim.color.a <= 0.001f)
            {
                Color c = dim.color;
                c.a = 0f;
                dim.color = c;
                dim.gameObject.SetActive(false);
                return;
            }

            Tween dimTween = null;
            dimTween = dim.DOFade(0f, DimFadeOutDuration)
                .SetUpdate(true)
                .SetLink(dim.gameObject)
                .OnComplete(() =>
                {
                    if (dim != null)
                    {
                        dim.gameObject.SetActive(false);
                    }
                })
                .OnKill(() =>
                {
                    if (_dimTween == dimTween)
                    {
                        _dimTween = null;
                    }
                });
            _dimTween = dimTween;
        }

        /// <summary>Bật / tắt lớp bắt chạm toàn màn hình và dòng gợi ý "Chạm để tiếp tục" (nếu có).</summary>
        public void SetTapToContinue(bool active)
        {
            if (tapCatcher != null)
            {
                tapCatcher.gameObject.SetActive(active);
            }

            if (tapHintText != null)
            {
                tapHintText.gameObject.SetActive(active);
            }
        }

        /// <summary>Ẩn toàn bộ bảng hướng dẫn, tắt ngay lớp nền tối và dừng các tween đang chạy.</summary>
        public void Hide()
        {
            KillTweens();
            _visible = false;
            _dimShown = false;
            if (dim != null)
            {
                dim.raycastTarget = _defaultDimRaycast;
                dim.gameObject.SetActive(false);
            }

            SetTapToContinue(false);
            gameObject.SetActive(false);
        }

        private void EnsureDimMaterial()
        {
            if (_dimMat != null || dim == null || dim.material == null)
            {
                return;
            }

            _dimMat = new Material(dim.material);
            dim.material = _dimMat;
        }

        private void UpdateDimHoles(IReadOnlyList<Rect> screenRects)
        {
            if (_dimMat == null || dim == null)
            {
                return;
            }

            Canvas rootCanvas = dim.canvas != null ? dim.canvas.rootCanvas : null;
            RectTransform rootRect = rootCanvas != null ? rootCanvas.transform as RectTransform : null;

            int count = 0;
            if (screenRects != null && rootRect != null)
            {
                int limit = Mathf.Min(screenRects.Count, MaxHoles);
                for (int i = 0; i < limit; i++)
                {
                    Rect sr = screenRects[i];
                    Vector2 minCorner = new Vector2(sr.xMin, sr.yMin);
                    Vector2 maxCorner = new Vector2(sr.xMax, sr.yMax);

                    // Canvas_HUD là Screen Space Overlay nên camera = null.
                    if (RectTransformUtility.ScreenPointToLocalPointInRectangle(rootRect, minCorner, null, out Vector2 localMin)
                        && RectTransformUtility.ScreenPointToLocalPointInRectangle(rootRect, maxCorner, null, out Vector2 localMax))
                    {
                        float xMin = Mathf.Min(localMin.x, localMax.x);
                        float yMin = Mathf.Min(localMin.y, localMax.y);
                        float xMax = Mathf.Max(localMin.x, localMax.x);
                        float yMax = Mathf.Max(localMin.y, localMax.y);
                        _holeVectors[count] = new Vector4(xMin, yMin, xMax, yMax);
                        count++;
                    }
                }
            }

            for (int i = count; i < MaxHoles; i++)
            {
                _holeVectors[i] = Vector4.zero;
            }

            _dimMat.SetFloat(HoleCountId, count);
            _dimMat.SetVectorArray(HolesId, _holeVectors);
        }

        private void HandleSkipClicked()
        {
            SkipClicked?.Invoke();
        }

        private void HandleTapClicked()
        {
            TapClicked?.Invoke();
        }

        private void KillTweens()
        {
            KillFadeTween();
            KillPopTween();
            KillDimTween();
        }

        private void KillFadeTween()
        {
            _fadeTween?.Kill();
            _fadeTween = null;
        }

        private void KillPopTween()
        {
            _popTween?.Kill();
            _popTween = null;
        }

        private void KillDimTween()
        {
            _dimTween?.Kill();
            _dimTween = null;
        }

#if UNITY_EDITOR
        private void OnValidate()
        {
            if (group == null)
            {
                group = GetComponent<CanvasGroup>();
            }
        }
#endif
    }
}
