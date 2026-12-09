using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

namespace SnackyGo.Features.Gameplay.Tests
{
    /// <summary>
    /// Kiểm thử đơn vị cho <see cref="GeckoSkinMath"/>: đường thẳng, góc rẽ chữ L bo cung tròn,
    /// xử lý khớp trùng không sinh NaN và biên dạng bán kính thân/đuôi.
    /// </summary>
    public class GeckoSkinMathTests
    {
        private const float Epsilon = 1e-4f;

        [Test]
        public void BuildCenterline_DuongThang_GiuNguyenThangVaBuocMauHopLe()
        {
            List<Vector3> joints = new List<Vector3>
            {
                new Vector3(0f, 0.32f, 0f),
                new Vector3(1f, 0.32f, 0f),
                new Vector3(2f, 0.32f, 0f),
                new Vector3(3f, 0.32f, 0f),
            };
            List<Vector3> result = new List<Vector3>();

            GeckoSkinMath.BuildCenterline(joints, 0.42f, 6, result);

            Assert.Greater(result.Count, 4);
            AssertVectorApprox(joints[0], result[0]);
            AssertVectorApprox(joints[joints.Count - 1], result[result.Count - 1]);

            for (int i = 0; i < result.Count; i++)
            {
                AssertFinite(result[i]);
                Assert.AreEqual(0.32f, result[i].y, Epsilon, "Tọa độ Y phải giữ nguyên");
                Assert.AreEqual(0f, result[i].z, Epsilon, "Điểm phải nằm thẳng trên trục X");

                if (i > 0)
                {
                    Assert.Greater(result[i].x, result[i - 1].x, "Điểm phải tăng đơn điệu dọc đoạn thẳng");
                    float step = Vector3.Distance(result[i - 1], result[i]);
                    Assert.LessOrEqual(step, 0.25f + Epsilon, "Khoảng cách mẫu vượt 0,25 lần đoạn đầu");
                }
            }
        }

        [Test]
        public void BuildCenterline_ChuL90Do_CoDiemTiepXucCachGocDungCornerRadiusVaCungTronChinhXac()
        {
            const float cornerRadius = 0.42f;
            Vector3 corner = new Vector3(1f, 0f, 0f);
            List<Vector3> joints = new List<Vector3>
            {
                new Vector3(0f, 0f, 0f),
                corner,
                new Vector3(1f, 0f, 1f),
            };
            List<Vector3> result = new List<Vector3>();

            GeckoSkinMath.BuildCenterline(joints, cornerRadius, 6, result);

            Assert.Greater(result.Count, 6);
            AssertVectorApprox(joints[0], result[0]);
            AssertVectorApprox(joints[2], result[result.Count - 1]);

            Vector3 expectedTangentIn = new Vector3(1f - cornerRadius, 0f, 0f);
            Vector3 expectedTangentOut = new Vector3(1f, 0f, cornerRadius);
            Vector3 expectedArcCenter = new Vector3(1f - cornerRadius, 0f, cornerRadius);

            int inIndex = FindNearestIndex(result, expectedTangentIn);
            int outIndex = FindNearestIndex(result, expectedTangentOut);

            AssertVectorApprox(expectedTangentIn, result[inIndex]);
            AssertVectorApprox(expectedTangentOut, result[outIndex]);
            Assert.AreEqual(cornerRadius, Vector3.Distance(result[inIndex], corner), Epsilon);
            Assert.AreEqual(cornerRadius, Vector3.Distance(result[outIndex], corner), Epsilon);
            Assert.AreEqual(6, outIndex - inIndex, "Số đoạn lấy mẫu trên cung tròn phải khớp cornerSamples");

            // Mọi điểm trên cung bo đều cách tâm cung đúng bằng cornerRadius.
            for (int i = inIndex; i <= outIndex; i++)
            {
                AssertFinite(result[i]);
                float distToCenter = Vector3.Distance(result[i], expectedArcCenter);
                Assert.AreEqual(cornerRadius, distToCenter, Epsilon, $"Điểm cung thứ {i} lệch bán kính");
            }
        }

