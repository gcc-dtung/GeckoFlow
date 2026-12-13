using NUnit.Framework;
using UnityEngine;

namespace SnackyGo.Features.Gameplay.Tests
{
    /// <summary>Kiểm thử <see cref="ProceduralMeshes.FillSolidBlocks"/>: ô chặn kề nhau gộp thành 1 khối liền bao đủ các ô.</summary>
    public class SolidBlockMeshTests
    {
        private const float Cell = 1f;
        private const float Height = 0.45f;

        [Test]
        public void HaiOKeNhau_1KhoiBaoDuHaiO()
        {
            // Lưới 4 cột x 3 hàng, chặn 2 ô cạnh nhau ở hàng giữa (cột 1, 2): khối rộng 2 ô, cao 1 ô.
            var blocked = new bool[3, 4];
            blocked[1, 1] = true;
            blocked[1, 2] = true;
            Assert.AreEqual(1, ProceduralMeshes.ExtractWallContours(4, 3, Invert(blocked), Cell).Count);

            var mesh = new Mesh();
            ProceduralMeshes.FillSolidBlocks(mesh, 4, 3, blocked, Cell, Height, 0.14f, 0.25f, 0.35f);
            Assert.Greater(mesh.vertexCount, 0);
            Assert.Greater(mesh.triangles.Length, 0);
            Assert.AreEqual(2f, mesh.bounds.size.x, 1e-3f);
            Assert.AreEqual(1f, mesh.bounds.size.z, 1e-3f);
            Assert.AreEqual(Height, mesh.bounds.max.y, 1e-3f);
            Object.DestroyImmediate(mesh);
        }

        // ExtractWallContours coi ô "không chặn" là ô chơi được; đảo mặt nạ để lấy biên của chính các ô chặn.
        private static bool[,] Invert(bool[,] mask)
        {
            var result = new bool[mask.GetLength(0), mask.GetLength(1)];
            for (int r = 0; r < result.GetLength(0); r++)
            {
                for (int c = 0; c < result.GetLength(1); c++)
                {
                    result[r, c] = !mask[r, c];
                }
            }

            return result;
        }
    }
}
