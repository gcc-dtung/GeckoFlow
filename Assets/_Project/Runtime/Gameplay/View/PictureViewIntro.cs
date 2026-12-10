using System;
using DG.Tweening;
using UnityEngine;

namespace SnackyGo.Features.Gameplay
{
    /// <summary>
    /// Hiệu ứng vào màn (intro chạy đầu tiên, Order 0): các block tranh nở theo sóng lan từ tâm tranh ra
    /// rồi nhún lên 1 cái; cùng lúc đó rắn trên bảng pop nhẹ theo sóng của bảng (<see cref="BoardView.PlaySnakeIntro"/>).
    /// Tranh là 1 mesh gộp nên dịch đỉnh từng pixel từ <c>_baseVertices</c> (giống pop / ripple).
    /// </summary>
    public partial class PictureView : ILevelIntro
    {
        public const int IntroOrder = 0;

        // Giây trễ thêm cho mỗi pixel khoảng cách tính từ tâm tranh.
        private const float IntroWaveStep = 0.045f;
        private const float IntroPopDuration = 0.32f;
        private const float IntroBounceDuration = 0.34f;
        // Độ cao nhún, tính theo cỡ pixel.
        private const float IntroBounceHeight = 0.45f;
        private const float IntroTailPad = 0.15f;
        // Camera lướt vào màn (GameplayLayout.PlayCameraSwoop): bản đầy đủ cho người mới (màn 1–3), bản ngắn từ màn 4.
        private const int IntroFullCameraLevels = 3;
        private const float IntroCameraDuration = 1.1f;
        private const float IntroCameraPitchOffset = 22f;
        private const float IntroCameraZoomIn = 0.78f;
        private const float IntroCameraShortDuration = 0.45f;
        private const float IntroCameraShortPitchOffset = 8f;
        private const float IntroCameraShortZoomIn = 0.93f;

        private Tween _introTween;
        private Action _introDone;
        private float _introPictureEnd;
        private bool _introSettled;

        public int Order => IntroOrder;

        public float StartDelay => 0f;

        public bool ShouldPlay(LevelIntroContext context)
        {
            return _picture != null && _mesh != null && _vertices.Count > 0 && _baseVertices.Count == _vertices.Count;
        }

        public void Play(LevelIntroContext context, Action onDone)
        {
            StopIntro();

            int width = _picture.Width;
            int height = _picture.Height;
            float maxDelay = BoardView.WaveDelay(new Cell(0, 0), height, width, IntroWaveStep);
            _introPictureEnd = maxDelay + IntroPopDuration + IntroBounceDuration;
            _introSettled = false;

            bool fullCamera = context.LevelIndex < IntroFullCameraLevels;
            float cameraDuration = fullCamera ? IntroCameraDuration : IntroCameraShortDuration;
            _layout.PlayCameraSwoop(
                cameraDuration,
                fullCamera ? IntroCameraPitchOffset : IntroCameraShortPitchOffset,
                fullCamera ? IntroCameraZoomIn : IntroCameraShortZoomIn);
            _introPictureEnd = Mathf.Max(_introPictureEnd, cameraDuration);

            // Rắn pop cùng lúc sóng tranh bắt đầu.
            float snakeEnd = _wallSource != null ? _wallSource.PlaySnakeIntro(0f) : 0f;
            float total = Mathf.Max(_introPictureEnd, snakeEnd) + IntroTailPad;

            _introDone = onDone;
            ApplyIntro(0f);
            Tween tween = null;
            tween = DOTween.To(() => 0f, ApplyIntro, total, total)
                .SetEase(Ease.Linear)
                .SetLink(gameObject)
                .OnComplete(() =>
                {
                    Action done = _introDone;
                    _introTween = null;
                    StopIntro();
                    done?.Invoke();
                })
                .OnKill(() =>
                {
                    if (_introTween == tween)
                    {
                        _introTween = null;
                    }
                });
            _introTween = tween;
        }

        public void Cancel()
        {
            StopIntro();
        }

        private void ApplyIntro(float time)
        {
            if (_introSettled || _picture == null || _baseVertices.Count != _vertices.Count)
            {
                return;
            }

            if (time >= _introPictureEnd)
            {
                RestoreIntroVertices();
                _introSettled = true;
                return;
            }

            int width = _picture.Width;
            int height = _picture.Height;
            float bounceHeight = _fit.PixelSize * IntroBounceHeight;

            for (int r = 0; r < height; r++)
            {
                for (int c = 0; c < width; c++)
                {
                    int vertStart = _pixelVertexStart[(r * width) + c];
                    if (vertStart < 0 || vertStart + _vertsPerPixel > _vertices.Count)
                    {
                        continue;
                    }

                    float local = time - BoardView.WaveDelay(new Cell(r, c), height, width, IntroWaveStep);
                    float scale;
                    float lift = 0f;
                    if (local <= 0f)
                    {
                        scale = 0f;
                    }
                    else if (local < IntroPopDuration)
                    {
                        scale = DOVirtual.EasedValue(0f, 1f, local / IntroPopDuration, Ease.OutBack);
                    }
                    else
                    {
                        scale = 1f;
                        float u = (local - IntroPopDuration) / IntroBounceDuration;
                        if (u < 1f)
                        {
                            lift = Mathf.Sin(u * Mathf.PI) * bounceHeight;
                        }
                    }

                    // Nở từ đáy pixel (đặt trên nền tranh) chứ không từ tâm khối.
                    Vector3 world = CellToWorld(r, c);
                    Vector3 pivot = new Vector3(world.x - _fit.CenterX, PixelBottomY, world.z - _fit.CenterZ);
                    Vector3 offset = new Vector3(0f, lift, 0f);
                    for (int i = 0; i < _vertsPerPixel; i++)
                    {
                        _vertices[vertStart + i] = pivot + ((_baseVertices[vertStart + i] - pivot) * scale) + offset;
                    }
                }
            }

            _verticesDirty = true;
        }

        private void RestoreIntroVertices()
        {
            if (_picture == null || _baseVertices.Count != _vertices.Count)
            {
                return;
            }

            for (int idx = 0; idx < _pixelVertexStart.Length; idx++)
            {
                int vertStart = _pixelVertexStart[idx];
                if (vertStart < 0 || vertStart + _vertsPerPixel > _vertices.Count)
                {
                    continue;
                }

                for (int i = 0; i < _vertsPerPixel; i++)
                {
                    _vertices[vertStart + i] = _baseVertices[vertStart + i];
                }
            }

            _verticesDirty = true;
        }

        /// <summary>Dừng intro (nếu đang chạy), đưa block tranh và rắn về trạng thái cuối; không gọi callback.</summary>
        private void StopIntro()
        {
            _introDone = null;
            if (_introTween == null)
            {
                return;
            }

            Tween tween = _introTween;
            _introTween = null;
            tween.Kill();
            if (!_introSettled)
            {
                RestoreIntroVertices();
                _introSettled = true;
            }

            if (_wallSource != null)
            {
                _wallSource.StopIntro();
            }

            if (_layout != null)
            {
                _layout.KillCameraSwoop();
            }
        }
    }
}
