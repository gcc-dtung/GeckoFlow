using DG.Tweening;
using SnackyGo.Core.Contracts;
using SnackyGo.Core.Foundation;
using UnityEngine;

namespace SnackyGo.Features.Gameplay
{
    /// <summary>
    /// Hiệu ứng thắng: tranh đã bị ăn hết được ráp lại đủ màu. Pixel rơi xuống theo sóng từ tâm (nảy khi chạm),
    /// tiếng "tíc" cao dần, rồi tranh nhún và một vệt sáng quét chéo qua, kèm confetti.
    /// Chạy theo thời gian thật (không bị slow-mo lúc thắng làm chậm).
    /// </summary>
    public partial class PictureView
    {
        // Thời gian sóng lan từ tâm ra góc xa nhất, không phụ thuộc cỡ tranh.
        private const float RevealWaveSpan = 0.7f;
        private const float RevealDropDuration = 0.38f;
        // Độ cao rơi, tính theo cỡ pixel.
        private const float RevealDropHeight = 7f;
        private const float RevealTickInterval = 0.055f;
        private const float RevealTickPitchFrom = 0.9f;
        private const float RevealTickPitchTo = 1.7f;
        private const float RevealShineDuration = 0.5f;
        // Nửa bề rộng vệt sáng theo trục chéo đã chuẩn hóa 0..1.
        private const float RevealShineHalfWidth = 0.14f;
        private const float RevealShineStrength = 0.7f;
        private const float RevealPunchScale = 0.06f;
        private const float RevealTailPad = 0.1f;

        // Màu gốc của tranh (chụp lúc Init) để ráp lại khi thắng; null = mesh theo model như bình thường.
        private int[] _originalColors = new int[0];
        private int _originalCount;
        private bool _revealing;
        private Sequence _revealSequence;
        private float _revealStep;
        private float _revealDropEnd;
        private float _revealNextTick;

        /// <summary>Tổng thời gian hiệu ứng ráp tranh (giây thật) của lần phát gần nhất.</summary>
        public float WinRevealDuration { get; private set; }

        /// <summary>Ráp lại tranh gốc với hiệu ứng thắng. Trả về thời gian hiệu ứng (giây thật), 0 nếu không phát được.</summary>
        public float PlayWinReveal()
        {
            StopWinReveal();
            WinRevealDuration = 0f;
            if (_picture == null || _layout == null || _originalCount == 0)
            {
                return 0f;
            }

            StopIntro();
            FinishPops();
            ClearHighlightState(restoreMeshColors: false);
            ClearRippleState(restoreVertices: false);
            ClearStandUpState(restoreVertices: false);
            ClearParticles();

            _revealing = true;
            RebuildMesh();
            if (_baseVertices.Count != _vertices.Count || _vertices.Count == 0)
            {
                _revealing = false;
                return 0f;
            }

            int width = _picture.Width;
            int height = _picture.Height;
            float farthest = BoardView.WaveDelay(new Cell(0, 0), height, width, 1f);
            _revealStep = farthest > 0.001f ? RevealWaveSpan / farthest : 0f;
            _revealDropEnd = (farthest * _revealStep) + RevealDropDuration;
            _revealNextTick = 0f;
            ApplyRevealDrop(0f);

            Transform meshTransform = meshFilter != null ? meshFilter.transform : null;
            Sequence seq = DOTween.Sequence().SetUpdate(true).SetLink(gameObject);
            seq.Append(DOTween.To(() => 0f, ApplyRevealDrop, _revealDropEnd, _revealDropEnd).SetEase(Ease.Linear));
            seq.AppendCallback(() =>
            {
                AudioManager.Play(SoundId.StarEarn);
                AudioManager.Vibrate(HapticType.Light);
                PlayClearConfetti();
            });
            if (meshTransform != null)
            {
                seq.Append(meshTransform.DOPunchScale(Vector3.one * RevealPunchScale, RevealShineDuration, 6, 0.6f));
            }

            seq.Insert(_revealDropEnd, DOTween.To(() => 0f, ApplyRevealShine, 1f, RevealShineDuration).SetEase(Ease.InOutSine));
            seq.AppendInterval(RevealTailPad);
            seq.OnComplete(() =>
            {
                _revealSequence = null;
                RestoreRevealVisuals();
            });
            _revealSequence = seq;

            WinRevealDuration = _revealDropEnd + RevealShineDuration + RevealTailPad;
            return WinRevealDuration;
        }

