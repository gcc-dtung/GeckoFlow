using System;
using System.Collections.Generic;
using UnityEngine;

namespace SnackyGo.Features.Gameplay
{
    /// <summary>
    /// Các hàm toán học thuần cho việc dựng đường tâm mượt, biên dạng bán kính và lấy mẫu dọc thân tắc kè.
    /// Không phụ thuộc MonoBehaviour hay trạng thái scene để có thể kiểm thử EditMode trực tiếp.
    /// </summary>
    public static class GeckoSkinMath
    {
        private const float DuplicateEpsilon = 1e-4f;
        private const float DuplicateEpsilonSqr = DuplicateEpsilon * DuplicateEpsilon;
        private const float DefaultStepRatio = 0.25f;
        private const float StraightCosThreshold = -0.9999f;
        private const float HairpinCosThreshold = 0.9999f;

        private const float HeadFlatEnd = 0.12f;
        private const float NeckTransitionEnd = 0.20f;
        private const float TailTaperStart = 0.70f;

        [ThreadStatic]
        private static List<Vector3> _dedupBuffer;
        [ThreadStatic]
        private static List<Vector3> _sliceCurveBuffer;
        [ThreadStatic]
        private static List<float> _sliceArcBuffer;
        [ThreadStatic]
        private static List<float> _sliceVertexArcBuffer;

        /// <summary>
        /// Từ danh sách khớp nối (từ đầu đến đuôi), dựng đường tâm mượt có bo cung tròn tại chỗ rẽ
        /// với bán kính <c>min(cornerRadius, nửa độ dài đoạn kề)</c> và lấy mẫu đoạn thẳng theo bước mặc định
        /// bằng 0,25 lần khoảng cách 2 khớp đầu tiên. Tự bỏ qua các khớp trùng nhau (khoảng cách &lt; 1e-4).
        /// </summary>
        public static void BuildCenterline(
            IReadOnlyList<Vector3> joints,
            float cornerRadius,
            int cornerSamples,
            List<Vector3> outPoints)
        {
            BuildCenterline(joints, cornerRadius, cornerSamples, outPoints, 0f);
        }

        /// <summary>
        /// Từ danh sách khớp nối (từ đầu đến đuôi), dựng đường tâm mượt có bo cung tròn tại chỗ rẽ
        /// và lấy mẫu đoạn thẳng với bước tối đa <paramref name="maxStep"/> (nếu &lt;= 0 sẽ dùng 0,25 lần đoạn đầu).
        /// Tự bỏ qua các khớp trùng nhau (khoảng cách &lt; 1e-4) và không cấp phát bộ nhớ sau lần gọi đầu.
        /// </summary>
        public static void BuildCenterline(
            IReadOnlyList<Vector3> joints,
            float cornerRadius,
            int cornerSamples,
            List<Vector3> outPoints,
            float maxStep)
        {
            if (outPoints == null)
            {
                return;
            }

            outPoints.Clear();
            if (joints == null || joints.Count == 0)
            {
                return;
            }

            List<Vector3> clean = GetDedupBuffer();
            clean.Add(joints[0]);
            for (int i = 1; i < joints.Count; i++)
            {
                Vector3 candidate = joints[i];
                Vector3 last = clean[clean.Count - 1];
                if ((candidate - last).sqrMagnitude >= DuplicateEpsilonSqr)
                {
                    clean.Add(candidate);
                }
            }

            int count = clean.Count;
            if (count == 1)
            {
                outPoints.Add(clean[0]);
                return;
            }

            float firstSegLen = Vector3.Distance(clean[0], clean[1]);
            float effectiveMaxStep = maxStep > DuplicateEpsilon
                ? maxStep
                : Mathf.Max(DuplicateEpsilon, firstSegLen * DefaultStepRatio);
            float safeCornerRadius = Mathf.Max(0f, cornerRadius);
            int safeCornerSamples = Mathf.Max(1, cornerSamples);

            Vector3 segmentStart = clean[0];
            outPoints.Add(segmentStart);

            for (int i = 1; i < count - 1; i++)
            {
                Vector3 prev = clean[i - 1];
                Vector3 curr = clean[i];
                Vector3 next = clean[i + 1];

                if (TryComputeCornerArc(
                    prev,
                    curr,
                    next,
                    safeCornerRadius,
                    out Vector3 tangentIn,
                    out Vector3 tangentOut,
                    out Vector3 arcCenter,
                    out float arcRadius,
                    out Vector3 dirIn,
                    out Vector3 dirOut,
                    out float arcAngle))
                {
                    AppendStraightSegment(segmentStart, tangentIn, effectiveMaxStep, outPoints);
                    AppendArc(arcCenter, arcRadius, dirIn, dirOut, arcAngle, safeCornerSamples, outPoints);
                    segmentStart = tangentOut;
                }
                else
                {
                    AppendStraightSegment(segmentStart, curr, effectiveMaxStep, outPoints);
                    segmentStart = curr;
                }
            }

            AppendStraightSegment(segmentStart, clean[count - 1], effectiveMaxStep, outPoints);
        }

