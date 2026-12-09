using NUnit.Framework;
using UnityEngine;

namespace SnackyGo.Features.Gameplay.Tests
{
    /// <summary>
    /// Kiểm thử đơn vị cho bộ sinh mesh hình học bo tròn <see cref="ProceduralMeshes"/>:
    /// biên kích thước, tính hợp lệ của pháp tuyến / tam giác / màu đỉnh và lỗ rỗng giữa khung.
    /// </summary>
    public class ProceduralMeshesTests
    {
        private const float BoundsEpsilon = 1e-3f;
        private const float NormalEpsilon = 1e-3f;

        [Test]
        public void RoundedBox_KhongDayVaCoDay_BoundsKhopSizeVaSoDinhTrongGioiHan()
        {
            Vector3 size = new Vector3(1.4f, 0.55f, 0.9f);
            Mesh noBottom = ProceduralMeshes.RoundedBox(size, 0.22f, 3, false);
            Mesh withBottom = ProceduralMeshes.RoundedBox(size, 0.22f, 3, true);

            try
            {
                AssertValidMesh(noBottom);
                AssertValidMesh(withBottom);

                // Với cornerSegments = 3, số đỉnh phải <= 150 và bản bỏ đáy phải ít đỉnh hơn.
                Assert.LessOrEqual(noBottom.vertexCount, 150);
                Assert.LessOrEqual(withBottom.vertexCount, 150);
                Assert.Less(noBottom.vertexCount, withBottom.vertexCount);

                AssertBoxBounds(noBottom, size);
                AssertBoxBounds(withBottom, size);
            }
            finally
            {
                Object.DestroyImmediate(noBottom);
                Object.DestroyImmediate(withBottom);
            }
        }

        [Test]
        public void RoundedBox_BanKinhVuotNuaCanhNhoNhat_TuKepHopLe()
        {
            Vector3 size = new Vector3(1f, 0.12f, 1f);
            Mesh mesh = ProceduralMeshes.RoundedBox(size, 5f, 2, false);

            try
            {
                AssertValidMesh(mesh);
                AssertBoxBounds(mesh, size);
            }
            finally
            {
                Object.DestroyImmediate(mesh);
            }
        }

        [Test]
        public void Ring_BoundsKhopDuongKinhNgoaiVaHopLe()
        {
            const float OuterRadius = 0.46f;
            const float InnerRadius = 0.27f;
            const float Height = 0.16f;

            Mesh mesh = ProceduralMeshes.Ring(OuterRadius, InnerRadius, Height, 32, 6);

            try
            {
                AssertValidMesh(mesh);

                Bounds b = mesh.bounds;
                Assert.AreEqual(OuterRadius * 2f, b.size.x, BoundsEpsilon);
                Assert.AreEqual(OuterRadius * 2f, b.size.z, BoundsEpsilon);
                Assert.AreEqual(0f, b.center.x, BoundsEpsilon);
                Assert.AreEqual(0f, b.center.z, BoundsEpsilon);
                Assert.GreaterOrEqual(b.min.y, -BoundsEpsilon);
                Assert.LessOrEqual(b.max.y, Height + BoundsEpsilon);
            }
            finally
            {
                Object.DestroyImmediate(mesh);
            }
        }

        [Test]
        public void Disc_BoundsKhopBanKinhVaPhapTuyenHuongLen()
        {
            const float Radius = 0.3f;
            const float Y = 0.02f;

            Mesh mesh = ProceduralMeshes.Disc(Radius, 32, Y);

            try
            {
                AssertValidMesh(mesh);

                Bounds b = mesh.bounds;
                Assert.AreEqual(Radius * 2f, b.size.x, BoundsEpsilon);
                Assert.AreEqual(Radius * 2f, b.size.z, BoundsEpsilon);
                Assert.AreEqual(Y, b.center.y, BoundsEpsilon);

                Vector3[] normals = mesh.normals;
                for (int i = 0; i < normals.Length; i++)
                {
                    Assert.AreEqual(0f, normals[i].x, NormalEpsilon);
                    Assert.AreEqual(1f, normals[i].y, NormalEpsilon);
                    Assert.AreEqual(0f, normals[i].z, NormalEpsilon);
                }
            }
            finally
            {
                Object.DestroyImmediate(mesh);
            }
        }

