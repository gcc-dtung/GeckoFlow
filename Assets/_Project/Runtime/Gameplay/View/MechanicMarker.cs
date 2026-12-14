using System;
using System.Collections.Generic;
using DG.Tweening;
using TMPro;
using UnityEngine;

namespace SnackyGo.Features.Gameplay
{
    /// <summary>
    /// Hiển thị một dấu hiệu cơ chế trên bảng (khối băng, đá có số, ổ khóa, chìa, lỗ nhả tắc kè…).
    /// Dùng <see cref="MaterialPropertyBlock"/> (<c>_BaseColor</c>) để đổi màu không cấp phát material,
    /// chữ số TMP 3D xoay nhìn lên camera giống <see cref="TraySlotView"/>.
    /// </summary>
    public class MechanicMarker : MonoBehaviour
    {
        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int CrackAmountId = Shader.PropertyToID("_CrackAmount");
        private static readonly int CrackSeedId = Shader.PropertyToID("_CrackSeed");
        private static readonly int NoiseSeedId = Shader.PropertyToID("_NoiseSeed");
        private static readonly Quaternion CameraFacingRotation = Quaternion.Euler(90f, 0f, 0f);
        private static readonly int BreakProgressId = Shader.PropertyToID("_BreakProgress");
        private static readonly Color RockDebrisDark = new Color(0.41f, 0.44f, 0.48f, 1f);
        private static readonly Color RockDebrisLight = new Color(0.80f, 0.83f, 0.87f, 1f);
        private static MaterialPropertyBlock _sharedPropBlock;

        private const float PunchAmount = 0.18f;
        private const float PunchDuration = 0.2f;
        private const int PunchVibrato = 6;
        private const float PunchElasticity = 0.6f;

        private const float RockChipPunchAmount = 0.12f;
        private const float RockChipPunchDuration = 0.16f;
        private const int RockChipPunchVibrato = 4;
        private const float RockChipPunchElasticity = 0.45f;
        private const float RockRubbleHoldDuration = 0.04f;
        private const float RockRubbleShrinkDuration = 0.21f;
        private const float RockBreakAfterglowDuration = 0.23f;
        private const int RockChipDebrisMin = 5;
        private const int RockChipDebrisMax = 7;
        private const int RockBreakDebrisMin = 18;
        private const int RockBreakDebrisMax = 24;

        private const float BreakPopScale = 1.15f;
        private const float BreakPopDuration = 0.06f;
        private const float BreakShrinkDuration = 0.25f;

        [SerializeField] private Renderer body;
        [SerializeField] private Renderer icon;
        [SerializeField] private MeshFilter iceFilter;
        [SerializeField] private TextMeshPro countText;
        [SerializeField] private Transform rockRubble;
        [SerializeField] private ParticleSystem rockDebris;

        private Vector3 _baseScale = Vector3.one;
        private Vector3 _rubbleBaseScale = Vector3.one;
        private bool _rockScalesCaptured;
        private bool _rockNoiseSeedApplied;
        private Tween _punchTween;
        private Tween _crackTween;
        private Sequence _breakSequence;
        private float _crackAmount;
        private bool _crackPropertyApplied;
        private bool _isBreaking;
        private Mesh _iceMesh;
        private Tween _iceBreakTween;
        private Vector3 _countScale;

        /// <summary>Đúng khi dấu hiệu đang chạy hoạt ảnh vỡ / biến mất.</summary>
        public bool IsBreaking => _isBreaking;

        /// <summary>Mức độ vết nứt hiện tại (<c>_CrackAmount</c> trong khoảng 0..1).</summary>
        public float CrackAmount => _crackAmount;

        /// <summary>Đúng khi dấu hiệu có sẵn ParticleSystem mảnh / bụi đá con.</summary>
        public bool HasRockDebris => rockDebris != null;

        private void Awake()
        {
            AlignCountText();
            _countScale = countText != null ? countText.transform.localScale : Vector3.one;
            CaptureRockScales();
        }