        [Test]
        public void BuildCenterline_CornerRadiusLonHonNuaDoanKe_GioiHanBangNuaDoanKe()
        {
            Vector3 corner = new Vector3(1f, 0f, 0f);
            List<Vector3> joints = new List<Vector3>
            {
                new Vector3(0f, 0f, 0f),
                corner,
                new Vector3(1f, 0f, 1f),
            };
            List<Vector3> result = new List<Vector3>();

            GeckoSkinMath.BuildCenterline(joints, 0.85f, 4, result);

            Vector3 expectedTangentIn = new Vector3(0.5f, 0f, 0f);
            Vector3 expectedTangentOut = new Vector3(1f, 0f, 0.5f);
            int inIndex = FindNearestIndex(result, expectedTangentIn);
            int outIndex = FindNearestIndex(result, expectedTangentOut);

            AssertVectorApprox(expectedTangentIn, result[inIndex]);
            AssertVectorApprox(expectedTangentOut, result[outIndex]);
            Assert.AreEqual(0.5f, Vector3.Distance(result[inIndex], corner), Epsilon);
            Assert.AreEqual(0.5f, Vector3.Distance(result[outIndex], corner), Epsilon);
        }

        [Test]
        public void BuildCenterline_KhopTrungNhau_KhongTaoNaNVaBoQuaKhopTrung()
        {
            List<Vector3> joints = new List<Vector3>
            {
                new Vector3(0f, 0f, 0f),
                new Vector3(0f, 0f, 0f),
                new Vector3(0.00001f, 0f, 0f),
                new Vector3(1f, 0f, 0f),
                new Vector3(1f, 0f, 0f),
                new Vector3(1f, 0f, 1f),
                new Vector3(1f, 0f, 1f),
            };
            List<Vector3> result = new List<Vector3>();

            GeckoSkinMath.BuildCenterline(joints, 0.42f, 6, result);

            Assert.Greater(result.Count, 2);
            for (int i = 0; i < result.Count; i++)
            {
                AssertFinite(result[i]);
            }

            // Toàn bộ khớp trùng nhau thành 1 điểm duy nhất vẫn hợp lệ và không NaN.
            List<Vector3> allSame = new List<Vector3>
            {
                new Vector3(2f, 0f, -3f),
                new Vector3(2f, 0f, -3f),
                new Vector3(2f, 0f, -3f),
            };
            GeckoSkinMath.BuildCenterline(allSame, 0.42f, 6, result);

            Assert.AreEqual(1, result.Count);
            AssertFinite(result[0]);
            AssertVectorApprox(allSame[0], result[0]);

            // Khớp quay ngược 180° (hairpin) không sinh NaN.
            List<Vector3> hairpin = new List<Vector3>
            {
                new Vector3(0f, 0f, 0f),
                new Vector3(1f, 0f, 0f),
                new Vector3(0f, 0f, 0f),
            };
            GeckoSkinMath.BuildCenterline(hairpin, 0.42f, 6, result);
            Assert.Greater(result.Count, 2);
            for (int i = 0; i < result.Count; i++)
            {
                AssertFinite(result[i]);
            }
        }