        [Test]
        public void RoundedRectFrame_CoLoRongGiuaVaBoundsKhopOuterSize()
        {
            // Trường hợp 1: cornerRadius <= border -> lỗ trong hình chữ nhật chuẩn.
            Vector2 outer1 = new Vector2(10f, 6f);
            const float Border1 = 0.5f;
            const float CornerRadius1 = 0.4f;
            const float Height = 0.22f;

            Mesh frame1 = ProceduralMeshes.RoundedRectFrame(outer1, Border1, CornerRadius1, Height, 4);

            // Trường hợp 2: cornerRadius > border (giống khung tranh thực tế) -> lỗ trong bo góc đồng tâm.
            Vector2 outer2 = new Vector2(12.3f, 8.25f);
            const float Border2 = 0.25f;
            const float CornerRadius2 = 0.45f;

            Mesh frame2 = ProceduralMeshes.RoundedRectFrame(outer2, Border2, CornerRadius2, Height, 4);

            try
            {
                AssertValidMesh(frame1);
                AssertBoxBounds(frame1, new Vector3(outer1.x, Height, outer1.y));

                float innerHalfX1 = (outer1.x * 0.5f) - Border1;
                float innerHalfZ1 = (outer1.y * 0.5f) - Border1;
                Vector3[] verts1 = frame1.vertices;
                for (int i = 0; i < verts1.Length; i++)
                {
                    bool insideHole = Mathf.Abs(verts1[i].x) < (innerHalfX1 - BoundsEpsilon)
                        && Mathf.Abs(verts1[i].z) < (innerHalfZ1 - BoundsEpsilon);
                    Assert.IsFalse(insideHole, $"Đỉnh {i} ({verts1[i]}) lọt vào lỗ giữa của khung.");
                }

                AssertValidMesh(frame2);
                AssertBoxBounds(frame2, new Vector3(outer2.x, Height, outer2.y));

                float innerHalfX2 = (outer2.x * 0.5f) - Border2;
                float innerHalfZ2 = (outer2.y * 0.5f) - Border2;
                float innerRadius2 = CornerRadius2 - Border2;
                Vector3[] verts2 = frame2.vertices;
                for (int i = 0; i < verts2.Length; i++)
                {
                    float sd = SignedDistanceRoundedRect(verts2[i].x, verts2[i].z, innerHalfX2, innerHalfZ2, innerRadius2);
                    Assert.GreaterOrEqual(sd, -BoundsEpsilon, $"Đỉnh {i} ({verts2[i]}) lọt vào lỗ bo góc của khung.");
                }
            }
            finally
            {
                Object.DestroyImmediate(frame1);
                Object.DestroyImmediate(frame2);
            }
        }

        [Test]
        public void PixeloraArchWall_PhuHaiBenVaDinh_LoHoTranhSachVaHopLe()
        {
            Vector2 inner = new Vector2(8f, 6f);
            const float SideWidth = 4f;
            const float TopHeight = 5f;
            const float InnerRadius = 0.14f;
            const float BottomRadius = 0.35f;
            const float Height = 0.34f;

            Mesh mesh = new Mesh { name = "Test_PixeloraArchWall" };
            ProceduralMeshes.FillPixeloraArchWall(
                mesh, inner, SideWidth, TopHeight, InnerRadius, BottomRadius, Height, 8);

            try
            {
                AssertValidMesh(mesh);

                Bounds b = mesh.bounds;
                Assert.AreEqual(inner.x + (SideWidth * 2f), b.size.x, BoundsEpsilon, "size.x");
                Assert.AreEqual(Height, b.size.y, BoundsEpsilon, "size.y");
                Assert.AreEqual(inner.y + TopHeight, b.size.z, BoundsEpsilon, "size.z");
                Assert.AreEqual(0f, b.min.y, BoundsEpsilon, "min.y");
                Assert.AreEqual(-inner.y * 0.5f, b.min.z, BoundsEpsilon, "Cạnh đáy mở đúng tại -inner.y/2");
                Assert.AreEqual((inner.y * 0.5f) + TopHeight, b.max.z, BoundsEpsilon, "Cạnh trên phủ đủ TopHeight");

                float halfInnerX = inner.x * 0.5f;
                float halfInnerZ = inner.y * 0.5f;
                Vector3[] verts = mesh.vertices;
                for (int i = 0; i < verts.Length; i++)
                {
                    bool insidePit = Mathf.Abs(verts[i].x) < (halfInnerX - BoundsEpsilon)
                        && verts[i].z < (halfInnerZ - InnerRadius - BoundsEpsilon);
                    Assert.IsFalse(insidePit, $"Đỉnh {i} ({verts[i]}) chắn vào vùng hố tranh.");
                }
            }
            finally
            {
                Object.DestroyImmediate(mesh);
            }
        }

        [Test]
        public void OpenBottomUFrame_MoDayVaBoundsHopLe()
        {
            Vector2 inner = new Vector2(8f, 6f);
            const float Border = 0.25f;
            const float InnerRadius = 0.08f;
            const float Height = 0.3f;

            Mesh mesh = new Mesh { name = "Test_OpenBottomUFrame" };
            ProceduralMeshes.FillOpenBottomUFrame(mesh, inner, Border, InnerRadius, Height, 6);

            try
            {
                AssertValidMesh(mesh);

                Bounds b = mesh.bounds;
                Assert.AreEqual(inner.x + (Border * 2f), b.size.x, BoundsEpsilon, "size.x");
                Assert.AreEqual(Height, b.size.y, BoundsEpsilon, "size.y");
                Assert.AreEqual(inner.y + Border, b.size.z, BoundsEpsilon, "size.z");
                Assert.AreEqual(0f, b.min.y, BoundsEpsilon, "min.y");
                Assert.AreEqual(-inner.y * 0.5f, b.min.z, BoundsEpsilon, "Cạnh đáy phải mở đúng tại -inner.y/2");
                Assert.AreEqual((inner.y * 0.5f) + Border, b.max.z, BoundsEpsilon, "Cạnh trên có tường dày Border");

                // Không có đỉnh nào lọt vào vùng hở bên trong lòng tranh.
                float halfInnerX = inner.x * 0.5f;
                float halfInnerZ = inner.y * 0.5f;
                Vector3[] verts = mesh.vertices;
                for (int i = 0; i < verts.Length; i++)
                {
                    bool insideOpenBottom = Mathf.Abs(verts[i].x) < (halfInnerX - BoundsEpsilon)
                        && verts[i].z < (halfInnerZ - InnerRadius - BoundsEpsilon);
                    Assert.IsFalse(insideOpenBottom, $"Đỉnh {i} ({verts[i]}) chắn vào lòng mở của tường chữ U.");
                }
            }
            finally
            {
                Object.DestroyImmediate(mesh);
            }
        }