        private void OnDisable()
        {
            KillTweens();
            ClearRockDebris();
        }

        private void OnDestroy()
        {
            KillTweens();
            if (_iceMesh != null)
            {
                Destroy(_iceMesh);
            }
        }

        /// <summary>Dựng vỏ và neo số lượt vào ô đầu.</summary>
        public void SetIceShell(IReadOnlyList<Cell> cells, float bottom, float top, float labelOffset)
        {
            if (iceFilter == null)
            {
                return;
            }

            if (_iceMesh == null)
            {
                _iceMesh = new Mesh { name = "Ice Shell" };
                iceFilter.sharedMesh = _iceMesh;
            }

            var vertices = new List<Vector3>();
            var normals = new List<Vector3>();
            var uv = new List<Vector2>();
            var outward = new List<Vector2>();
            var triangles = new List<int>();
            IceShellMesh.Build(cells, bottom, top, vertices, normals, uv, outward, triangles);
            _iceMesh.Clear();
            _iceMesh.SetVertices(vertices);
            _iceMesh.SetNormals(normals);
            _iceMesh.SetUVs(0, uv);
            _iceMesh.SetUVs(1, outward);
            _iceMesh.SetTriangles(triangles, 0);
            Bounds bounds = _iceMesh.bounds;
            bounds.Expand(0.55f);
            _iceMesh.bounds = bounds;
            if (countText != null)
            {
                countText.transform.localPosition = new Vector3(0f, top + IceShellMesh.Dome + 0.07f, labelOffset);
            }
        }

        /// <summary>Nhấn nhẹ chữ số, giữ vỏ băng đứng yên trên lưới.</summary>
        public void PunchIceCount()
        {
            if (countText == null || !countText.gameObject.activeInHierarchy)
            {
                return;
            }

            KillPunchTween();
            Transform label = countText.transform;
            Tween tween = null;
            tween = label.DOPunchScale(_countScale * 0.12f, PunchDuration, 3, 0.4f)
                .SetLink(gameObject)
                .OnKill(() =>
                {
                    if (_punchTween == tween)
                    {
                        _punchTween = null;
                    }

                    if (label != null)
                    {
                        label.localScale = _countScale;
                    }
                });
            _punchTween = tween;
        }

        /// <summary>Chớp sáng lan qua mặt vỏ rồi trả dấu hiệu vào pool.</summary>
        public void PlayIceBreak(Action onDone)
        {
            KillTweens();
            SetCount(0);
            _isBreaking = true;
            ApplyFloat(body, BreakProgressId, 0.001f);
            _iceBreakTween = DOVirtual.Float(0.001f, 1f, 0.22f, progress => ApplyFloat(body, BreakProgressId, progress))
                .SetEase(Ease.Linear)
                .SetLink(gameObject)
                .OnComplete(() =>
                {
                    _iceBreakTween = null;
                    onDone?.Invoke();
                });
        }

        /// <summary>Đặt màu cho khối / tấm thân chính bằng <see cref="MaterialPropertyBlock"/>.</summary>
        public void SetColor(Color color)
        {
            ApplyColor(body, color);
        }

        /// <summary>Đặt màu cho biểu tượng quad tùy chọn (bỏ qua nếu không gán <c>icon</c>).</summary>
        public void SetIconColor(Color color)
        {
            ApplyColor(icon, color);
        }

        /// <summary>Đặt ngay giá trị vết nứt <c>_CrackAmount</c> (0 = nguyên, 1 = nứt hết) qua <see cref="MaterialPropertyBlock"/>.</summary>
        public void SetCrackAmount(float amount)
        {
            KillCrackTween();
            ApplyCrackAmount(Mathf.Clamp01(amount));
        }

        /// <summary>Đặt hạt giống hoa văn vết nứt <c>_CrackSeed</c> qua <see cref="MaterialPropertyBlock"/> để các ô băng liền kề không giống hệt nhau.</summary>
        public void SetCrackSeed(float seed)
        {
            _crackPropertyApplied = true;
            ApplyFloat(body, CrackSeedId, seed);
        }

