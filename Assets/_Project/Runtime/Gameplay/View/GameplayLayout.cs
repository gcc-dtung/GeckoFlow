using System;
using DG.Tweening;
using UnityEngine;

namespace SnackyGo.Features.Gameplay
{
    /// <summary>
    /// Quản lý bố cục màn chơi và camera orthographic (mặc định 90° nhìn thẳng từ trên xuống, hỗ trợ chỉnh góc nghiêng).
    /// Tự động tính lại khi kích thước màn hình hoặc vùng an toàn (<see cref="Screen.safeArea"/>) thay đổi.
    /// </summary>
    public class GameplayLayout : MonoBehaviour
    {
        private const float CameraHeight = 30f;
        private const float CameraNearClip = 0.1f;
        private const float CameraFarClip = 100f;

        [SerializeField] private Camera gameplayCamera;
        [SerializeField, Range(30f, 90f)] private float cameraPitch = 90f;
        [Tooltip("Mức bù hàng tranh bẹp dưới camera nghiêng: 0 = không giãn, 1 = tranh vuông đúng trên màn hình (giãn 1/sin góc nghiêng).")]
        [SerializeField, Range(0f, 1f)] private float pictureSquareness = 0.75f;
        [Tooltip("Chiều cao vùng tranh cố định = tỉ lệ này × chiều cao dùng được của màn hình (khung ≈ 35 % như ảnh mẫu); tranh co giãn bên trong.")]
        [SerializeField, Range(0.15f, 0.6f)] private float pictureScreenShare = 0.32f;

        private LayoutMath.LayoutResult _current;
        private int _lastScreenWidth;
        private int _lastScreenHeight;
        private Rect _lastSafeArea;
        private bool _hasCalculated;
        private Tween _swoopTween;
        /// <summary>Kết quả bố cục hiện tại trên mặt phẳng thế giới XZ.</summary>
        public LayoutMath.LayoutResult Current => _current;

        /// <summary>Camera gameplay đang được điều khiển.</summary>
        public Camera GameplayCamera => gameplayCamera;

        /// <summary>Góc nghiêng hiện tại của camera gameplay (độ, 90° = nhìn thẳng từ trên xuống).</summary>
        public float CameraPitch => cameraPitch;

        /// <summary>Hệ số giãn khoảng cách hàng tranh theo Z: Lerp(1, 1/sin góc nghiêng, pictureSquareness).</summary>
        public float PictureRowStretch
        {
            get
            {
                float sin = Mathf.Sin(cameraPitch * Mathf.Deg2Rad);
                return sin > 0.01f ? Mathf.Lerp(1f, 1f / sin, pictureSquareness) : 1f;
            }
        }

        /// <summary>Phát ra sau mỗi lần <see cref="Recalculate"/> cập nhật bố cục và camera.</summary>
        public event Action Changed;

        /// <summary>
        /// Gán camera gameplay từ ngoài (ví dụ từ GameBootstrap) và tính lại bố cục ngay.
        /// </summary>
        public void Init(Camera targetCamera)
        {
            if (targetCamera != null)
            {
                gameplayCamera = targetCamera;
            }

            Recalculate();
        }

        /// <summary>
        /// Đọc kích thước màn hình và safe area hiện tại, tính lại bố cục, cập nhật thông số camera
        /// và phát sự kiện <see cref="Changed"/>.
        /// </summary>
        public void Recalculate()
        {
            int screenWidth = Screen.width;
            int screenHeight = Screen.height;
            Rect safeArea = Screen.safeArea;

            _lastScreenWidth = screenWidth;
            _lastScreenHeight = screenHeight;
            _lastSafeArea = safeArea;
            _hasCalculated = true;

            float aspect;
            float safeTopFraction;
            float safeBottomFraction;

            if (screenWidth > 0 && screenHeight > 0)
            {
                aspect = (float)screenWidth / screenHeight;

                if (safeArea.width > 0f && safeArea.height > 0f)
                {
                    safeBottomFraction = Mathf.Clamp01(safeArea.yMin / screenHeight);
                    safeTopFraction = Mathf.Clamp01((screenHeight - safeArea.yMax) / screenHeight);
                }
                else
                {
                    safeTopFraction = 0f;
                    safeBottomFraction = 0f;
                }
            }
            else
            {
                aspect = LayoutMath.DesignWidth / LayoutMath.DesignHeight;
                safeTopFraction = 0f;
                safeBottomFraction = 0f;
            }

            // Camera nghiêng: LayoutMath tự đổi px màn hình sang Z mặt bàn (chia sinPitch) nên các vùng phủ kín màn.
            float sinPitch = Mathf.Sin(cameraPitch * Mathf.Deg2Rad);
            // Khung tranh không đổi theo cỡ tranh hay bảng của màn, tranh tự co giãn bên trong (PictureGeometry.Fit).
            _current = LayoutMath.Compute(aspect, safeTopFraction, safeBottomFraction, 0, 0, 0, 0,
                sinPitch, PictureRowStretch, pictureScreenShare);
            KillCameraSwoop();
            ApplyCamera(_current.OrthoSize, cameraPitch);
            Changed?.Invoke();
        }

        private void Awake()
        {
            Recalculate();
        }

        private void LateUpdate()
        {
            int screenWidth = Screen.width;
            int screenHeight = Screen.height;
            Rect safeArea = Screen.safeArea;

            if (!_hasCalculated
                || screenWidth != _lastScreenWidth
                || screenHeight != _lastScreenHeight
                || safeArea != _lastSafeArea)
            {
                Recalculate();
            }
        }

