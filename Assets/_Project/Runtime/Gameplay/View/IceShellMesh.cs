using System.Collections.Generic;
using UnityEngine;

namespace SnackyGo.Features.Gameplay
{
    /// <summary>
    /// Dựng vỏ băng kín theo hợp các ô, tọa độ tính theo ô và gốc tại đầu.
    /// Góc ngoài bo tròn, mép trên bo cong theo cung phần tư, mái hơi phồng ở giữa mỗi ô.
    /// </summary>
    public static class IceShellMesh
    {
        /// <summary>Độ nhô của mái ở giữa ô so với mép trên.</summary>
        public const float Dome = 0.04f;

        public const float CornerRadius = 0.3f;
        public const int CornerSteps = 4;
        private const float BottomBevel = 0.032f;
        private const float TopRadius = 0.14f;
        private const int RoundSteps = 3;
        private const int RoofLayer = 2 + RoundSteps;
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
            var inwardIn = new Dictionary<Vector2Int, Vector2>();
            var inwardOut = new Dictionary<Vector2Int, Vector2>();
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
                    inwardOut[a] = inward;
                    inwardIn[b] = inward;
                }
            }

            // Góc lồi (quanh điểm chỉ có 1 miếng, luôn là góc của mặt chính 0,92 ô) được thay bằng cung tròn.
            var arcs = new Dictionary<Vector2Int, Vector2[]>();
            foreach (Vector2Int point in boundary.Keys)
            {
                if (PatchesAround(patches, point) != 1)
                {
                    continue;
                }

                Vector2 from = -inwardIn[point];
                Vector2 to = -inwardOut[point];
                var directions = new Vector2[CornerSteps + 1];
                for (int i = 0; i <= CornerSteps; i++)
                {
                    float t = i * Mathf.PI * 0.5f / CornerSteps;
                    directions[i] = from * Mathf.Cos(t) + to * Mathf.Sin(t);
                }

                arcs.Add(point, directions);
            }

            float roundRadius = Mathf.Min(TopRadius, (top - bottom - BottomBevel) * 0.5f);
            var roof = new HashSet<int>();
            var indices = new Dictionary<(Vector2Int point, int arc, int layer), int>();

            // arc = -1: điểm lưới thường; arc >= 0: điểm thứ arc trên cung góc; arc = -2: tâm mặt chính.
            int Vertex(Vector2Int point, int arc, int layer)
            {
                var key = (point, arc, layer);
                if (indices.TryGetValue(key, out int index))
                {
                    return index;
                }

                Vector2 planar;
                Vector2 inward = Vector2.zero;
                Vector2 edge = Vector2.zero;
                bool interior = false;
                if (arc == -2)
                {
                    planar = new Vector2((Coordinate(point.x) + Coordinate(point.x + 1)) * 0.5f,
                        (Coordinate(point.y) + Coordinate(point.y + 1)) * 0.5f);
                    interior = true;
                }
                else
                {
                    planar = new Vector2(Coordinate(point.x), Coordinate(point.y));
                    if (arc >= 0)
                    {
                        Vector2 direction = arcs[point][arc];
                        planar += boundary[point] * CornerRadius + direction * CornerRadius;
                        inward = -direction;
                        edge = direction / Mathf.Max(Mathf.Abs(direction.x), Mathf.Abs(direction.y));
                    }
                    else if (boundary.TryGetValue(point, out inward))
                    {
                        inward.x = Mathf.Clamp(inward.x, -1f, 1f);
                        inward.y = Mathf.Clamp(inward.y, -1f, 1f);
                        edge = -inward;
                    }
                    else
                    {
                        interior = true;
                    }
                }

                float inset;
                float y;
                Vector3 normal;
                var side = new Vector3(edge.x, 0f, edge.y).normalized;
                if (layer == 0)
                {
                    inset = BottomBevel;
                    y = bottom;
                    normal = Vector3.down;
                }
                else if (layer == 1)
                {
                    inset = 0f;
                    y = bottom + BottomBevel;
                    normal = side;
                }
                else
                {
                    float angle = (layer - 2) * Mathf.PI * 0.5f / RoundSteps;
                    inset = roundRadius * (1f - Mathf.Cos(angle));
                    y = top - roundRadius + roundRadius * Mathf.Sin(angle);
                    normal = (side * Mathf.Cos(angle) + Vector3.up * Mathf.Sin(angle)).normalized;
                }

                if (interior && layer == RoofLayer)
                {
                    y += Dome;
                }

                Vector2 position = planar + inward * inset;
                index = vertices.Count;
                indices.Add(key, index);
                vertices.Add(new Vector3(position.x, y, position.y));
                normals.Add(normal);
                uv.Add(position);
                outward.Add(edge);
                if (layer == RoofLayer)
                {
                    roof.Add(index);
                }

                return index;
            }

            var roofTriangles = new List<int>();
            var polygon = new List<(Vector2Int point, int arc)>();
            foreach (Vector2Int p in patches)
            {
                // Mặt chính của ô (và miếng có góc bo) chia quạt từ tâm để mái phồng lên ở giữa.
                bool fan = Mod3(p.x) == 1 && Mod3(p.y) == 1;
                polygon.Clear();
                for (int i = 0; i < 4; i++)
                {
                    Vector2Int corner = Corner(p, i);
                    if (arcs.ContainsKey(corner))
                    {
                        fan = true;
                        for (int k = 0; k <= CornerSteps; k++)
                        {
                            polygon.Add((corner, k));
                        }
                    }
                    else
                    {
                        polygon.Add((corner, -1));
                    }
                }

                if (!fan)
                {
                    AddQuad(triangles, Vertex(polygon[3].point, -1, 0), Vertex(polygon[2].point, -1, 0),
                        Vertex(polygon[1].point, -1, 0), Vertex(polygon[0].point, -1, 0));
                    AddQuad(roofTriangles, Vertex(polygon[0].point, -1, RoofLayer), Vertex(polygon[1].point, -1, RoofLayer),
                        Vertex(polygon[2].point, -1, RoofLayer), Vertex(polygon[3].point, -1, RoofLayer));
                    continue;
                }

                int roofCenter = Vertex(p, -2, RoofLayer);
                int bottomCenter = Vertex(p, -2, 0);
                for (int i = 0; i < polygon.Count; i++)
                {
                    var a = polygon[i];
                    var b = polygon[(i + 1) % polygon.Count];
                    roofTriangles.Add(roofCenter);
                    roofTriangles.Add(Vertex(a.point, a.arc, RoofLayer));
                    roofTriangles.Add(Vertex(b.point, b.arc, RoofLayer));
                    triangles.Add(bottomCenter);
                    triangles.Add(Vertex(b.point, b.arc, 0));
                    triangles.Add(Vertex(a.point, a.arc, 0));
                }
            }

            void AddWall(Vector2Int fromPoint, int fromArc, Vector2Int toPoint, int toArc)
            {
                for (int layer = 0; layer < RoofLayer; layer++)
                {
                    AddQuad(triangles, Vertex(fromPoint, fromArc, layer), Vertex(toPoint, toArc, layer),
                        Vertex(toPoint, toArc, layer + 1), Vertex(fromPoint, fromArc, layer + 1));
                }
            }

            foreach (var edge in edges)
            {
                AddWall(edge.from, arcs.ContainsKey(edge.from) ? CornerSteps : -1,
                    edge.to, arcs.ContainsKey(edge.to) ? 0 : -1);
            }

            foreach (Vector2Int point in arcs.Keys)
            {
                for (int k = 0; k < CornerSteps; k++)
                {
                    AddWall(point, k, point, k + 1);
                }
            }

            // Pháp tuyến mái lấy trung bình các mặt mái để ánh sáng chạy theo độ phồng.
            var roofNormals = new Dictionary<int, Vector3>();
            for (int i = 0; i < roofTriangles.Count; i += 3)
            {
                int a = roofTriangles[i];
                int b = roofTriangles[i + 1];
                int c = roofTriangles[i + 2];
                Vector3 face = Vector3.Cross(vertices[b] - vertices[a], vertices[c] - vertices[a]);
                foreach (int v in new[] { a, b, c })
                {
                    roofNormals.TryGetValue(v, out Vector3 sum);
                    roofNormals[v] = sum + face;
                }
            }

            foreach (int v in roof)
            {
                if (roofNormals.TryGetValue(v, out Vector3 sum) && sum.y > 0f)
                {
                    normals[v] = sum.normalized;
                }
            }

            triangles.AddRange(roofTriangles);
        }

        private static int PatchesAround(HashSet<Vector2Int> patches, Vector2Int point)
        {
            int count = 0;
            for (int dz = 0; dz <= 1; dz++)
            {
                for (int dx = 0; dx <= 1; dx++)
                {
                    if (patches.Contains(point - new Vector2Int(dx, dz)))
                    {
                        count++;
                    }
                }
            }

            return count;
        }

        private static int Mod3(int value)
        {
            return (value % 3 + 3) % 3;
        }

        private static Vector2Int Corner(Vector2Int p, int index)
        {
            return p + new Vector2Int(index >= 2 ? 1 : 0, index == 1 || index == 2 ? 1 : 0);
        }

        private static float Coordinate(int value)
        {
            int slot = Mod3(value);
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