        /// <summary>Tween giá trị vết nứt <c>_CrackAmount</c> tới <paramref name="targetAmount"/> bằng DOTween.</summary>
        public void TweenCrackAmount(float targetAmount, float duration = IceVisual.CrackTweenDuration)
        {
            float clamped = Mathf.Clamp01(targetAmount);
            KillCrackTween();

            if (!gameObject.activeInHierarchy || duration <= 0f || Mathf.Approximately(_crackAmount, clamped))
            {
                ApplyCrackAmount(clamped);
                return;
            }

            Tween tween = null;
            tween = DOTween.To(() => _crackAmount, ApplyCrackAmount, clamped, duration)
                .SetEase(Ease.OutQuad)
                .SetLink(gameObject)
                .OnKill(() =>
                {
                    if (_crackTween == tween)
                    {
                        _crackTween = null;
                    }
                });

            _crackTween = tween;
        }

        /// <summary>Cập nhật số lượt hiển thị; <paramref name="n"/> ≤ 0 sẽ ẩn chữ số.</summary>
        public void SetCount(int n)
        {
            if (countText == null)
            {
                return;
            }

            if (n <= 0)
            {
                if (countText.gameObject.activeSelf)
                {
                    countText.gameObject.SetActive(false);
                }

                return;
            }

            AlignCountText();
            if (!countText.gameObject.activeSelf)
            {
                countText.gameObject.SetActive(true);
            }

            countText.SetText("{0:0}", n);
        }

        /// <summary>Nhãn giấu màu: dấu hỏi và số lượt còn lại, tách biệt với tắc kè trắng thật.</summary>
        public void SetMysteryCount(int n)
        {
            SetCount(n);
            if (countText != null && n > 0)
            {
                countText.SetText("? {0:0}", n);
            }
        }

        /// <summary>Bật hoặc tắt hiển thị biểu tượng quad tùy chọn.</summary>
        public void SetIconVisible(bool visible)
        {
            if (icon != null && icon.gameObject.activeSelf != visible)
            {
                icon.gameObject.SetActive(visible);
            }
        }

        /// <summary>Đặt vị trí thế giới và kích thước đồng đều theo <paramref name="size"/>.</summary>
        public void Place(Vector3 pos, float size)
        {
            transform.position = pos;
            _baseScale = Vector3.one * size;

            if (!_isBreaking && (_punchTween == null || !_punchTween.IsActive()))
            {
                transform.localScale = _baseScale;
            }
        }

        /// <summary>Nhấn nhún tỉ lệ nhẹ bằng DOTween khi số lượt giảm.</summary>
        public void PlayPunch()
        {
            if (_isBreaking || !gameObject.activeInHierarchy)
            {
                return;
            }

            KillPunchTween();

            Transform target = transform;
            target.localScale = _baseScale;

            Tween tween = null;
            tween = target
                .DOPunchScale(_baseScale * PunchAmount, PunchDuration, PunchVibrato, PunchElasticity)
                .SetLink(gameObject)
                .OnKill(() =>
                {
                    if (_punchTween == tween)
                    {
                        _punchTween = null;
                    }

                    if (target != null && !_isBreaking)
                    {
                        target.localScale = _baseScale;
                    }
                });

            _punchTween = tween;
        }