        [Test]
        public void RadiusProfile_DauPhinhThanDeuVaDonDieuGiamODoanDuoi()
        {
            const float headR = 0.44f;
            const float bodyR = 0.34f;
            const float tailR = 0.06f;

            // Đoạn đầu 0..0.12 giữ headRadius.
            Assert.AreEqual(headR, GeckoSkinMath.RadiusProfile(0f, headR, bodyR, tailR), Epsilon);
            Assert.AreEqual(headR, GeckoSkinMath.RadiusProfile(0.06f, headR, bodyR, tailR), Epsilon);
            Assert.AreEqual(headR, GeckoSkinMath.RadiusProfile(0.12f, headR, bodyR, tailR), Epsilon);

            // Chuyển mượt từ đầu về thân trong (0.12..0.20).
            float neckMid = GeckoSkinMath.RadiusProfile(0.16f, headR, bodyR, tailR);
            Assert.Less(neckMid, headR);
            Assert.Greater(neckMid, bodyR);

            // Đoạn thân 0.20..0.70 giữ bodyRadius.
            Assert.AreEqual(bodyR, GeckoSkinMath.RadiusProfile(0.20f, headR, bodyR, tailR), Epsilon);
            Assert.AreEqual(bodyR, GeckoSkinMath.RadiusProfile(0.45f, headR, bodyR, tailR), Epsilon);
            Assert.AreEqual(bodyR, GeckoSkinMath.RadiusProfile(0.70f, headR, bodyR, tailR), Epsilon);

            // 30% cuối (0.70..1.00) giảm đơn điệu chặt về tailRadius.
            float prev = GeckoSkinMath.RadiusProfile(0.70f, headR, bodyR, tailR);
            const int samples = 30;
            for (int i = 1; i <= samples; i++)
            {
                float t = 0.70f + (0.30f * ((float)i / samples));
                float curr = GeckoSkinMath.RadiusProfile(t, headR, bodyR, tailR);
                Assert.Less(curr, prev, $"Bán kính không giảm đơn điệu tại t = {t:F3}");
                prev = curr;
            }

            Assert.AreEqual(tailR, GeckoSkinMath.RadiusProfile(1f, headR, bodyR, tailR), Epsilon);

            // Giá trị ngoài biên [0..1] được kẹp an toàn.
            Assert.AreEqual(headR, GeckoSkinMath.RadiusProfile(-0.5f, headR, bodyR, tailR), Epsilon);
            Assert.AreEqual(tailR, GeckoSkinMath.RadiusProfile(1.5f, headR, bodyR, tailR), Epsilon);
        }

        [Test]
        public void SamplePolyline_LayMauViTriVaTiepTuyenChinhXac()
        {
            List<Vector3> points = new List<Vector3>
            {
                new Vector3(0f, 0f, 0f),
                new Vector3(2f, 0f, 0f),
                new Vector3(2f, 0f, 2f),
            };
            List<float> arcLengths = new List<float>();
            float total = GeckoSkinMath.ComputeArcLengths(points, arcLengths);

            Assert.AreEqual(4f, total, Epsilon);

            GeckoSkinMath.SamplePolyline(points, arcLengths, 1f, out Vector3 p1, out Vector3 t1, out float u1);
            AssertVectorApprox(new Vector3(1f, 0f, 0f), p1);
            AssertVectorApprox(Vector3.right, t1);
            Assert.AreEqual(0.25f, u1, Epsilon);

            GeckoSkinMath.SamplePolyline(points, arcLengths, 3f, out Vector3 p2, out Vector3 t2, out float u2);
            AssertVectorApprox(new Vector3(2f, 0f, 1f), p2);
            AssertVectorApprox(Vector3.forward, t2);
            Assert.AreEqual(0.75f, u2, Epsilon);
        }

        private static int FindNearestIndex(IReadOnlyList<Vector3> points, Vector3 target)
        {
            int bestIndex = 0;
            float bestDistSqr = float.MaxValue;
            for (int i = 0; i < points.Count; i++)
            {
                float d = (points[i] - target).sqrMagnitude;
                if (d < bestDistSqr)
                {
                    bestDistSqr = d;
                    bestIndex = i;
                }
            }

            return bestIndex;
        }

        private static void AssertVectorApprox(Vector3 expected, Vector3 actual)
        {
            Assert.AreEqual(expected.x, actual.x, Epsilon, $"X lệch: expected {expected}, actual {actual}");
            Assert.AreEqual(expected.y, actual.y, Epsilon, $"Y lệch: expected {expected}, actual {actual}");
            Assert.AreEqual(expected.z, actual.z, Epsilon, $"Z lệch: expected {expected}, actual {actual}");
        }

        private static void AssertFinite(Vector3 v)
        {
            Assert.IsFalse(float.IsNaN(v.x) || float.IsInfinity(v.x), $"X không hữu hạn: {v}");
            Assert.IsFalse(float.IsNaN(v.y) || float.IsInfinity(v.y), $"Y không hữu hạn: {v}");
            Assert.IsFalse(float.IsNaN(v.z) || float.IsInfinity(v.z), $"Z không hữu hạn: {v}");
        }
    }
}
