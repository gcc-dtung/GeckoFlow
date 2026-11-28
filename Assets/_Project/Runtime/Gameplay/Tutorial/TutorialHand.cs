using System.Collections.Generic;
using DG.Tweening;
using GeckoGo.Core.Foundation;
using UnityEngine;
using UnityEngine.UI;

namespace GeckoGo.Features.Gameplay
{
    /// <summary>
    /// Bàn tay hướng dẫn trên UI (<c>Canvas_HUD</c>): đổi tọa độ thế giới sang tọa độ Canvas qua camera truyền từ <see cref="Init"/>,
    /// lặp lại động tác kéo theo đường đi (<see cref="PlayDrag"/>) hoặc nhấp nhô chỉ vào một điểm (<see cref="PlayPoint"/>).
    /// Tự tạm ẩn khi người chơi đang chạm kéo tắc kè để không che ngón tay.
    /// </summary>
    public class TutorialHand : MonoBehaviour
    {
        [SerializeField] private Image hand;
        [SerializeField] private RectTransform handRect;
        [SerializeField] private RectTransform parentRect;
        [SerializeField] private Canvas parentCanvas;

        [Header("Animation")]
        [Tooltip("Tốc độ trượt trên UI (pixel Canvas / giây) khi minh họa động tác kéo.")]
        [SerializeField] private float dragSpeed = 520f;
        [SerializeField] private float minSegmentDuration = 0.16f;
        [SerializeField] private float maxTotalDragDuration = 1.6f;
        [SerializeField] private float fadeDuration = 0.2f;
        [SerializeField] private float pressDuration = 0.14f;
        [SerializeField] private float pressScale = 0.85f;
        [SerializeField] private float holdAfterDrag = 0.14f;
        [SerializeField] private float loopDelay = 0.45f;
        [SerializeField] private float pointBobOffset = 28f;
        [SerializeField] private float pointBobDuration = 0.42f;

        private readonly List<Vector2> _waypoints = new List<Vector2>();

        private Camera _camera;
        private DragController _drag;
        private Sequence _loop;
        private Vector3 _baseScale = Vector3.one;
        private bool _isDragMode;

        /// <summary>GameBootstrap gọi trước Awake / OnEnable / Start (bản chỉ truyền camera).</summary>
        public void Init(Camera cam)
        {
            Init(cam, null);
        }

        /// <summary>GameBootstrap gọi trước Awake / OnEnable / Start: gắn camera và DragController để ẩn tay lúc đang kéo.</summary>
        public void Init(Camera cam, DragController drag)
        {
            _camera = cam;
            _drag = drag;
        }

        private void Awake()
        {
            if (handRect == null)
            {
                handRect = transform as RectTransform;
            }

            if (handRect != null)
            {
                _baseScale = handRect.localScale;
            }

            // Sprite vẽ bằng code dùng HideFlags.DontSave nên gán lúc Awake khi chưa có sprite art (ProjectConventions 10).
            if (hand != null)
            {
                hand.raycastTarget = false;
                if (hand.sprite == null)
                {
                    hand.sprite = ProceduralSprites.HandPointer;
                }
            }

            SetAlpha(0f);
        }

        private void OnDisable()
        {
            KillLoop();
        }

        private void OnDestroy()
        {
            KillLoop();
        }

        private void Update()
        {
            if (hand == null || !_isDragMode)
            {
                return;
            }

            hand.enabled = _drag == null || !_drag.IsDragging;
        }