        /// <summary>Hoạt ảnh vỡ / mở: phình 15 % rồi co về 0 (InBack, 0,25 giây), sau đó ẩn và gọi <paramref name="onDone"/>.</summary>
        public void PlayBreak(Action onDone)
        {
            KillTweens();

            if (!gameObject.activeInHierarchy)
            {
                _isBreaking = false;
                gameObject.SetActive(false);
                onDone?.Invoke();
                return;
            }

            _isBreaking = true;
            Transform target = transform;
            target.localScale = _baseScale;

            Sequence seq = DOTween.Sequence();
            seq.Append(target.DOScale(_baseScale * BreakPopScale, BreakPopDuration).SetEase(Ease.OutQuad));
            seq.Append(target.DOScale(Vector3.zero, BreakShrinkDuration).SetEase(Ease.InBack));
            seq.SetLink(gameObject);

            Action callback = onDone;
            seq.OnComplete(() =>
            {
                if (_breakSequence == seq)
                {
                    _breakSequence = null;
                }

                _isBreaking = false;
                if (target != null)
                {
                    target.localScale = _baseScale;
                    target.gameObject.SetActive(false);
                }

                callback?.Invoke();
            });
            seq.OnKill(() =>
            {
                if (_breakSequence == seq)
                {
                    _breakSequence = null;
                }

                _isBreaking = false;
                if (target != null)
                {
                    target.localScale = _baseScale;
                }
            });

            _breakSequence = seq;
        }

        /// <summary>Đặt hạt giống vân đá <c>_NoiseSeed</c> qua <see cref="MaterialPropertyBlock"/> để các viên đá cạnh nhau có vân khác nhau.</summary>
        public void SetRockNoiseSeed(float seed)
        {
            _rockNoiseSeedApplied = true;
            ApplyFloat(body, NoiseSeedId, seed);
        }

        /// <summary>Nhún nhẹ khối đá và bắn vài hạt bụi xám khi số lượt đá giảm nhưng chưa vỡ.</summary>
        public void PlayRockChip()
        {
            if (_isBreaking || !gameObject.activeInHierarchy)
            {
                return;
            }

            KillPunchTween();

            Transform target = transform;
            target.localScale = _baseScale;

            Tween tween = null;
            tween = target
                .DOPunchScale(_baseScale * RockChipPunchAmount, RockChipPunchDuration, RockChipPunchVibrato, RockChipPunchElasticity)
                .SetLink(gameObject)
                .OnKill(() =>
                {
                    if (_punchTween == tween)
                    {
                        _punchTween = null;
                    }

                    if (target != null && !_isBreaking)
                    {
                        target.localScale = _baseScale;
                    }
                });

            _punchTween = tween;
            EmitRockDebris(false);
        }

        /// <summary>
        /// Hoạt ảnh vỡ đá giống video tham chiếu: ẩn số và khối vuông, đổi sang tảng đá sần tròn méo sáng hơn,
        /// bắn mảnh / bụi xám tỏa xung quanh (0–0,45 s), đồng thời co tảng đá về 0 (0,04–0,25 s, ease in) rồi trả về pool.
        /// </summary>
        public void PlayRockBreak(Action onDone)
        {
            if (rockRubble == null)
            {
                PlayBreak(onDone);
                return;
            }

            KillTweens();
            CaptureRockScales();

            if (!gameObject.activeInHierarchy)
            {
                _isBreaking = false;
                RestoreRockVisualState();
                gameObject.SetActive(false);
                onDone?.Invoke();
                return;
            }

            _isBreaking = true;
            transform.localScale = _baseScale;
            SetCount(0);

            if (body != null && body.gameObject.activeSelf)
            {
                body.gameObject.SetActive(false);
            }

            rockRubble.localScale = _rubbleBaseScale;
            rockRubble.localRotation = Quaternion.Euler(0f, UnityEngine.Random.Range(0f, 360f), 0f);
            if (!rockRubble.gameObject.activeSelf)
            {
                rockRubble.gameObject.SetActive(true);
            }

            EmitRockDebris(true);

            Transform rubble = rockRubble;
            Action callback = onDone;

            Sequence seq = DOTween.Sequence();
            seq.AppendInterval(RockRubbleHoldDuration);
            seq.Append(rubble.DOScale(Vector3.zero, RockRubbleShrinkDuration).SetEase(Ease.InQuad));
            seq.AppendCallback(() =>
            {
                if (rubble != null && rubble.gameObject.activeSelf)
                {
                    rubble.gameObject.SetActive(false);
                }
            });
            if (rockDebris != null)
            {
                seq.AppendInterval(RockBreakAfterglowDuration);
            }

            seq.SetLink(gameObject);
            seq.OnComplete(() =>
            {
                if (_breakSequence == seq)
                {
                    _breakSequence = null;
                }

                _isBreaking = false;
                RestoreRockVisualState();
                if (this != null)
                {
                    gameObject.SetActive(false);
                }

                callback?.Invoke();
            });
            seq.OnKill(() =>
            {
                if (_breakSequence == seq)
                {
                    _breakSequence = null;
                }

                if (_isBreaking)
                {
                    _isBreaking = false;
                    RestoreRockVisualState();
                }
            });

            _breakSequence = seq;
        }

