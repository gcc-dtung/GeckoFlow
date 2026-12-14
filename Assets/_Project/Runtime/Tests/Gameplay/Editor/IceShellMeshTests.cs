using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

namespace SnackyGo.Features.Gameplay.Tests
{
    public sealed class IceShellMeshTests
    {
        // Diện tích bị bo đi ở mỗi góc lồi: hình vuông R x R trừ cung phần tư xấp xỉ bằng CornerSteps đoạn.
        private static readonly float CornerLoss = IceShellMesh.CornerRadius * IceShellMesh.CornerRadius
            * (1f - IceShellMesh.CornerSteps * 0.5f * Mathf.Sin(Mathf.PI * 0.5f / IceShellMesh.CornerSteps));

        [Test]
        public void SingleCell_HasClosedRoundedShell()
        {
            List<Vector3> vertices = CheckShell(new[] { new Cell(2, 4) }, 0.8464f - 4 * CornerLoss);
            foreach (Vector3 v in vertices)
            {
                Assert.That(Mathf.Abs(v.x) > 0.4f && Mathf.Abs(v.z) > 0.4f, Is.False, "Góc ngoài phải được bo tròn");
            }
        }

        [Test]
        public void Straight_WeldsCellBoundaries()
        {
            CheckShell(new[] { new Cell(1, 0), new Cell(2, 0), new Cell(3, 0) }, 2.6864f - 4 * CornerLoss);
        }

        [Test]
        public void Elbow_HasOneClosedShell()
        {
            CheckShell(new[] { new Cell(2, 1), new Cell(1, 1), new Cell(1, 2) }, 2.6864f - 5 * CornerLoss);
        }

        [Test]
        public void TouchingArms_MergeWithoutOverlappingFaces()
        {
            CheckShell(new[]
            {
                new Cell(0, 0), new Cell(1, 0), new Cell(2, 0),
                new Cell(2, 1), new Cell(1, 1), new Cell(0, 1),
            }, 5.6064f - 4 * CornerLoss);
        }

        private static List<Vector3> CheckShell(Cell[] cells, float expectedFootprint)
        {
            var vertices = new List<Vector3>();
            var normals = new List<Vector3>();
            var uv = new List<Vector2>();
            var outward = new List<Vector2>();
            var triangles = new List<int>();
            IceShellMesh.Build(cells, 0f, 0.5f, vertices, normals, uv, outward, triangles);

            var edgeUses = new Dictionary<(int, int), int>();
            var adjacent = new List<int>[vertices.Count];
            for (int i = 0; i < adjacent.Length; i++)
            {
                adjacent[i] = new List<int>();
            }

            void AddEdge(int a, int b)
            {
                var edge = a < b ? (a, b) : (b, a);
                edgeUses.TryGetValue(edge, out int count);
                edgeUses[edge] = count + 1;
                adjacent[a].Add(b);
                adjacent[b].Add(a);
            }

            float footprint = 0f;
            float volume = 0f;
            for (int i = 0; i < triangles.Count; i += 3)
            {
                int a = triangles[i];
                int b = triangles[i + 1];
                int c = triangles[i + 2];
                AddEdge(a, b);
                AddEdge(b, c);
                AddEdge(c, a);
                Vector3 normal = Vector3.Cross(vertices[b] - vertices[a], vertices[c] - vertices[a]);
                Assert.That(normal.sqrMagnitude, Is.GreaterThan(0.00000001f));
                volume += Vector3.Dot(vertices[a], Vector3.Cross(vertices[b], vertices[c])) / 6f;
                if (normal.y > 0f)
                {
                    footprint += normal.y * 0.5f;
                }
            }

            foreach (int count in edgeUses.Values)
            {
                Assert.That(count, Is.EqualTo(2));
            }

            var visited = new HashSet<int> { 0 };
            var pending = new Queue<int>();
            pending.Enqueue(0);
            while (pending.Count > 0)
            {
                foreach (int neighbor in adjacent[pending.Dequeue()])
                {
                    if (visited.Add(neighbor))
                    {
                        pending.Enqueue(neighbor);
                    }
                }
            }

            // Mặt hướng lên phủ đúng một lớp lên dáng vỏ (đã bo góc), vỏ kín và quay mặt ra ngoài.
            Assert.That(footprint, Is.EqualTo(expectedFootprint).Within(0.005f));
            Assert.That(volume, Is.GreaterThan(0f));
            Assert.That(visited.Count, Is.EqualTo(vertices.Count));
            float highest = float.MinValue;
            foreach (Vector3 v in vertices)
            {
                Assert.That(v.y, Is.InRange(0f, 0.5f + IceShellMesh.Dome + 0.0001f));
                highest = Mathf.Max(highest, v.y);
            }

            Assert.That(highest, Is.EqualTo(0.5f + IceShellMesh.Dome).Within(0.0001f), "Mái phải phồng ở giữa ô");
            return vertices;
        }
    }
}