        /// <summary>
        /// Dựng đường tâm đã bo góc tròn trên toàn bộ đường ray <paramref name="railPoints"/> rồi cắt đúng đoạn
        /// từ <paramref name="localStart"/> đến <paramref name="localEnd"/> (theo chỉ số đỉnh đường ray).
        /// Giữ nguyên toàn bộ đỉnh góc cua nằm giữa đầu và đuôi với bán kính bo cố định, đồng thời mở/đóng mượt
        /// bán kính ở góc đầu/đuôi để không bao giờ bị giật hay cắt chéo góc khi rắn trượt qua ô.
        /// </summary>
        public static void BuildSlicedCenterline(
            IReadOnlyList<Vector3> railPoints,
            float localStart,
            float localEnd,
            float cornerRadius,
            int cornerSamples,
            float maxStep,
            List<Vector3> outPoints)
        {
            if (outPoints == null)
            {
                return;
            }

            outPoints.Clear();
            int count = railPoints?.Count ?? 0;
            if (count == 0)
            {
                return;
            }

            if (count == 1)
            {
                outPoints.Add(railPoints[0]);
                return;
            }

            float clampedStart = Mathf.Clamp(localStart, 0f, count - 1);
            float clampedEnd = Mathf.Clamp(localEnd, clampedStart, count - 1);
            float firstSegLen = Vector3.Distance(railPoints[0], railPoints[1]);
            float effectiveMaxStep = maxStep > DuplicateEpsilon
                ? maxStep
                : Mathf.Max(DuplicateEpsilon, firstSegLen * DefaultStepRatio);
            float safeCornerRadius = Mathf.Max(0f, cornerRadius);
            int safeCornerSamples = Mathf.Max(1, cornerSamples);

            List<Vector3> fullCurve = GetBuffer(ref _sliceCurveBuffer);
            List<float> vertexArcs = GetBuffer(ref _sliceVertexArcBuffer);

            Vector3 segmentStart = railPoints[0];
            fullCurve.Add(segmentStart);
            float runningLen = 0f;
            vertexArcs.Add(0f);

            const float EndCornerBlendSpan = 0.45f;
            for (int i = 1; i < count - 1; i++)
            {
                Vector3 prev = railPoints[i - 1];
                Vector3 curr = railPoints[i];
                Vector3 next = railPoints[i + 1];

                float headWeight = i == 1
                    ? SmoothStep01((1f - clampedStart) / EndCornerBlendSpan)
                    : 1f;
                float tailWeight = i == count - 2
                    ? SmoothStep01((clampedEnd - (count - 2)) / EndCornerBlendSpan)
                    : 1f;
                float effectiveRadius = safeCornerRadius * Mathf.Min(headWeight, tailWeight);

                if (TryComputeCornerArc(
                    prev,
                    curr,
                    next,
                    effectiveRadius,
                    out Vector3 tangentIn,
                    out Vector3 tangentOut,
                    out Vector3 arcCenter,
                    out float arcRadius,
                    out Vector3 dirIn,
                    out Vector3 dirOut,
                    out float arcAngle))
                {
                    int beforeStraight = fullCurve.Count;
                    AppendStraightSegment(segmentStart, tangentIn, effectiveMaxStep, fullCurve);
                    runningLen += AccumulateAppendedLength(fullCurve, beforeStraight);
                    float arcStartLen = runningLen;

                    int beforeArc = fullCurve.Count;
                    AppendArc(arcCenter, arcRadius, dirIn, dirOut, arcAngle, safeCornerSamples, fullCurve);
                    runningLen += AccumulateAppendedLength(fullCurve, beforeArc);
                    vertexArcs.Add(0.5f * (arcStartLen + runningLen));
                    segmentStart = tangentOut;
                }
                else
                {
                    int beforeStraight = fullCurve.Count;
                    AppendStraightSegment(segmentStart, curr, effectiveMaxStep, fullCurve);
                    runningLen += AccumulateAppendedLength(fullCurve, beforeStraight);
                    vertexArcs.Add(runningLen);
                    segmentStart = curr;
                }
            }

            int beforeFinal = fullCurve.Count;
            AppendStraightSegment(segmentStart, railPoints[count - 1], effectiveMaxStep, fullCurve);
            runningLen += AccumulateAppendedLength(fullCurve, beforeFinal);
            vertexArcs.Add(runningLen);

            if (fullCurve.Count < 2 || runningLen <= DuplicateEpsilon)
            {
                outPoints.Add(fullCurve[0]);
                return;
            }

            List<float> arcLengths = GetBuffer(ref _sliceArcBuffer);
            ComputeArcLengths(fullCurve, arcLengths);

            float sStart = MapParamToArc(vertexArcs, clampedStart);
            float sEnd = MapParamToArc(vertexArcs, clampedEnd);
            if (sEnd <= sStart + DuplicateEpsilon)
            {
                SamplePolyline(fullCurve, arcLengths, sStart, out Vector3 singlePt, out _, out _);
                outPoints.Add(singlePt);
                return;
            }

            float minPointGap = Mathf.Max(DuplicateEpsilon, effectiveMaxStep * 0.08f);
            SamplePolyline(fullCurve, arcLengths, sStart, out Vector3 startPt, out _, out _);
            SamplePolyline(fullCurve, arcLengths, sEnd, out Vector3 endPt, out _, out _);

            outPoints.Add(startPt);
            for (int i = 0; i < fullCurve.Count; i++)
            {
                float d = arcLengths[i];
                if (d <= sStart + minPointGap)
                {
                    continue;
                }

                if (d >= sEnd - minPointGap)
                {
                    break;
                }

                outPoints.Add(fullCurve[i]);
            }

            if ((endPt - outPoints[outPoints.Count - 1]).sqrMagnitude >= DuplicateEpsilonSqr)
            {
                outPoints.Add(endPt);
            }
        }

