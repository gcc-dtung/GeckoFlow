namespace SnackyGo.Features.Gameplay
{
    /// <summary>
    /// Hàm toán học thuần cho hiệu ứng băng (KH-001) và giới hạn phát hạt theo frame,
    /// tách khỏi MonoBehaviour để dễ kiểm thử bằng EditMode test.
    /// </summary>
    public static class IceVisual
    {
        /// <summary>Ngân sách hạt băng và lấp lánh trong một khung hình.</summary>
        public const int MaxParticlesPerFrame = 108;

        /// <summary>Độ nứt tối đa khi băng còn đúng 1 lượt trước lúc vỡ (<c>N = 1</c>).</summary>
        public const float MaxIntactCrack = 0.8f;

        /// <summary>Thời gian mặc định (giây) tween <c>_CrackAmount</c> khi số lượt giảm.</summary>
        public const float CrackTweenDuration = 0.3f;

        /// <summary>
        /// Tính giá trị <c>_CrackAmount</c> trong khoảng <c>[0, 1]</c> từ số lượt còn lại <paramref name="n"/>
        /// và số lượt tối đa ban đầu <paramref name="nMax"/>:
        /// <list type="bullet">
        /// <item><description><c>n &gt;= nMax</c>: 0 (băng nguyên vẹn lúc đầu).</description></item>
        /// <item><description><c>n == 1</c> (khi <c>nMax &gt; 1</c>): 0,8 (nứt gần hết).</description></item>
        /// <item><description>Các mức giữa nội suy tuyến tính đều (vd <c>nMax = 3</c>: 3 → 0, 2 → 0,4, 1 → 0,8).</description></item>
        /// <item><description><c>n &lt;= 0</c>: 1 (vỡ hoàn toàn).</description></item>
        /// </list>
        /// </summary>
        public static float CrackFor(int n, int nMax)
        {
            if (n <= 0)
            {
                return 1f;
            }

            if (nMax <= 1 || n >= nMax)
            {
                return 0f;
            }

            float progress = (float)(nMax - n) / (nMax - 1);
            float crack = progress * MaxIntactCrack;
            if (crack < 0f)
            {
                return 0f;
            }

            return crack > 1f ? 1f : crack;
        }

        /// <summary>
        /// Tính số hạt được phép phát thêm trong frame hiện tại khi muốn phát <paramref name="desiredPerEvent"/> hạt,
        /// đã phát <paramref name="emittedThisFrame"/> hạt và giới hạn tối đa là <paramref name="maxPerFrame"/> hạt/frame.
        /// </summary>
        public static int ClampEmitCount(int desiredPerEvent, int emittedThisFrame, int maxPerFrame)
        {
            if (desiredPerEvent <= 0 || maxPerFrame <= 0)
            {
                return 0;
            }

            int emitted = emittedThisFrame > 0 ? emittedThisFrame : 0;
            int remaining = maxPerFrame - emitted;
            if (remaining <= 0)
            {
                return 0;
            }

            return desiredPerEvent < remaining ? desiredPerEvent : remaining;
        }

        /// <summary>
        /// Sinh hạt giống cố định cho <c>_CrackSeed</c> để các khối băng cạnh nhau có hoa văn vết nứt khác nhau.
        /// </summary>
        public static float CrackSeed(int entityId, int cellIndex = 0)
        {
            return ((entityId * 7) + cellIndex) * 1.37f;
        }
    }
}