        private void ApplyRevealDrop(float time)
        {
            if (_picture == null || _baseVertices.Count != _vertices.Count)
            {
                return;
            }

            int width = _picture.Width;
            int height = _picture.Height;
            float dropHeight = _fit.PixelSize * RevealDropHeight;

            for (int r = 0; r < height; r++)
            {
                for (int c = 0; c < width; c++)
                {
                    int vertStart = _pixelVertexStart[(r * width) + c];
                    if (vertStart < 0 || vertStart + _vertsPerPixel > _vertices.Count)
                    {
                        continue;
                    }

                    float local = time - BoardView.WaveDelay(new Cell(r, c), height, width, _revealStep);
                    float scale;
                    float lift;
                    if (local <= 0f)
                    {
                        scale = 0f;
                        lift = dropHeight;
                    }
                    else if (local < RevealDropDuration)
                    {
                        float u = local / RevealDropDuration;
                        scale = DOVirtual.EasedValue(0.55f, 1f, Mathf.Min(1f, u * 2f), Ease.OutQuad);
                        lift = DOVirtual.EasedValue(dropHeight, 0f, u, Ease.OutBounce);
                    }
                    else
                    {
                        scale = 1f;
                        lift = 0f;
                    }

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

            // Tiếng "tíc" cao dần theo sóng (chỉ trong lúc sóng còn lan).
            float waveEnd = _revealDropEnd - RevealDropDuration;
            if (time >= _revealNextTick && time < waveEnd)
            {
                float progress = waveEnd > 0f ? time / waveEnd : 1f;
                AudioManager.PlayPitched(SoundId.RunnerArrive, Mathf.Lerp(RevealTickPitchFrom, RevealTickPitchTo, progress));
                _revealNextTick = time + RevealTickInterval;
            }
        }

        private void ApplyRevealShine(float t)
        {
            if (_picture == null || _baseColors.Count != _colors.Count)
            {
                return;
            }

            int width = _picture.Width;
            int height = _picture.Height;
            float center = Mathf.Lerp(-RevealShineHalfWidth, 1f + RevealShineHalfWidth, t);
            float invW = width > 1 ? 1f / (width - 1) : 0f;
            float invH = height > 1 ? 1f / (height - 1) : 0f;

            for (int r = 0; r < height; r++)
            {
                for (int c = 0; c < width; c++)
                {
                    int vertStart = _pixelVertexStart[(r * width) + c];
                    if (vertStart < 0 || vertStart + _vertsPerPixel > _colors.Count)
                    {
                        continue;
                    }

                    // Trục chéo từ góc dưới trái (0) tới góc trên phải (1); hàng 0 là hàng trên cùng.
                    float s = ((c * invW) + ((height - 1 - r) * invH)) * 0.5f;
                    float k = Mathf.Clamp01(1f - (Mathf.Abs(s - center) / RevealShineHalfWidth));
                    k = k * k * RevealShineStrength;
                    for (int i = 0; i < _vertsPerPixel; i++)
                    {
                        Color baseColor = _baseColors[vertStart + i];
                        _colors[vertStart + i] = Color.Lerp(baseColor, Color.white, k);
                    }
                }
            }

            _colorsDirty = true;
        }

        private void RestoreRevealVisuals()
        {
            for (int i = 0; i < _vertices.Count && i < _baseVertices.Count; i++)
            {
                _vertices[i] = _baseVertices[i];
            }

            for (int i = 0; i < _colors.Count && i < _baseColors.Count; i++)
            {
                _colors[i] = _baseColors[i];
            }

            _verticesDirty = true;
            _colorsDirty = true;
            if (meshFilter != null)
            {
                meshFilter.transform.localScale = Vector3.one;
            }
        }

        /// <summary>Dừng hiệu ứng ráp tranh (nếu đang chạy) và về hình cuối; giữ tranh đã ráp cho tới lần Init sau.</summary>
        private void StopWinReveal()
        {
            if (_revealSequence == null)
            {
                return;
            }

            Sequence seq = _revealSequence;
            _revealSequence = null;
            seq.Kill();
            RestoreRevealVisuals();
        }

        /// <summary>Chụp màu gốc của tranh để ráp lại khi thắng; gọi trong Init trước khi ăn pixel nào.</summary>
        private void CaptureOriginalColors()
        {
            _revealing = false;
            int count = _picture.Width * _picture.Height;
            if (_originalColors.Length != count)
            {
                _originalColors = new int[count];
            }

            _originalCount = 0;
            for (int r = 0; r < _picture.Height; r++)
            {
                for (int c = 0; c < _picture.Width; c++)
                {
                    int color = _picture.ColorAt(r, c);
                    _originalColors[(r * _picture.Width) + c] = color;
                    if (color != PictureModel.Empty)
                    {
                        _originalCount++;
                    }
                }
            }
        }

        /// <summary>Màu dùng để dựng mesh: tranh gốc khi đang / đã ráp lại lúc thắng, còn lại theo model.</summary>
        private int MeshColorAt(int r, int c)
        {
            return _revealing ? _originalColors[(r * _picture.Width) + c] : _picture.ColorAt(r, c);
        }

        private int MeshPixelCount => _revealing ? _originalCount : _picture.PixelsLeft;
    }
}
