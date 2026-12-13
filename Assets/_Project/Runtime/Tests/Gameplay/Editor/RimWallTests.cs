using NUnit.Framework;
using UnityEngine;

namespace SnackyGo.Features.Gameplay.Tests
{
    /// <summary>
    /// Kiểm thử <see cref="ProceduralMeshes.ExtractWallContours"/> / <see cref="ProceduralMeshes.FillRimWall"/> (tường bảng kiểu HoleOut):
    /// bảng chữ nhật cho 1 đường viền 4 góc và mesh tường nằm ngoài lưới ô.
    /// </summary>
    public class RimWallTests
    {
        private const float Cell = 1.24f;
        private const int Cols = 4;
        private const int Rows = 3;

        [Test]
        public void Contours_BangChuNhat_1DuongVien4Goc()
        {
            var contours = ProceduralMeshes.ExtractWallContours(Cols, Rows, null, Cell);
            Assert.AreEqual(1, contours.Count);
            Assert.AreEqual(4, contours[0].Count);
        }

        [Test]
        public void FillRimWall_BangChuNhat_CoDinhVaMoiDinhNamNgoaiLuoi()
        {
            var mesh = new Mesh();
            ProceduralMeshes.FillRimWall(mesh, Cols, Rows, null, Cell, 0.37f, 0.30f, -0.025f, 0.065f, 0.44f);
            Assert.Greater(mesh.vertexCount, 0);

            float halfW = Cols * Cell * 0.5f;
            float halfH = Rows * Cell * 0.5f;
            foreach (Vector3 v in mesh.vertices)
            {
                bool strictlyInside = Mathf.Abs(v.x) < halfW - 1e-3f && Mathf.Abs(v.z) < halfH - 1e-3f;
                Assert.IsFalse(strictlyInside, $"đỉnh {v} nằm trong lưới ô");
            }

            Assert.AreEqual(0.30f, mesh.bounds.max.y, 1e-3f);
            Object.DestroyImmediate(mesh);
        }
    }
}