        /// <summary>
        /// Dựng đường Quadratic Bezier mượt qua trung điểm các đoạn lưới (chuẩn Gecko Out: bán kính bo tối đa 0.5 ô
        /// không bao giờ chạm tường kề) rồi lấy đúng <paramref name="sampleCount"/> điểm đều nhau dọc đoạn
        /// [<paramref name="localStart"/>..<paramref name="localEnd"/>] để dùng cho <c>pointsWorld</c> / <c>interpolatedPointsWorld</c>.
        /// </summary>
        public static void SampleSlicedBezierPath(
            IReadOnlyList<Vector3> railPoints,
            float localStart,
            float localEnd,
            int sampleCount,
            List<Vector3> outPoints)
        {
            if (outPoints == null)
            {
                return;
            }

            outPoints.Clear();
            int count = railPoints?.Count ?? 0;
            if (count == 0 || sampleCount <= 0)
            {
                return;
            }

            if (count == 1 || sampleCount == 1)
            {
                outPoints.Add(railPoints[0]);
                return;
            }

            float clampedStart = Mathf.Clamp(localStart, 0f, count - 1);
            float clampedEnd = Mathf.Clamp(localEnd, clampedStart, count - 1);

            List<Vector3> fullCurve = GetBuffer(ref _sliceCurveBuffer);
            List<float> vertexArcs = GetBuffer(ref _sliceVertexArcBuffer);

            Vector3 segmentStart = railPoints[0];
            fullCurve.Add(segmentStart);
            float runningLen = 0f;
            vertexArcs.Add(0f);

            const float EndCornerBlendSpan = 0.45f;
            const int BezierSubdivisions = 8;

            for (int i = 1; i < count - 1; i++)
            {
                Vector3 prev = railPoints[i - 1];
                Vector3 curr = railPoints[i];
                Vector3 next = railPoints[i + 1];

                float headWeight = i == 1
                    ? SmoothStep01((1f - clampedStart) / EndCornerBlendSpan)
                    : 1f;
                float tailWeight = i == count - 2
                    ? SmoothStep01((clampedEnd - (count - 2)) / EndCornerBlendSpan)
                    : 1f;
                float cornerFrac = 0.5f * Mathf.Min(headWeight, tailWeight);

                Vector3 inVec = prev - curr;
                Vector3 outVec = next - curr;
                float inLen = inVec.magnitude;
                float outLen = outVec.magnitude;
                bool isTurn = cornerFrac > 0.001f && inLen > DuplicateEpsilon && outLen > DuplicateEpsilon
                    && Vector3.Dot(inVec / inLen, outVec / outLen) > StraightCosThreshold;

                if (isTurn)
                {
                    Vector3 anchorIn = Vector3.Lerp(curr, prev, cornerFrac);
                    Vector3 anchorOut = Vector3.Lerp(curr, next, cornerFrac);

                    if ((anchorIn - segmentStart).sqrMagnitude >= DuplicateEpsilonSqr)
                    {
                        runningLen += Vector3.Distance(segmentStart, anchorIn);
                        fullCurve.Add(anchorIn);
                    }

                    float arcStartLen = runningLen;
                    Vector3 prevPt = anchorIn;
                    for (int s = 1; s <= BezierSubdivisions; s++)
                    {
                        float t = (float)s / BezierSubdivisions;
                        float u = 1f - t;
                        Vector3 pt = (u * u * anchorIn) + (2f * u * t * curr) + (t * t * anchorOut);
                        runningLen += Vector3.Distance(prevPt, pt);
                        fullCurve.Add(pt);
                        prevPt = pt;
                    }

                    vertexArcs.Add(0.5f * (arcStartLen + runningLen));
                    segmentStart = anchorOut;
                }
                else
                {
                    if ((curr - segmentStart).sqrMagnitude >= DuplicateEpsilonSqr)
                    {
                        runningLen += Vector3.Distance(segmentStart, curr);
                        fullCurve.Add(curr);
                    }

                    vertexArcs.Add(runningLen);
                    segmentStart = curr;
                }
            }

            Vector3 finalPt = railPoints[count - 1];
            if ((finalPt - segmentStart).sqrMagnitude >= DuplicateEpsilonSqr)
            {
                runningLen += Vector3.Distance(segmentStart, finalPt);
                fullCurve.Add(finalPt);
            }

            vertexArcs.Add(runningLen);

            if (fullCurve.Count < 2 || runningLen <= DuplicateEpsilon)
            {
                for (int i = 0; i < sampleCount; i++)
                {
                    outPoints.Add(fullCurve[0]);
                }

                return;
            }

            List<float> arcLengths = GetBuffer(ref _sliceArcBuffer);
            ComputeArcLengths(fullCurve, arcLengths);

            float sStart = MapParamToArc(vertexArcs, clampedStart);
            float sEnd = MapParamToArc(vertexArcs, clampedEnd);
            float span = Mathf.Max(0f, sEnd - sStart);

            for (int i = 0; i < sampleCount; i++)
            {
                float dist = sStart + (span * ((float)i / (sampleCount - 1)));
                SamplePolyline(fullCurve, arcLengths, dist, out Vector3 pt, out _, out _);
                outPoints.Add(pt);
            }
        }

