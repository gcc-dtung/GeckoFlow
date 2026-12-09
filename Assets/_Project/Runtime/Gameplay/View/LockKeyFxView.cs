using UnityEngine;

namespace SnackyGo.Features.Gameplay
{
    /// <summary>
    /// Hệ hạt dùng chung cho hiệu ứng mở khóa &amp; vỡ xích (<c>ChainBreakFx_Silver</c>):
    /// 1 hệ hạt mesh mắt xích (<c>Gibs</c>) văng xoay 3D rồi mờ dần, 1 hệ chớp sáng tròn trắng-vàng (<c>Cloud</c>),
    /// và 1 hệ tia lấp lánh (<c>Droplets</c>). Toàn bộ dùng <c>Emit</c> trong không gian thế giới, không tạo object lúc chạy.
    /// </summary>
    public class LockKeyFxView : MonoBehaviour
    {
        private static readonly Color FlashWhite = new Color(1f, 0.99f, 0.92f, 0.96f);
        private static readonly Color FlashWarm = new Color(1f, 0.95f, 0.72f, 0.90f);
        private static readonly Color SparkWhite = new Color(1f, 0.98f, 0.88f, 1f);

        private const int RingShardMin = 10;
        private const int RingShardMax = 14;
        private const int NeckShardCount = 12;

        [SerializeField] private ParticleSystem chainLinksPs;
        [SerializeField] private ParticleSystem glowFlashPs;
        [SerializeField] private ParticleSystem sparksPs;

        private void Awake()
        {
            EnsureWorldSpace(chainLinksPs);
            EnsureWorldSpace(glowFlashPs);
            EnsureWorldSpace(sparksPs);
        }

        /// <summary>Phát vài đốm lấp lánh nhỏ dọc đường bay của chìa khóa (Pha 1).</summary>
        public void EmitKeySparkle(Vector3 worldPos, Color metalColor, float cellSize)
        {
            if (sparksPs == null)
            {
                return;
            }

            ParticleSystem.EmitParams emit = default;
            emit.applyShapeToPosition = false;
            Color tint = Color.Lerp(SparkWhite, metalColor, 0.25f);

            for (int i = 0; i < 2; i++)
            {
                Vector3 jitter = Random.insideUnitSphere * (cellSize * 0.14f);
                emit.position = worldPos + jitter;
                emit.velocity = (Random.insideUnitSphere * 0.45f + Vector3.up * 0.25f) * cellSize;
                emit.startSize = Random.Range(0.14f, 0.26f) * cellSize;
                emit.startLifetime = Random.Range(0.18f, 0.30f);
                emit.startColor = tint;
                sparksPs.Emit(emit, 1);
            }
        }

        /// <summary>Phát chớp nhẹ tại lỗ khóa khi cắm chìa nhưng vẫn còn thiếu chìa khác (Pha 2 dừng sớm).</summary>
        public void EmitKeyPartialHit(Vector3 lockPos, Color metalColor, float cellSize)
        {
            EmitGlow(lockPos + (Vector3.up * (cellSize * 0.18f)), FlashWhite, cellSize * 0.95f, 0.18f);
            EmitSparks(lockPos + (Vector3.up * (cellSize * 0.15f)), metalColor, 8, cellSize);
        }

        /// <summary>Phát chớp trắng lớn ở ổ khóa và bắn mắt xích quanh cổ khi ổ khóa bật mở (Pha 2).</summary>
        public void EmitLockOpenFlash(Vector3 lockPos, Vector3 neckPos, Color metalColor, float cellSize)
        {
            Vector3 flashPos = lockPos + (Vector3.up * (cellSize * 0.20f));
            EmitGlow(flashPos, FlashWhite, cellSize * 1.65f, 0.22f);
            EmitGlow(flashPos, FlashWarm, cellSize * 1.10f, 0.16f);
            EmitSparks(flashPos, metalColor, 14, cellSize);
            EmitChainShards(neckPos + (Vector3.up * (cellSize * 0.38f)), Vector3.forward, metalColor, NeckShardCount, cellSize);
        }

        /// <summary>Phát vệt sáng trắng chạy dọc thân tắc kè giữa các vòng xích (Pha 3).</summary>
        public void EmitWaveGlow(Vector3 worldPos, float cellSize)
        {
            EmitGlow(worldPos, FlashWhite, cellSize * 1.25f, 0.18f);
            EmitGlow(worldPos, FlashWarm, cellSize * 0.78f, 0.13f);
            EmitSparks(worldPos, FlashWarm, 3, cellSize);
        }

        /// <summary>Phát chớp trắng, tia sáng và 10–14 mắt xích 3D văng tỏa khi một vòng xích thân đứt vỡ (Pha 3).</summary>
        public void EmitChainRingBreak(Vector3 ringCenterWorldPos, Vector3 bodyTangent, Color metalColor, float cellSize)
        {
            EmitGlow(ringCenterWorldPos + (Vector3.up * (cellSize * 0.16f)), FlashWhite, cellSize * 1.45f, 0.19f);
            EmitSparks(ringCenterWorldPos + (Vector3.up * (cellSize * 0.12f)), metalColor, 7, cellSize);

            int count = Random.Range(RingShardMin, RingShardMax + 1);
            EmitChainShards(ringCenterWorldPos, bodyTangent, metalColor, count, cellSize);
        }

