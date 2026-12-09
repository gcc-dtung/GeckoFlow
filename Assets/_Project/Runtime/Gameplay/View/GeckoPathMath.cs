using System.Collections.Generic;
using UnityEngine;

namespace SnackyGo.Features.Gameplay
{
    /// <summary>
    /// Toán học thuần cho chuyển động "trượt theo đường" của tắc kè trên bảng (kiểu rắn):
    /// đường đi là dãy tâm ô liền kề cách đều <c>spacing</c>; mỗi đốt nằm ở một vị trí <c>u</c> (đơn vị ô) dọc đường đó.
    /// Khi tắc kè tiến 1 ô, chỉ cần dời cửa sổ <c>u</c> – các đốt tự đi đúng đường cũ, rẽ góc theo đúng góc, không cắt chéo.
    /// </summary>
    public static class GeckoPathMath
    {
        private const float DirectionEpsilonSqr = 1e-8f;

        /// <summary>
        /// Lấy điểm tại vị trí <paramref name="u"/> (đơn vị ô, 0 = điểm đầu tiên) trên đường gấp khúc <paramref name="points"/>.
        /// <c>u</c> &lt; 0 kéo dài trước điểm đầu theo <paramref name="frontDir"/>; <c>u</c> vượt điểm cuối kéo dài theo <paramref name="backDir"/>.
        /// Hướng kéo dài bằng 0 thì dùng hướng của đoạn đầu / cuối đường.
        /// </summary>
        /// <param name="points">Các điểm liền kề, khoảng cách giữa 2 điểm liên tiếp xấp xỉ <paramref name="spacing"/>.</param>
        /// <param name="u">Vị trí theo đơn vị ô.</param>
        /// <param name="frontDir">Hướng (đơn vị, mặt phẳng XZ) đi ra ngoài phía điểm đầu.</param>
        /// <param name="backDir">Hướng (đơn vị, mặt phẳng XZ) đi ra ngoài phía điểm cuối.</param>
        /// <param name="spacing">Khoảng cách giữa 2 tâm ô (kích thước ô).</param>
        public static Vector3 Sample(IReadOnlyList<Vector3> points, float u, Vector3 frontDir, Vector3 backDir, float spacing)
        {
            int count = points?.Count ?? 0;
            if (count == 0)
            {
                return Vector3.zero;
            }

            if (count == 1)
            {
                if (u < 0f)
                {
                    return points[0] + (frontDir * (-u * spacing));
                }

                return points[0] + (backDir * (u * spacing));
            }

            if (u <= 0f)
            {
                Vector3 dir = frontDir.sqrMagnitude > DirectionEpsilonSqr ? frontDir : Direction(points[1], points[0]);
                return points[0] + (dir * (-u * spacing));
            }

            int last = count - 1;
            if (u >= last)
            {
                Vector3 dir = backDir.sqrMagnitude > DirectionEpsilonSqr ? backDir : Direction(points[last - 1], points[last]);
                return points[last] + (dir * ((u - last) * spacing));
            }

            int i = Mathf.FloorToInt(u);
            float frac = u - i;
            return Vector3.LerpUnclamped(points[i], points[i + 1], frac);
        }

        /// <summary>
        /// Lấy điểm cách điểm đầu một quãng <paramref name="distance"/> (đơn vị thế giới) đo dọc đường gấp khúc
        /// <paramref name="points"/> (khoảng cách giữa các điểm tùy ý – dùng cho vết đầu tắc kè khi kéo).
        /// Vượt quá cuối đường thì kéo dài theo hướng đoạn cuối.
        /// </summary>
        public static Vector3 SampleByDistance(IReadOnlyList<Vector3> points, float distance)
        {
            int count = points?.Count ?? 0;
            if (count == 0)
            {
                return Vector3.zero;
            }

            if (count == 1 || distance <= 0f)
            {
                return points[0];
            }

            float walked = 0f;
            for (int i = 1; i < count; i++)
            {
                Vector3 a = points[i - 1];
                Vector3 b = points[i];
                float seg = Vector3.Distance(a, b);
                if (walked + seg >= distance && seg > 0f)
                {
                    return Vector3.LerpUnclamped(a, b, (distance - walked) / seg);
                }

                walked += seg;
            }

            Vector3 dir = Direction(points[count - 2], points[count - 1]);
            return points[count - 1] + (dir * (distance - walked));
        }

        /// <summary>Tổng chiều dài đường gấp khúc.</summary>
        public static float Length(IReadOnlyList<Vector3> points)
        {
            int count = points?.Count ?? 0;
            float total = 0f;
            for (int i = 1; i < count; i++)
            {
                total += Vector3.Distance(points[i - 1], points[i]);
            }

            return total;
        }

        /// <summary>
        /// Đưa <paramref name="current"/> về <paramref name="target"/> với tốc độ <c>baseSpeed + |chênh lệch| * gain</c> (ô / giây):
        /// lệch ít thì đi đều, lệch nhiều (kéo nhanh) thì đuổi nhanh hơn nên không bao giờ tụt xa ngón tay; không vượt quá đích.
        /// </summary>
        public static float Follow(float current, float target, float deltaTime, float baseSpeed, float gain)
        {
            if (deltaTime <= 0f)
            {
                return current;
            }

            float diff = target - current;
            float speed = baseSpeed + (Mathf.Abs(diff) * gain);
            return Mathf.MoveTowards(current, target, speed * deltaTime);
        }

        /// <summary>
        /// Hệ số kích thước của đốt khi chui vào lỗ theo khoảng cách (đơn vị ô) tới tâm lỗ dọc đường:
        /// ≥ <paramref name="shrinkRange"/> giữ nguyên 1, về 0 tại tâm lỗ (smoothstep).
        /// </summary>
        public static float HoleShrink(float distanceToHole, float shrinkRange)
        {
            if (shrinkRange <= 0f)
            {
                return distanceToHole > 0f ? 1f : 0f;
            }

            float t = Mathf.Clamp01(distanceToHole / shrinkRange);
            return t * t * (3f - (2f * t));
        }

        private static Vector3 Direction(Vector3 from, Vector3 to)
        {
            Vector3 d = to - from;
            d.y = 0f;
            return d.sqrMagnitude > DirectionEpsilonSqr ? d.normalized : Vector3.forward;
        }
    }
}