        private static float AccumulateAppendedLength(List<Vector3> points, int startIndex)
        {
            float sum = 0f;
            int from = Mathf.Max(1, startIndex);
            for (int i = from; i < points.Count; i++)
            {
                sum += Vector3.Distance(points[i - 1], points[i]);
            }

            return sum;
        }

        private static float MapParamToArc(List<float> vertexArcs, float param)
        {
            int last = vertexArcs.Count - 1;
            if (last <= 0)
            {
                return 0f;
            }

            if (param <= 0f)
            {
                return vertexArcs[0];
            }

            if (param >= last)
            {
                return vertexArcs[last];
            }

            int idx = Mathf.FloorToInt(param);
            float frac = param - idx;
            return Mathf.Lerp(vertexArcs[idx], vertexArcs[idx + 1], frac);
        }

        private static List<T> GetBuffer<T>(ref List<T> buffer)
        {
            if (buffer == null)
            {
                buffer = new List<T>(64);
            }
            else
            {
                buffer.Clear();
            }

            return buffer;
        }

        /// <summary>
        /// Tính bán kính mặt cắt ống theo tỷ lệ quãng đường chuẩn hóa <paramref name="t01FromHead"/> (0 ở đầu, 1 ở chóp đuôi):
        /// đầu phình (0..0,12 bằng <paramref name="headRadius"/>, chuyển mượt về <paramref name="bodyRadius"/> tới 0,20),
        /// thân giữ <paramref name="bodyRadius"/> và 30% cuối thon dần về <paramref name="tailRadius"/> theo smoothstep.
        /// </summary>
        public static float RadiusProfile(float t01FromHead, float headRadius, float bodyRadius, float tailRadius)
        {
            float t = Mathf.Clamp01(t01FromHead);
            if (t <= HeadFlatEnd)
            {
                return headRadius;
            }

            if (t < NeckTransitionEnd)
            {
                float u = (t - HeadFlatEnd) / (NeckTransitionEnd - HeadFlatEnd);
                return Mathf.Lerp(headRadius, bodyRadius, SmoothStep01(u));
            }

            if (t <= TailTaperStart)
            {
                return bodyRadius;
            }

            float tailU = (t - TailTaperStart) / (1f - TailTaperStart);
            return Mathf.Lerp(bodyRadius, tailRadius, SmoothStep01(tailU));
        }