        [Test]
        public void RoundedRectPlate_BoundsKhopSizeVaHopLe()
        {
            Vector2 size = new Vector2(12.3f, 2f);
            const float Height = 0.06f;

            Mesh plate = ProceduralMeshes.RoundedRectPlate(size, 0.45f, Height, 4);

            try
            {
                AssertValidMesh(plate);
                AssertBoxBounds(plate, new Vector3(size.x, Height, size.y));
            }
            finally
            {
                Object.DestroyImmediate(plate);
            }
        }

        private static void AssertBoxBounds(Mesh mesh, Vector3 expectedSize)
        {
            Bounds b = mesh.bounds;
            Assert.AreEqual(expectedSize.x, b.size.x, BoundsEpsilon, "bounds.size.x");
            Assert.AreEqual(expectedSize.y, b.size.y, BoundsEpsilon, "bounds.size.y");
            Assert.AreEqual(expectedSize.z, b.size.z, BoundsEpsilon, "bounds.size.z");
            Assert.AreEqual(0f, b.center.x, BoundsEpsilon, "bounds.center.x");
            Assert.AreEqual(0f, b.center.z, BoundsEpsilon, "bounds.center.z");
            Assert.AreEqual(0f, b.min.y, BoundsEpsilon, "bounds.min.y");
        }

        private static void AssertValidMesh(Mesh mesh)
        {
            Assert.IsNotNull(mesh);
            Assert.IsFalse(string.IsNullOrEmpty(mesh.name));

            int vertexCount = mesh.vertexCount;
            Assert.Greater(vertexCount, 0);

            Vector3[] vertices = mesh.vertices;
            Vector3[] normals = mesh.normals;
            Vector2[] uvs = mesh.uv;
            Color[] colors = mesh.colors;
            int[] triangles = mesh.triangles;

            Assert.AreEqual(vertexCount, normals.Length);
            Assert.AreEqual(vertexCount, uvs.Length);
            Assert.AreEqual(vertexCount, colors.Length);

            for (int i = 0; i < vertexCount; i++)
            {
                AssertFiniteVector3(vertices[i], "vertex", i);
                AssertFiniteVector3(normals[i], "normal", i);
                Assert.AreEqual(1f, normals[i].magnitude, NormalEpsilon, $"Normal {i} không đơn vị.");

                Assert.IsFalse(float.IsNaN(uvs[i].x) || float.IsInfinity(uvs[i].x));
                Assert.IsFalse(float.IsNaN(uvs[i].y) || float.IsInfinity(uvs[i].y));

                Assert.AreEqual(1f, colors[i].r, NormalEpsilon);
                Assert.AreEqual(1f, colors[i].g, NormalEpsilon);
                Assert.AreEqual(1f, colors[i].b, NormalEpsilon);
                Assert.AreEqual(1f, colors[i].a, NormalEpsilon);
            }

            Assert.Greater(triangles.Length, 0);
            Assert.AreEqual(0, triangles.Length % 3, "Số index tam giác phải chia hết cho 3.");

            for (int i = 0; i < triangles.Length; i++)
            {
                Assert.GreaterOrEqual(triangles[i], 0);
                Assert.Less(triangles[i], vertexCount);
            }
        }

        private static void AssertFiniteVector3(Vector3 v, string label, int index)
        {
            Assert.IsFalse(float.IsNaN(v.x) || float.IsInfinity(v.x), $"{label}[{index}].x không hợp lệ");
            Assert.IsFalse(float.IsNaN(v.y) || float.IsInfinity(v.y), $"{label}[{index}].y không hợp lệ");
            Assert.IsFalse(float.IsNaN(v.z) || float.IsInfinity(v.z), $"{label}[{index}].z không hợp lệ");
        }

        private static float SignedDistanceRoundedRect(float x, float z, float halfX, float halfZ, float radius)
        {
            float qx = Mathf.Abs(x) - (halfX - radius);
            float qz = Mathf.Abs(z) - (halfZ - radius);
            float outside = new Vector2(Mathf.Max(qx, 0f), Mathf.Max(qz, 0f)).magnitude;
            float inside = Mathf.Min(Mathf.Max(qx, qz), 0f);
            return outside + inside - radius;
        }
    }
}