        /// <summary>Đưa trạng thái hiển thị về gốc trước khi lấy ra hoặc trả về pool.</summary>
        public void ResetVisual()
        {
            KillTweens();
            CaptureRockScales();
            ClearRockDebris();
            _isBreaking = false;
            _baseScale = Vector3.one;
            if (_iceMesh != null)
            {
                _iceMesh.Clear();
                ApplyFloat(body, BreakProgressId, 0f);
            }

            if (_crackPropertyApplied)
            {
                ApplyCrackAmount(0f);
                ApplyFloat(body, CrackSeedId, 0f);
                _crackPropertyApplied = false;
            }
            else
            {
                _crackAmount = 0f;
            }

            if (_rockNoiseSeedApplied)
            {
                ApplyFloat(body, NoiseSeedId, 0f);
                _rockNoiseSeedApplied = false;
            }

            RestoreRockVisualState();

            Transform target = transform;
            target.localRotation = Quaternion.identity;
            target.localScale = _baseScale;

            AlignCountText();
            SetCount(0);
            SetIconVisible(false);
        }

        private void CaptureRockScales()
        {
            if (_rockScalesCaptured)
            {
                return;
            }

            _rockScalesCaptured = true;
            _rubbleBaseScale = rockRubble != null ? rockRubble.localScale : Vector3.one;
        }

        private void RestoreRockVisualState()
        {
            if (body != null && !body.gameObject.activeSelf)
            {
                body.gameObject.SetActive(true);
            }

            if (rockRubble != null)
            {
                rockRubble.localScale = _rubbleBaseScale;
                rockRubble.localRotation = Quaternion.identity;
                if (rockRubble.gameObject.activeSelf)
                {
                    rockRubble.gameObject.SetActive(false);
                }
            }
        }