        /// <summary>
        /// Tính mảng độ dài tích lũy dọc theo đường gấp khúc <paramref name="points"/> vào <paramref name="outArcLengths"/>
        /// và trả về tổng chiều dài.
        /// </summary>
        public static float ComputeArcLengths(IReadOnlyList<Vector3> points, List<float> outArcLengths)
        {
            if (outArcLengths == null)
            {
                return 0f;
            }

            outArcLengths.Clear();
            if (points == null || points.Count == 0)
            {
                return 0f;
            }

            float total = 0f;
            outArcLengths.Add(0f);
            for (int i = 1; i < points.Count; i++)
            {
                total += Vector3.Distance(points[i - 1], points[i]);
                outArcLengths.Add(total);
            }

            return total;
        }

        /// <summary>
        /// Độ dài phần đầu đường tâm còn ở trên mặt: tính từ điểm đầu tới chỗ đường tâm lần đầu tụt thấp hơn
        /// (độ cao cao nhất - <paramref name="maxDrop"/>), nội suy trong đoạn đó. Dùng để đặt chân lên phần thân đã ra khỏi lỗ
        /// (đuôi còn chìm trong lỗ khay). Điểm đầu đã thấp (đầu đang chui vào lỗ) hoặc không tụt thì trả về tổng chiều dài.
        /// </summary>
        public static float SurfacePrefixLength(IReadOnlyList<Vector3> points, IReadOnlyList<float> arcLengths, float maxDrop)
        {
            if (points == null || arcLengths == null || points.Count == 0 || arcLengths.Count != points.Count)
            {
                return 0f;
            }

            float total = arcLengths[arcLengths.Count - 1];
            float topY = points[0].y;
            for (int i = 1; i < points.Count; i++)
            {
                if (points[i].y > topY)
                {
                    topY = points[i].y;
                }
            }

            float minY = topY - maxDrop;
            if (points[0].y < minY)
            {
                return total;
            }

            for (int i = 1; i < points.Count; i++)
            {
                float y1 = points[i].y;
                if (y1 >= minY)
                {
                    continue;
                }

                float y0 = points[i - 1].y;
                float f = y0 - y1 > 1e-6f ? Mathf.Clamp01((y0 - minY) / (y0 - y1)) : 0f;
                return Mathf.Lerp(arcLengths[i - 1], arcLengths[i], f);
            }

            return total;
        }