        /// <summary>
        /// Lặp động tác nhấn – kéo theo danh sách điểm <paramref name="worldPath"/> bắt đầu từ <paramref name="worldFrom"/> – nhả – mờ.
        /// </summary>
        public void PlayDrag(Vector3 worldFrom, Vector3[] worldPath)
        {
            KillLoop();
            _isDragMode = true;

            if (handRect == null || !TryWorldToLocal(worldFrom, out Vector2 startLocal))
            {
                gameObject.SetActive(false);
                return;
            }

            _waypoints.Clear();
            if (worldPath != null)
            {
                for (int i = 0; i < worldPath.Length; i++)
                {
                    if (TryWorldToLocal(worldPath[i], out Vector2 pt))
                    {
                        if (_waypoints.Count == 0 && (pt - startLocal).sqrMagnitude < 1f)
                        {
                            continue;
                        }

                        _waypoints.Add(pt);
                    }
                }
            }

            if (_waypoints.Count == 0)
            {
                PlayPoint(worldFrom);
                return;
            }

            gameObject.SetActive(true);
            if (hand != null)
            {
                hand.enabled = true;
            }

            handRect.anchoredPosition = startLocal;
            handRect.localScale = _baseScale;
            SetAlpha(0f);

            float totalDist = 0f;
            Vector2 prev = startLocal;
            for (int i = 0; i < _waypoints.Count; i++)
            {
                totalDist += Vector2.Distance(prev, _waypoints[i]);
                prev = _waypoints[i];
            }

            float safeSpeed = dragSpeed > 1f ? dragSpeed : 500f;
            float desiredTotal = Mathf.Clamp(totalDist / safeSpeed, minSegmentDuration, maxTotalDragDuration);
            float scaleTime = totalDist > 1e-3f ? desiredTotal / totalDist : minSegmentDuration;

            Sequence seq = DOTween.Sequence();
            seq.AppendCallback(() =>
            {
                handRect.anchoredPosition = startLocal;
                handRect.localScale = _baseScale;
                SetAlpha(0f);
            });
            seq.Append(Fade(1f, fadeDuration));
            seq.Append(handRect.DOScale(_baseScale * pressScale, pressDuration).SetEase(Ease.OutQuad));

            prev = startLocal;
            Ease moveEase = _waypoints.Count == 1 ? Ease.InOutSine : Ease.Linear;
            for (int i = 0; i < _waypoints.Count; i++)
            {
                Vector2 next = _waypoints[i];
                float dist = Vector2.Distance(prev, next);
                float segDur = Mathf.Max(0.05f, dist * scaleTime);
                seq.Append(handRect.DOAnchorPos(next, segDur).SetEase(moveEase));
                prev = next;
            }

            seq.AppendInterval(holdAfterDrag);
            seq.Append(handRect.DOScale(_baseScale, pressDuration).SetEase(Ease.OutQuad));
            seq.Append(Fade(0f, fadeDuration));
            seq.AppendInterval(loopDelay);
            seq.SetLoops(-1);
            seq.SetUpdate(true);
            seq.SetLink(gameObject);
            seq.OnKill(() =>
            {
                if (_loop == seq)
                {
                    _loop = null;
                }
            });

            _loop = seq;
        }

        /// <summary>Lặp động tác nhấp nhô chỉ vào vị trí thế giới <paramref name="world"/>.</summary>
        public void PlayPoint(Vector3 world)
        {
            KillLoop();
            _isDragMode = false;

            if (handRect == null || !TryWorldToLocal(world, out Vector2 targetLocal))
            {
                gameObject.SetActive(false);
                return;
            }

            gameObject.SetActive(true);
            if (hand != null)
            {
                hand.enabled = true;
            }

            handRect.anchoredPosition = targetLocal;
            handRect.localScale = _baseScale;
            SetAlpha(0f);

            Vector2 downPos = targetLocal + new Vector2(0f, -pointBobOffset);

            Sequence seq = DOTween.Sequence();
            seq.Append(Fade(1f, fadeDuration));
            seq.Append(handRect.DOAnchorPos(downPos, pointBobDuration).SetEase(Ease.InOutSine));
            seq.Append(handRect.DOAnchorPos(targetLocal, pointBobDuration).SetEase(Ease.InOutSine));
            seq.SetLoops(-1);
            seq.SetUpdate(true);
            seq.SetLink(gameObject);
            seq.OnKill(() =>
            {
                if (_loop == seq)
                {
                    _loop = null;
                }
            });

            _loop = seq;
        }

        /// <summary>Dừng hoạt ảnh bàn tay và ẩn khỏi màn hình.</summary>
        public void Stop()
        {
            _isDragMode = false;
            KillLoop();
            SetAlpha(0f);
            gameObject.SetActive(false);
        }

        private bool TryWorldToLocal(Vector3 worldPos, out Vector2 localPos)
        {
            localPos = Vector2.zero;
            if (_camera == null || parentRect == null)
            {
                return false;
            }

            Vector3 screenPos = _camera.WorldToScreenPoint(worldPos);
            Camera uiCamera = parentCanvas != null && parentCanvas.renderMode != RenderMode.ScreenSpaceOverlay
                ? parentCanvas.worldCamera
                : null;

            return RectTransformUtility.ScreenPointToLocalPointInRectangle(parentRect, screenPos, uiCamera, out localPos);
        }

        private Tween Fade(float alpha, float duration)
        {
            if (hand != null)
            {
                return hand.DOFade(alpha, duration);
            }

            return DOVirtual.DelayedCall(duration, null);
        }

        private void SetAlpha(float alpha)
        {
            if (hand == null)
            {
                return;
            }

            Color c = hand.color;
            c.a = alpha;
            hand.color = c;
        }

        private void KillLoop()
        {
            _loop?.Kill();
            _loop = null;
        }

#if UNITY_EDITOR
        private void OnValidate()
        {
            if (hand == null)
            {
                hand = GetComponent<Image>();
            }

            if (handRect == null)
            {
                handRect = transform as RectTransform;
            }

            if (parentRect == null && transform.parent != null)
            {
                parentRect = transform.parent as RectTransform;
            }

            if (parentCanvas == null)
            {
                parentCanvas = GetComponentInParent<Canvas>(true);
            }
        }
#endif
    }
}
