using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

namespace SnackyGo.Features.Gameplay.Tests
{
    public sealed class IceShellMeshTests
    {
        [Test]
        public void SingleCell_HasClosedBeveledSquare()
        {
            CheckShell(new[] { new Cell(2, 4) }, 16, 28, 0.733f);
        }

        [Test]
        public void Straight_WeldsCellBoundaries()
        {
            CheckShell(new[] { new Cell(1, 0), new Cell(2, 0), new Cell(3, 0) }, 64, 124, 2.445f);
        }

        [Test]
        public void Elbow_HasOneClosedShell()
        {
            CheckShell(new[] { new Cell(2, 1), new Cell(1, 1), new Cell(1, 2) }, 64, 124, 2.445f);
        }

        [Test]
        public void TouchingArms_MergeWithoutOverlappingFaces()
        {
            CheckShell(new[]
            {
                new Cell(0, 0), new Cell(1, 0), new Cell(2, 0),
                new Cell(2, 1), new Cell(1, 1), new Cell(0, 1),
            }, 124, 244, 5.301f);
        }

        private static void CheckShell(Cell[] cells, int expectedVertices, int expectedTriangles, float expectedRoofArea)
        {
            var vertices = new List<Vector3>();
            var normals = new List<Vector3>();
            var uv = new List<Vector2>();
            var outward = new List<Vector2>();
            var triangles = new List<int>();
            IceShellMesh.Build(cells, 0f, 0.5f, vertices, normals, uv, outward, triangles);

            Assert.That(vertices.Count, Is.EqualTo(expectedVertices));
            Assert.That(triangles.Count, Is.EqualTo(expectedTriangles * 3));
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

            float roofArea = 0f;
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
                if (vertices[a].y == 0.5f && vertices[b].y == 0.5f && vertices[c].y == 0.5f)
                {
                    Assert.That(normal.y, Is.GreaterThan(0f));
                    roofArea += normal.y * 0.5f;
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

            // Phần mái dùng các miếng rời nhau trên mặt phẳng, với hướng mặt cùng chiều.
            Assert.That(roofArea, Is.EqualTo(expectedRoofArea).Within(0.025f));
            Assert.That(visited.Count, Is.EqualTo(vertices.Count));
        }
    }
}