        /// <summary>
        /// Lấy mẫu vị trí, tiếp tuyến đơn vị (hướng từ đầu về đuôi trên mặt XZ) và tham số chuẩn hóa [0..1]
        /// tại quãng đường <paramref name="distance"/> dọc theo đường gấp khúc đã có độ dài tích lũy.
        /// </summary>
        public static void SamplePolyline(
            IReadOnlyList<Vector3> points,
            IReadOnlyList<float> arcLengths,
            float distance,
            out Vector3 position,
            out Vector3 tangent,
            out float normalizedT)
        {
            if (points == null || points.Count == 0 || arcLengths == null || arcLengths.Count != points.Count)
            {
                position = Vector3.zero;
                tangent = Vector3.forward;
                normalizedT = 0f;
                return;
            }

            int lastIdx = points.Count - 1;
            float totalLength = arcLengths[lastIdx];
            if (lastIdx == 0 || totalLength <= DuplicateEpsilon)
            {
                position = points[0];
                tangent = Vector3.forward;
                normalizedT = 0f;
                return;
            }

            float clampedDist = Mathf.Clamp(distance, 0f, totalLength);
            normalizedT = clampedDist / totalLength;

            int segEnd = lastIdx;
            for (int i = 1; i <= lastIdx; i++)
            {
                if (arcLengths[i] >= clampedDist)
                {
                    segEnd = i;
                    break;
                }
            }

            int segStart = segEnd - 1;
            float s0 = arcLengths[segStart];
            float s1 = arcLengths[segEnd];
            float segLen = s1 - s0;
            float localT = segLen > DuplicateEpsilon ? Mathf.Clamp01((clampedDist - s0) / segLen) : 0f;

            Vector3 p0 = points[segStart];
            Vector3 p1 = points[segEnd];
            position = Vector3.Lerp(p0, p1, localT);

            Vector3 dir = p1 - p0;
            dir.y = 0f;
            if (dir.sqrMagnitude > DuplicateEpsilonSqr)
            {
                tangent = dir.normalized;
            }
            else
            {
                tangent = ResolveFallbackTangent(points, segStart);
            }
        }

        private static bool TryComputeCornerArc(
            Vector3 prev,
            Vector3 corner,
            Vector3 next,
            float cornerRadius,
            out Vector3 tangentIn,
            out Vector3 tangentOut,
            out Vector3 arcCenter,
            out float arcRadius,
            out Vector3 dirIn,
            out Vector3 dirOut,
            out float arcAngle)
        {
            tangentIn = corner;
            tangentOut = corner;
            arcCenter = corner;
            arcRadius = 0f;
            dirIn = Vector3.zero;
            dirOut = Vector3.zero;
            arcAngle = 0f;

            if (cornerRadius <= DuplicateEpsilon)
            {
                return false;
            }

            Vector3 vIn = prev - corner;
            Vector3 vOut = next - corner;
            float lenIn = vIn.magnitude;
            float lenOut = vOut.magnitude;
            if (lenIn <= DuplicateEpsilon || lenOut <= DuplicateEpsilon)
            {
                return false;
            }

            Vector3 uIn = vIn / lenIn;
            Vector3 uOut = vOut / lenOut;
            float cosTheta = Mathf.Clamp(Vector3.Dot(uIn, uOut), -1f, 1f);

            // Đoạn thẳng (góc ~180°) hoặc gấp ngược hoàn toàn (góc ~0°): không bo cung.
            if (cosTheta <= StraightCosThreshold || cosTheta >= HairpinCosThreshold)
            {
                return false;
            }

            float halfAngle = 0.5f * Mathf.Acos(cosTheta);
            float tanHalf = Mathf.Tan(halfAngle);
            float sinHalf = Mathf.Sin(halfAngle);
            if (tanHalf <= DuplicateEpsilon || sinHalf <= DuplicateEpsilon)
            {
                return false;
            }

            // Giới hạn bán kính và khoảng cách tiếp điểm trong nửa độ dài hai đoạn kề để hai góc liền nhau không chồng lấn.
            float maxHalfSeg = 0.5f * Mathf.Min(lenIn, lenOut);
            float r = Mathf.Min(cornerRadius, maxHalfSeg);
            float tangentDist = r / tanHalf;
            if (tangentDist > maxHalfSeg)
            {
                tangentDist = maxHalfSeg;
                r = tangentDist * tanHalf;
            }

            if (r <= DuplicateEpsilon || tangentDist <= DuplicateEpsilon)
            {
                return false;
            }

            Vector3 bisector = uIn + uOut;
            float bisectorLen = bisector.magnitude;
            if (bisectorLen <= DuplicateEpsilon)
            {
                return false;
            }

            bisector /= bisectorLen;

            tangentIn = corner + (uIn * tangentDist);
            tangentOut = corner + (uOut * tangentDist);
            arcCenter = corner + (bisector * (r / sinHalf));
            arcRadius = r;

            dirIn = (tangentIn - arcCenter) / r;
            dirOut = (tangentOut - arcCenter) / r;
            float cosArc = Mathf.Clamp(Vector3.Dot(dirIn, dirOut), -1f, 1f);
            arcAngle = Mathf.Acos(cosArc);
            return arcAngle > DuplicateEpsilon;
        }