        /// <summary>
        /// Camera lướt vào màn: bắt đầu nhìn dốc hơn <paramref name="pitchOffset"/> độ và gần hơn (ortho × <paramref name="zoomIn"/>),
        /// rồi hạ dần về góc + cỡ thật trong <paramref name="duration"/> giây. Chỉ xoay quanh tâm cảnh, không tính lại bố cục.
        /// Nhìn dốc hơn + gần hơn thì phần mặt bàn thấy được nhỏ hơn khung cuối nên không lộ mép nền.
        /// </summary>
        public void PlayCameraSwoop(float duration, float pitchOffset, float zoomIn)
        {
            KillCameraSwoop();
            if (gameplayCamera == null || duration <= 0f)
            {
                return;
            }

            float endOrtho = _current.OrthoSize;
            float startPitch = Mathf.Min(89f, cameraPitch + pitchOffset);
            Tween tween = null;
            tween = DOTween.To(() => 0f, t => ApplyCamera(Mathf.LerpUnclamped(endOrtho * zoomIn, endOrtho, t), Mathf.LerpUnclamped(startPitch, cameraPitch, t)), 1f, duration)
                .SetEase(Ease.OutCubic)
                .SetLink(gameObject)
                .OnKill(() =>
                {
                    if (_swoopTween == tween)
                    {
                        _swoopTween = null;
                        ApplyCamera(endOrtho, cameraPitch);
                    }
                });
            _swoopTween = tween;
            ApplyCamera(endOrtho * zoomIn, startPitch);
        }

        /// <summary>Dừng camera lướt (nếu đang chạy) và đặt camera về góc + cỡ thật.</summary>
        public void KillCameraSwoop()
        {
            _swoopTween?.Kill();
        }

        private void OnDisable()
        {
            KillCameraSwoop();
        }

        private void ApplyCamera(float orthoSize, float pitch)
        {
            if (gameplayCamera == null)
            {
                return;
            }

            gameplayCamera.orthographic = true;
            gameplayCamera.orthographicSize = orthoSize;
            gameplayCamera.nearClipPlane = CameraNearClip;
            gameplayCamera.farClipPlane = CameraFarClip;

            Transform camTransform = gameplayCamera.transform;
            camTransform.rotation = Quaternion.Euler(pitch, 0f, 0f);
            // Đầu rắn luôn hướng theo góc camera thật (không đổi theo góc lướt lúc vào màn).
            GeckoSkin.CameraFacingRotation = Quaternion.Euler(cameraPitch, 0f, 0f);
            float distance = CameraHeight / Mathf.Sin(pitch * Mathf.Deg2Rad);
            camTransform.position = -(camTransform.forward * distance);
        }


#if UNITY_EDITOR
        private static readonly Color HudGizmoColor = new Color(0.2f, 0.85f, 1f, 1f);
        private static readonly Color PictureGizmoColor = new Color(1f, 0.82f, 0.2f, 1f);
        private static readonly Color TrayGizmoColor = new Color(1f, 0.5f, 0.15f, 1f);
        private static readonly Color BoardGizmoColor = new Color(0.25f, 0.9f, 0.45f, 1f);
        private static readonly Color BoosterGizmoColor = new Color(0.9f, 0.35f, 0.95f, 1f);
        private const float GizmoFillAlpha = 0.12f;

        private void OnValidate()
        {
            if (gameplayCamera == null)
            {
                gameplayCamera = GetComponent<Camera>();
            }
        }

        private void OnDrawGizmos()
        {
            LayoutMath.LayoutResult layout;
            if (Application.isPlaying && _hasCalculated)
            {
                layout = _current;
            }
            else
            {
                float previewAspect = gameplayCamera != null && gameplayCamera.aspect > 0.01f
                    ? gameplayCamera.aspect
                    : (LayoutMath.DesignWidth / LayoutMath.DesignHeight);
                layout = LayoutMath.Compute(previewAspect, 0f, 0f);
            }

            Color previousColor = Gizmos.color;

            DrawLayoutRect(layout.Hud, HudGizmoColor);
            DrawLayoutRect(layout.Picture, PictureGizmoColor);
            DrawLayoutRect(layout.Tray, TrayGizmoColor);
            DrawLayoutRect(layout.Board, BoardGizmoColor);
            DrawLayoutRect(layout.Booster, BoosterGizmoColor);

            Gizmos.color = previousColor;
        }

        private static void DrawLayoutRect(Rect rect, Color color)
        {
            Vector3 bottomLeft = LayoutMath.ToWorld(new Vector2(rect.xMin, rect.yMin));
            Vector3 bottomRight = LayoutMath.ToWorld(new Vector2(rect.xMax, rect.yMin));
            Vector3 topRight = LayoutMath.ToWorld(new Vector2(rect.xMax, rect.yMax));
            Vector3 topLeft = LayoutMath.ToWorld(new Vector2(rect.xMin, rect.yMax));

            Gizmos.color = new Color(color.r, color.g, color.b, GizmoFillAlpha);
            Vector3 center = LayoutMath.ToWorld(rect.center);
            Gizmos.DrawCube(center, new Vector3(rect.width, 0.01f, rect.height));

            Gizmos.color = color;
            Gizmos.DrawLine(bottomLeft, bottomRight);
            Gizmos.DrawLine(bottomRight, topRight);
            Gizmos.DrawLine(topRight, topLeft);
            Gizmos.DrawLine(topLeft, bottomLeft);
        }
#endif
    }
}
