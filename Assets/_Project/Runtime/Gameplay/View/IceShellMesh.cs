using System.Collections.Generic;
using UnityEngine;

namespace SnackyGo.Features.Gameplay
{
    /// <summary>Dựng vỏ băng kín theo hợp các ô, với tọa độ tính theo ô và gốc tại đầu.</summary>
    public static class IceShellMesh
    {
        private const float Bevel = 0.032f;
        private static readonly int[] Offsets = { 0, 1, 2, 3 };

        public static void Build(IReadOnlyList<Cell> cells, float bottom, float top,
            List<Vector3> vertices, List<Vector3> normals, List<Vector2> uv, List<Vector2> outward, List<int> triangles)
        {
            vertices.Clear();
            normals.Clear();
            uv.Clear();
            outward.Clear();
            triangles.Clear();
            if (cells.Count == 0)
            {
                return;
            }

            // Mỗi ô có một mặt chính, các dải nối cạnh và góc chỉ được thêm khi có ô kề.
            // Các miếng dùng chung lưới tọa độ nên đáy và mái không tự chồng khi hai nhánh chữ U áp sát.
            var occupied = new HashSet<Cell>(cells);
            var patches = new HashSet<Vector2Int>();
            Cell origin = cells[0];
            foreach (Cell cell in occupied)
            {
                int x = (cell.C - origin.C) * 3;
                int z = (origin.R - cell.R) * 3;
                for (int dz = -1; dz <= 1; dz++)
                {
                    for (int dx = -1; dx <= 1; dx++)
                    {
                        if ((dx == 0 || occupied.Contains(new Cell(cell.R, cell.C + dx)))
                            && (dz == 0 || occupied.Contains(new Cell(cell.R - dz, cell.C)))
                            && (dx == 0 || dz == 0 || occupied.Contains(new Cell(cell.R - dz, cell.C + dx))))
                        {
                            patches.Add(new Vector2Int(x + dx + 1, z + dz + 1));
                        }
                    }
                }
            }

            var boundary = new Dictionary<Vector2Int, Vector2>();
            var edges = new List<(Vector2Int from, Vector2Int to)>();
            foreach (Vector2Int p in patches)
            {
                foreach (int side in Offsets)
                {
                    Vector2Int a = Corner(p, side);
                    Vector2Int b = Corner(p, (side + 1) % 4);
                    Vector2Int edge = b - a;
                    var inward = new Vector2Int(edge.y, -edge.x);
                    if (patches.Contains(p - inward))
                    {
                        continue;
                    }

                    edges.Add((a, b));
                    boundary.TryGetValue(a, out Vector2 sumA);
                    boundary.TryGetValue(b, out Vector2 sumB);
                    boundary[a] = sumA + inward;
                    boundary[b] = sumB + inward;
                }
            }

            var indices = new Dictionary<(Vector2Int point, int layer), int>();
            int Vertex(Vector2Int point, int layer)
            {
                var key = (point, layer);
                if (indices.TryGetValue(key, out int index))
                {
                    return index;
                }

                boundary.TryGetValue(point, out Vector2 inward);
                inward.x = Mathf.Clamp(inward.x, -1f, 1f);
                inward.y = Mathf.Clamp(inward.y, -1f, 1f);
                bool cap = layer == 0 || layer == 3;
                var planar = new Vector2(Coordinate(point.x), Coordinate(point.y));
                Vector2 position = cap ? planar + inward * Bevel : planar;
                float y = layer == 0 ? bottom : layer == 1 ? bottom + Bevel : layer == 2 ? top - Bevel : top;
                var normal = cap ? Vector3.up * (layer == 0 ? -1 : 1) : new Vector3(-inward.x, 0, -inward.y).normalized;
                index = vertices.Count;
                indices.Add(key, index);
                vertices.Add(new Vector3(position.x, y, position.y));
                normals.Add(normal);
                uv.Add(position);
                outward.Add(-inward);
                return index;
            }

            foreach (Vector2Int p in patches)
            {
                AddQuad(triangles, Vertex(Corner(p, 3), 0), Vertex(Corner(p, 2), 0),
                    Vertex(Corner(p, 1), 0), Vertex(Corner(p, 0), 0));
                AddQuad(triangles, Vertex(Corner(p, 0), 3), Vertex(Corner(p, 1), 3),
                    Vertex(Corner(p, 2), 3), Vertex(Corner(p, 3), 3));
            }

            foreach (var edge in edges)
            {
                for (int layer = 0; layer < 3; layer++)
                {
                    AddQuad(triangles, Vertex(edge.from, layer), Vertex(edge.to, layer),
                        Vertex(edge.to, layer + 1), Vertex(edge.from, layer + 1));
                }
            }
        }

        private static Vector2Int Corner(Vector2Int p, int index)
        {
            return p + new Vector2Int(index >= 2 ? 1 : 0, index == 1 || index == 2 ? 1 : 0);
        }

        private static float Coordinate(int value)
        {
            int slot = (value % 3 + 3) % 3;
            int cell = (value - slot) / 3;
            return cell + (slot == 0 ? -0.5f : slot == 1 ? -0.46f : 0.46f);
        }

        private static void AddQuad(List<int> triangles, int a, int b, int c, int d)
        {
            triangles.Add(a);
            triangles.Add(b);
            triangles.Add(c);
            triangles.Add(a);
            triangles.Add(c);
            triangles.Add(d);
        }
    }
}