        private static void AppendStraightSegment(
            Vector3 from,
            Vector3 to,
            float maxStep,
            List<Vector3> outPoints)
        {
            float dist = Vector3.Distance(from, to);
            if (dist < DuplicateEpsilon)
            {
                return;
            }

            int steps = Mathf.Max(1, Mathf.CeilToInt(dist / maxStep));
            for (int s = 1; s <= steps; s++)
            {
                float t = (float)s / steps;
                outPoints.Add(Vector3.Lerp(from, to, t));
            }
        }

        private static void AppendArc(
            Vector3 center,
            float radius,
            Vector3 dirStart,
            Vector3 dirEnd,
            float angle,
            int samples,
            List<Vector3> outPoints)
        {
            float sinAngle = Mathf.Sin(angle);
            bool useSlerp = sinAngle > DuplicateEpsilon;

            // Bỏ qua k = 0 vì điểm tiếp xúc đầu đã được thêm bởi đoạn thẳng trước đó.
            for (int k = 1; k <= samples; k++)
            {
                float frac = (float)k / samples;
                Vector3 radial;
                if (useSlerp)
                {
                    float w0 = Mathf.Sin((1f - frac) * angle) / sinAngle;
                    float w1 = Mathf.Sin(frac * angle) / sinAngle;
                    radial = (dirStart * w0) + (dirEnd * w1);
                }
                else
                {
                    radial = Vector3.Lerp(dirStart, dirEnd, frac);
                }

                float mag = radial.magnitude;
                if (mag > DuplicateEpsilon)
                {
                    radial /= mag;
                }

                outPoints.Add(center + (radial * radius));
            }
        }

        private static Vector3 ResolveFallbackTangent(IReadOnlyList<Vector3> points, int index)
        {
            int count = points.Count;
            for (int i = index + 1; i < count; i++)
            {
                Vector3 d = points[i] - points[index];
                d.y = 0f;
                if (d.sqrMagnitude > DuplicateEpsilonSqr)
                {
                    return d.normalized;
                }
            }

            for (int i = index - 1; i >= 0; i--)
            {
                Vector3 d = points[index] - points[i];
                d.y = 0f;
                if (d.sqrMagnitude > DuplicateEpsilonSqr)
                {
                    return d.normalized;
                }
            }

            return Vector3.forward;
        }

        private static float SmoothStep01(float u)
        {
            float clamped = Mathf.Clamp01(u);
            return clamped * clamped * (3f - (2f * clamped));
        }

        private static List<Vector3> GetDedupBuffer()
        {
            if (_dedupBuffer == null)
            {
                _dedupBuffer = new List<Vector3>(64);
            }

            _dedupBuffer.Clear();
            return _dedupBuffer;
        }
    }
}