        /// <summary>Dọn sạch toàn bộ hạt đang sống khi đổi màn hoặc hủy view.</summary>
        public void ClearAll()
        {
            if (chainLinksPs != null)
            {
                chainLinksPs.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            }

            if (glowFlashPs != null)
            {
                glowFlashPs.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            }

            if (sparksPs != null)
            {
                sparksPs.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            }
        }

        private void EmitGlow(Vector3 worldPos, Color color, float size, float lifetime)
        {
            if (glowFlashPs == null)
            {
                return;
            }

            ParticleSystem.EmitParams emit = default;
            emit.applyShapeToPosition = false;
            emit.position = worldPos;
            emit.velocity = Vector3.zero;
            emit.startSize = size;
            emit.startLifetime = lifetime;
            emit.startColor = color;
            glowFlashPs.Emit(emit, 1);
        }

        private void EmitSparks(Vector3 worldPos, Color metalColor, int count, float cellSize)
        {
            if (sparksPs == null)
            {
                return;
            }

            ParticleSystem.EmitParams emit = default;
            emit.applyShapeToPosition = false;
            float angleStep = (Mathf.PI * 2f) / Mathf.Max(1, count);
            float baseAngle = Random.Range(0f, Mathf.PI * 2f);

            for (int i = 0; i < count; i++)
            {
                float angle = baseAngle + (i * angleStep) + Random.Range(-angleStep * 0.35f, angleStep * 0.35f);
                Vector3 dir = new Vector3(Mathf.Cos(angle), Random.Range(0.15f, 0.55f), Mathf.Sin(angle)).normalized;
                float speed = Random.Range(1.8f, 3.8f) * cellSize;

                emit.position = worldPos + (dir * (cellSize * Random.Range(0.05f, 0.22f)));
                emit.velocity = dir * speed;
                emit.startSize = Random.Range(0.16f, 0.32f) * cellSize;
                emit.startLifetime = Random.Range(0.18f, 0.34f);
                emit.startColor = i % 2 == 0 ? SparkWhite : Color.Lerp(SparkWhite, metalColor, 0.45f);
                sparksPs.Emit(emit, 1);
            }
        }

        private void EmitChainShards(Vector3 centerPos, Vector3 bodyTangent, Color metalColor, int count, float cellSize)
        {
            if (chainLinksPs == null)
            {
                return;
            }

            bodyTangent.y = 0f;
            Vector3 forward = bodyTangent.sqrMagnitude > 1e-5f ? bodyTangent.normalized : Vector3.forward;
            Vector3 side = Vector3.Cross(Vector3.up, forward);

            ParticleSystem.EmitParams emit = default;
            emit.applyShapeToPosition = false;

            float angleStep = (Mathf.PI * 2f) / Mathf.Max(1, count);
            float baseAngle = Random.Range(0f, Mathf.PI * 2f);

            for (int i = 0; i < count; i++)
            {
                float angle = baseAngle + (i * angleStep) + Random.Range(-angleStep * 0.30f, angleStep * 0.30f);
                float cosA = Mathf.Cos(angle);
                float sinA = Mathf.Sin(angle);

                // Tỏa đều xung quanh thân, ưu tiên văng ngang sang hai bên thân và hơi chếch lên màn hình.
                Vector3 radial = (side * (cosA * 1.25f)) + (forward * (sinA * 0.85f));
                Vector3 pos = centerPos + (radial.normalized * (Random.Range(0.12f, 0.36f) * cellSize))
                    + (Vector3.up * (Random.Range(-0.08f, 0.22f) * cellSize));

                Vector3 velDir = new Vector3(radial.x, Random.Range(0.25f, 0.70f), radial.z + 0.22f).normalized;
                float speed = Random.Range(1.85f, 4.10f) * cellSize;

                float shade = Random.Range(0.86f, 1.12f);
                Color linkColor = new Color(
                    Mathf.Clamp01(metalColor.r * shade),
                    Mathf.Clamp01(metalColor.g * shade),
                    Mathf.Clamp01(metalColor.b * shade),
                    1f);

                emit.position = pos;
                emit.velocity = velDir * speed;
                emit.startSize = Random.Range(0.58f, 0.88f) * cellSize;
                emit.startLifetime = Random.Range(0.42f, 0.60f);
                emit.startColor = linkColor;
                emit.rotation3D = Random.insideUnitSphere * 180f;
                emit.angularVelocity3D = Random.insideUnitSphere * 540f;
                chainLinksPs.Emit(emit, 1);
            }
        }

        private static void EnsureWorldSpace(ParticleSystem ps)
        {
            if (ps == null)
            {
                return;
            }

            ParticleSystem.MainModule main = ps.main;
            if (main.simulationSpace != ParticleSystemSimulationSpace.World)
            {
                main.simulationSpace = ParticleSystemSimulationSpace.World;
            }
        }
    }
}