        private void EmitRockDebris(bool isBreak)
        {
            if (rockDebris == null)
            {
                return;
            }

            int count = isBreak
                ? UnityEngine.Random.Range(RockBreakDebrisMin, RockBreakDebrisMax + 1)
                : UnityEngine.Random.Range(RockChipDebrisMin, RockChipDebrisMax + 1);

            bool isWorld = rockDebris.main.simulationSpace == ParticleSystemSimulationSpace.World;
            float cellScale = transform.lossyScale.x > 0.01f ? transform.lossyScale.x : 1f;
            float unit = isWorld ? cellScale : 1f;
            Vector3 origin = isWorld ? rockDebris.transform.position : Vector3.zero;

            float angleStep = (Mathf.PI * 2f) / count;
            float baseAngle = UnityEngine.Random.Range(0f, Mathf.PI * 2f);

            ParticleSystem.EmitParams emitParams = default;
            emitParams.applyShapeToPosition = false;

            for (int i = 0; i < count; i++)
            {
                float angle = baseAngle + (i * angleStep) + UnityEngine.Random.Range(-angleStep * 0.35f, angleStep * 0.35f);
                float cosA = Mathf.Cos(angle);
                float sinA = Mathf.Sin(angle);

                float radius = (isBreak ? UnityEngine.Random.Range(0.08f, 0.34f) : UnityEngine.Random.Range(0.24f, 0.44f)) * unit;
                Vector3 pos = origin + new Vector3(cosA * radius, UnityEngine.Random.Range(0f, 0.14f) * unit, sinA * radius);

                // Ưu tiên bắn ngang (±X) và hơi chếch lên trên màn hình (+Z) để rơi cong nhẹ nhờ ForceModule (-Z).
                Vector3 dir = new Vector3(cosA * 1.25f, UnityEngine.Random.Range(0.05f, 0.28f), (sinA * 0.85f) + 0.45f).normalized;
                float speed = (isBreak ? UnityEngine.Random.Range(1.55f, 3.65f) : UnityEngine.Random.Range(0.9f, 2.0f)) * unit;

                // Mesh SM_SmallRock1..3 có cỡ ~0,12 đơn vị nên nhân ~0,4–1,35 để mảnh vụn ra khoảng 0,05–0,16 ô.
                float size = (isBreak ? UnityEngine.Random.Range(0.48f, 1.32f) : UnityEngine.Random.Range(0.36f, 0.74f)) * unit;
                float lifetime = isBreak ? UnityEngine.Random.Range(0.28f, 0.45f) : UnityEngine.Random.Range(0.20f, 0.34f);

                emitParams.position = pos;
                emitParams.velocity = dir * speed;
                emitParams.startSize = size;
                emitParams.startLifetime = lifetime;
                emitParams.startColor = Color.Lerp(RockDebrisDark, RockDebrisLight, UnityEngine.Random.Range(0f, 1f));
                emitParams.rotation3D = UnityEngine.Random.insideUnitSphere * 180f;
                emitParams.angularVelocity3D = UnityEngine.Random.insideUnitSphere * 420f;
                rockDebris.Emit(emitParams, 1);
            }
        }

        private void ClearRockDebris()
        {
            if (rockDebris != null)
            {
                rockDebris.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            }
        }

        private void AlignCountText()
        {
            if (countText != null)
            {
                countText.transform.localRotation = CameraFacingRotation;
            }
        }

        private void KillTweens()
        {
            KillPunchTween();
            KillCrackTween();
            KillBreakSequence();
            _iceBreakTween?.Kill();
            _iceBreakTween = null;
        }

        private void KillPunchTween()
        {
            if (_punchTween != null)
            {
                Tween prev = _punchTween;
                _punchTween = null;
                prev.Kill();
            }
        }

        private void KillCrackTween()
        {
            if (_crackTween != null)
            {
                Tween prev = _crackTween;
                _crackTween = null;
                prev.Kill();
            }
        }

        private void KillBreakSequence()
        {
            if (_breakSequence != null)
            {
                Sequence prev = _breakSequence;
                _breakSequence = null;
                prev.Kill();
            }
        }

        private void ApplyCrackAmount(float amount)
        {
            _crackAmount = amount;
            _crackPropertyApplied = true;
            ApplyFloat(body, CrackAmountId, amount);
        }

        private static void ApplyColor(Renderer target, Color color)
        {
            if (target == null)
            {
                return;
            }

            if (_sharedPropBlock == null)
            {
                _sharedPropBlock = new MaterialPropertyBlock();
            }

            target.GetPropertyBlock(_sharedPropBlock);
            _sharedPropBlock.SetColor(BaseColorId, color);
            target.SetPropertyBlock(_sharedPropBlock);
        }

        private static void ApplyFloat(Renderer target, int propertyId, float value)
        {
            if (target == null)
            {
                return;
            }

            if (_sharedPropBlock == null)
            {
                _sharedPropBlock = new MaterialPropertyBlock();
            }

            target.GetPropertyBlock(_sharedPropBlock);
            _sharedPropBlock.SetFloat(propertyId, value);
            target.SetPropertyBlock(_sharedPropBlock);
        }

#if UNITY_EDITOR
        private void OnValidate()
        {
            if (body == null)
            {
                body = GetComponent<Renderer>();
            }

            AlignCountText();
        }
#endif
    }
}
