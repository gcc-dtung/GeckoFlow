using System.Collections.Generic;
using UnityEngine;

namespace SnackyGo.Features.Gameplay
{
    /// <summary>
    /// Bộ sinh mesh hình học bo tròn thuần C# dùng chung cho cả runtime lẫn Editor (bake asset).
    /// Mọi mesh sinh ra đều có pháp tuyến mượt, UV, màu đỉnh trắng (1, 1, 1, 1), tâm đáy ở gốc (trừ khi ghi khác)
    /// và đã gọi <see cref="Mesh.RecalculateBounds"/>.
    /// </summary>
    public static class ProceduralMeshes
    {
        private const float MinExtent = 1e-4f;
        private const int MinBoxCornerSegments = 2;
        private const int MaxBoxCornerSegments = 6;
        private const int MinRectCornerSegments = 1;
        private const int MaxRectCornerSegments = 16;

        // Bộ đệm tĩnh tái sử dụng trên luồng chính để tránh cấp phát rác khi cập nhật mesh động lúc đổi bố cục.
        private static readonly List<Vector3> Vertices = new List<Vector3>(256);
        private static readonly List<Vector3> Normals = new List<Vector3>(256);
        private static readonly List<Vector2> Uvs = new List<Vector2>(256);
        private static readonly List<Color> Colors = new List<Color>(256);
        private static readonly List<int> Triangles = new List<int>(512);
        private static readonly List<Vector2> OuterLoopPts = new List<Vector2>(64);
        private static readonly List<Vector2> OuterLoopNormals = new List<Vector2>(64);
        private static readonly List<Vector2> InnerLoopPts = new List<Vector2>(64);
        private static readonly List<Vector2> InnerLoopNormals = new List<Vector2>(64);

        /// <summary>
        /// Tạo hộp bo tròn mọi cạnh và góc theo kiểu cầu chia 8 phần đẩy ra theo <paramref name="size"/>.
        /// Tâm đáy ở y = 0 (hộp nằm từ y = 0 tới y = size.y), tâm XZ ở 0.
        /// Khi <paramref name="bottomFace"/> là <c>false</c>, bỏ phần mặt đáy và bo đáy để tiết kiệm đỉnh.
        /// </summary>
        public static Mesh RoundedBox(Vector3 size, float radius, int cornerSegments, bool bottomFace = false)
        {
            Mesh mesh = new Mesh();
            mesh.name = bottomFace ? "Procedural_RoundedBox" : "Procedural_RoundedBoxNoBottom";
            FillRoundedBox(mesh, size, radius, cornerSegments, bottomFace);
            return mesh;
        }

        /// <summary>
        /// Điền lại dữ liệu hộp bo tròn vào <paramref name="target"/> (tái sử dụng mesh đã cấp phát).
        /// </summary>
        public static void FillRoundedBox(Mesh target, Vector3 size, float radius, int cornerSegments, bool bottomFace = false)
        {
            if (target == null)
            {
                return;
            }

            float sx = Mathf.Max(MinExtent, size.x);
            float sy = Mathf.Max(MinExtent, size.y);
            float sz = Mathf.Max(MinExtent, size.z);
            float maxRadius = Mathf.Min(sx, Mathf.Min(sy, sz)) * 0.5f;
            float r = Mathf.Clamp(radius, 0f, maxRadius);
            int s = Mathf.Clamp(cornerSegments, MinBoxCornerSegments, MaxBoxCornerSegments);

            float innerX = (sx * 0.5f) - r;
            float innerZ = (sz * 0.5f) - r;
            float topCenterY = sy - r;
            float bottomCenterY = r;

            ClearBuffers();

            int ptsPerCorner = s + 1;
            int ringVertCount = 4 * ptsPerCorner;

            // Tọa độ tâm 4 góc phần tư theo thứ tự ngược chiều kim đồng hồ trên mặt phẳng XZ (+X+Z, -X+Z, -X-Z, +X-Z).
            Vector2 c0 = new Vector2(innerX, innerZ);
            Vector2 c1 = new Vector2(-innerX, innerZ);
            Vector2 c2 = new Vector2(-innerX, -innerZ);
            Vector2 c3 = new Vector2(innerX, -innerZ);

            // Đánh chỉ số các vòng ngang từ dưới lên trên.
            // Khi bottomFace = true: [botBevel 1..s-1] -> botEq -> topEq -> [topBevel 1..s-1] (tổng 2*s vòng).
            // Khi bottomFace = false: botSkirt (y=0) -> topEq (y=sy-r) -> [topBevel 1..s-1] (tổng s+1 vòng).
            int ringCount = bottomFace ? (2 * s) : (s + 1);
            int firstRingStart = 0;

            if (bottomFace)
            {
                // Các vòng bo đáy từ dưới lên (elev từ -(s-1)/s * pi/2 tới 0).
                for (int j = s - 1; j >= 0; j--)
                {
                    float elev = -((float)j / s) * (Mathf.PI * 0.5f);
                    AppendBoxRing(c0, c1, c2, c3, sx, sz, r, bottomCenterY, elev, s);
                }
            }
            else
            {
                // Vòng chân váy thẳng đứng chạm đáy y = 0 để giữ đúng biên chiều cao và giảm số đỉnh.
                AppendBoxRing(c0, c1, c2, c3, sx, sz, r, 0f, 0f, s);
            }

            // Vòng xích đạo trên (elev = 0) và các vòng bo trên (elev từ 1/s * pi/2 tới (s-1)/s * pi/2).
            for (int j = 0; j < s; j++)
            {
                float elev = ((float)j / s) * (Mathf.PI * 0.5f);
                AppendBoxRing(c0, c1, c2, c3, sx, sz, r, topCenterY, elev, s);
            }

            // Nối tất cả các dải giữa hai vòng kề nhau từ dưới lên trên.
            for (int ring = 0; ring < ringCount - 1; ring++)
            {
                int lowerStart = firstRingStart + (ring * ringVertCount);
                int upperStart = lowerStart + ringVertCount;

                for (int i = 0; i < ringVertCount; i++)
                {
                    int iNext = (i + 1) % ringVertCount;
                    int l0 = lowerStart + i;
                    int l1 = lowerStart + iNext;
                    int u0 = upperStart + i;
                    int u1 = upperStart + iNext;

                    AddTriangle(l0, u0, u1);
                    AddTriangle(l0, u1, l1);
                }
            }

            // 4 đỉnh góc mặt phẳng trên (y = sy, normal = +Y).
            int topCornerStart = Vertices.Count;
            AddBoxVertex(new Vector3(innerX, sy, innerZ), Vector3.up, sx, sz);
            AddBoxVertex(new Vector3(-innerX, sy, innerZ), Vector3.up, sx, sz);
            AddBoxVertex(new Vector3(-innerX, sy, -innerZ), Vector3.up, sx, sz);
            AddBoxVertex(new Vector3(innerX, sy, -innerZ), Vector3.up, sx, sz);

            int topRingStart = firstRingStart + ((ringCount - 1) * ringVertCount);
            for (int q = 0; q < 4; q++)
            {
                int qNext = (q + 1) % 4;
                int tc = topCornerStart + q;
                int tcNext = topCornerStart + qNext;
                int qBase = topRingStart + (q * ptsPerCorner);

                // Quạt góc bo nối vòng trên cùng tới đỉnh góc trên.
                for (int k = 0; k < s; k++)
                {
                    AddTriangle(qBase + k, tc, qBase + k + 1);
                }

                // Dải cạnh bo thẳng nối giữa 2 góc kề nhau.
                int vEnd = qBase + s;
                int vStartNext = topRingStart + (qNext * ptsPerCorner);
                AddTriangle(vEnd, tc, tcNext);
                AddTriangle(vEnd, tcNext, vStartNext);
            }

            // Mặt phẳng trên cùng (+Y).
            AddTriangle(topCornerStart + 0, topCornerStart + 3, topCornerStart + 2);
            AddTriangle(topCornerStart + 0, topCornerStart + 2, topCornerStart + 1);

            // Mặt phẳng đáy (-Y) khi bottomFace = true.
            if (bottomFace)
            {
                int botCornerStart = Vertices.Count;
                AddBoxVertex(new Vector3(innerX, 0f, innerZ), Vector3.down, sx, sz);
                AddBoxVertex(new Vector3(-innerX, 0f, innerZ), Vector3.down, sx, sz);
                AddBoxVertex(new Vector3(-innerX, 0f, -innerZ), Vector3.down, sx, sz);
                AddBoxVertex(new Vector3(innerX, 0f, -innerZ), Vector3.down, sx, sz);

                int botRingStart = firstRingStart;
                for (int q = 0; q < 4; q++)
                {
                    int qNext = (q + 1) % 4;
                    int bc = botCornerStart + q;
                    int bcNext = botCornerStart + qNext;
                    int qBase = botRingStart + (q * ptsPerCorner);

                    for (int k = 0; k < s; k++)
                    {
                        AddTriangle(bc, qBase + k, qBase + k + 1);
                    }

                    int vEnd = qBase + s;
                    int vStartNext = botRingStart + (qNext * ptsPerCorner);
                    AddTriangle(bc, vEnd, vStartNext);
                    AddTriangle(bc, vStartNext, bcNext);
                }

                AddTriangle(botCornerStart + 0, botCornerStart + 1, botCornerStart + 2);
                AddTriangle(botCornerStart + 0, botCornerStart + 2, botCornerStart + 3);
            }

            ApplyBuffers(target);
        }

        /// <summary>
        /// Tạo vòng xuyến dẹt (donut) có tiết diện elip bo tròn, nằm trong y = 0..<paramref name="height"/>, tâm XZ ở 0.
        /// Dùng làm viền lỗ.
        /// </summary>
        public static Mesh Ring(float outerRadius, float innerRadius, float height, int radialSegments, int profileSegments)
        {
            Mesh mesh = new Mesh();
            mesh.name = "Procedural_Ring";
            FillRing(mesh, outerRadius, innerRadius, height, radialSegments, profileSegments);
            return mesh;
        }

        /// <summary>
        /// Điền lại dữ liệu vòng xuyến vào <paramref name="target"/>.
        /// </summary>
        public static void FillRing(
            Mesh target,
            float outerRadius,
            float innerRadius,
            float height,
            int radialSegments,
            int profileSegments)
        {
            if (target == null)
            {
                return;
            }

            float safeOuter = Mathf.Max(MinExtent * 2f, outerRadius);
            float safeInner = Mathf.Clamp(innerRadius, MinExtent, safeOuter - MinExtent);
            float safeHeight = Mathf.Max(MinExtent, height);
            int radSegs = Mathf.Max(3, radialSegments);
            int profSegs = Mathf.Max(3, profileSegments);

            float majorR = (safeOuter + safeInner) * 0.5f;
            float tubeR = (safeOuter - safeInner) * 0.5f;
            float tubeH = safeHeight * 0.5f;
            float centerY = safeHeight * 0.5f;

            ClearBuffers();

            int stride = profSegs + 1;
            for (int i = 0; i <= radSegs; i++)
            {
                float u = (float)i / radSegs;
                float theta = u * (Mathf.PI * 2f);
                float cosT = Mathf.Cos(theta);
                float sinT = Mathf.Sin(theta);

                for (int j = 0; j <= profSegs; j++)
                {
                    float v = (float)j / profSegs;
                    float phi = v * (Mathf.PI * 2f);
                    float cosP = Mathf.Cos(phi);
                    float sinP = Mathf.Sin(phi);

                    float radial = majorR + (tubeR * cosP);
                    float y = centerY + (tubeH * sinP);
                    Vector3 pos = new Vector3(radial * cosT, y, radial * sinT);

                    // Pháp tuyến giải tích của tiết diện elip (gradient của phương trình elip chuẩn).
                    float nRadial = cosP / tubeR;
                    float nY = sinP / tubeH;
                    Vector3 normal = new Vector3(nRadial * cosT, nY, nRadial * sinT).normalized;

                    Vertices.Add(pos);
                    Normals.Add(normal);
                    Uvs.Add(new Vector2(u, v));
                    Colors.Add(Color.white);
                }
            }

            for (int i = 0; i < radSegs; i++)
            {
                int row0 = i * stride;
                int row1 = (i + 1) * stride;

                for (int j = 0; j < profSegs; j++)
                {
                    int i00 = row0 + j;
                    int i01 = row0 + j + 1;
                    int i10 = row1 + j;
                    int i11 = row1 + j + 1;

                    AddTriangle(i00, i01, i11);
                    AddTriangle(i00, i11, i10);
                }
            }

            ApplyBuffers(target);
        }

        /// <summary>
        /// Tạo đĩa phẳng hướng lên (+Y) đặt tại độ cao <paramref name="y"/>, dùng làm lòng lỗ tối.
        /// </summary>
        public static Mesh Disc(float radius, int segments, float y = 0f)
        {
            Mesh mesh = new Mesh();
            mesh.name = "Procedural_Disc";
            FillDisc(mesh, radius, segments, y);
            return mesh;
        }

        /// <summary>
        /// Điền lại dữ liệu đĩa phẳng vào <paramref name="target"/>.
        /// </summary>
        public static void FillDisc(Mesh target, float radius, int segments, float y = 0f)
        {
            if (target == null)
            {
                return;
            }

            float safeRadius = Mathf.Max(MinExtent, radius);
            int safeSegs = Mathf.Max(3, segments);

            ClearBuffers();

            // Đỉnh tâm ở chỉ số 0.
            Vertices.Add(new Vector3(0f, y, 0f));
            Normals.Add(Vector3.up);
            Uvs.Add(new Vector2(0.5f, 0.5f));
            Colors.Add(Color.white);

            for (int i = 0; i < safeSegs; i++)
            {
                float angle = ((float)i / safeSegs) * (Mathf.PI * 2f);
                float cosA = Mathf.Cos(angle);
                float sinA = Mathf.Sin(angle);

                Vertices.Add(new Vector3(safeRadius * cosA, y, safeRadius * sinA));
                Normals.Add(Vector3.up);
                Uvs.Add(new Vector2(0.5f + (0.5f * cosA), 0.5f + (0.5f * sinA)));
                Colors.Add(Color.white);
            }

            for (int i = 0; i < safeSegs; i++)
            {
                int iNext = (i + 1) % safeSegs;
                AddTriangle(0, 1 + iNext, 1 + i);
            }

            ApplyBuffers(target);
        }

        /// <summary>
        /// Tạo khung chữ nhật bo góc rỗng giữa cao <paramref name="height"/> (gồm mặt bên ngoài, vát nhẹ mép trên,
        /// mặt trên và mặt bên trong), đáy ở y = 0, tâm XZ ở 0. Dùng cho khung tranh / khay / bảng.
        /// </summary>
        public static Mesh RoundedRectFrame(
            Vector2 outerSize,
            float border,
            float cornerRadius,
            float height,
            int cornerSegments)
        {
            Mesh mesh = new Mesh();
            mesh.name = "Procedural_RoundedRectFrame";
            FillRoundedRectFrame(mesh, outerSize, border, cornerRadius, height, cornerSegments);
            return mesh;
        }

        /// <summary>
        /// Điền lại dữ liệu khung chữ nhật bo góc rỗng giữa vào <paramref name="target"/> (tái sử dụng mesh).
        /// </summary>
        public static void FillRoundedRectFrame(
            Mesh target,
            Vector2 outerSize,
            float border,
            float cornerRadius,
            float height,
            int cornerSegments)
        {
            if (target == null)
            {
                return;
            }

            float outerW = Mathf.Max(MinExtent * 4f, outerSize.x);
            float outerH = Mathf.Max(MinExtent * 4f, outerSize.y);
            float maxBorder = Mathf.Min(outerW, outerH) * 0.49f;
            float safeBorder = Mathf.Clamp(border, MinExtent, maxBorder);
            float innerW = outerW - (safeBorder * 2f);
            float innerH = outerH - (safeBorder * 2f);
            float outerR = Mathf.Clamp(cornerRadius, 0f, Mathf.Min(outerW, outerH) * 0.5f);
            float innerR = Mathf.Clamp(outerR - safeBorder, 0f, Mathf.Min(innerW, innerH) * 0.5f);
            float safeHeight = Mathf.Max(MinExtent, height);
            int s = Mathf.Clamp(cornerSegments, MinRectCornerSegments, MaxRectCornerSegments);

            float bevel = Mathf.Min(safeHeight * 0.25f, safeBorder * 0.2f);
            float shoulderY = safeHeight - bevel;

            BuildRoundedRectLoop(outerW, outerH, outerR, s, OuterLoopPts, OuterLoopNormals);
            BuildRoundedRectLoop(innerW, innerH, innerR, s, InnerLoopPts, InnerLoopNormals);

            ClearBuffers();

            int loopCount = OuterLoopPts.Count;

            // 6 vòng mặt cắt từ chân ngoài -> mép vát ngoài -> đỉnh ngoài -> đỉnh trong -> mép vát trong -> chân trong.
            int r0 = Vertices.Count;
            for (int i = 0; i < loopCount; i++)
            {
                Vector2 p = OuterLoopPts[i];
                Vector2 n = OuterLoopNormals[i];
                AddPlanarVertex(new Vector3(p.x, 0f, p.y), new Vector3(n.x, 0f, n.y), outerW, outerH);
            }

            int r1 = Vertices.Count;
            for (int i = 0; i < loopCount; i++)
            {
                Vector2 p = OuterLoopPts[i];
                Vector2 n = OuterLoopNormals[i];
                AddPlanarVertex(new Vector3(p.x, shoulderY, p.y), new Vector3(n.x, 0f, n.y), outerW, outerH);
            }

            int r2 = Vertices.Count;
            for (int i = 0; i < loopCount; i++)
            {
                Vector2 p = OuterLoopPts[i] - (OuterLoopNormals[i] * bevel);
                AddPlanarVertex(new Vector3(p.x, safeHeight, p.y), Vector3.up, outerW, outerH);
            }

            int r3 = Vertices.Count;
            for (int i = 0; i < loopCount; i++)
            {
                Vector2 p = InnerLoopPts[i] + (InnerLoopNormals[i] * bevel);
                AddPlanarVertex(new Vector3(p.x, safeHeight, p.y), Vector3.up, outerW, outerH);
            }

            int r4 = Vertices.Count;
            for (int i = 0; i < loopCount; i++)
            {
                Vector2 p = InnerLoopPts[i];
                Vector2 n = InnerLoopNormals[i];
                AddPlanarVertex(new Vector3(p.x, shoulderY, p.y), new Vector3(-n.x, 0f, -n.y), outerW, outerH);
            }

            int r5 = Vertices.Count;
            for (int i = 0; i < loopCount; i++)
            {
                Vector2 p = InnerLoopPts[i];
                Vector2 n = InnerLoopNormals[i];
                AddPlanarVertex(new Vector3(p.x, 0f, p.y), new Vector3(-n.x, 0f, -n.y), outerW, outerH);
            }

            ConnectLoopStrip(r0, r1, loopCount);
            ConnectLoopStrip(r1, r2, loopCount);
            ConnectLoopStrip(r2, r3, loopCount);
            ConnectLoopStrip(r3, r4, loopCount);
            ConnectLoopStrip(r4, r5, loopCount);

            ApplyBuffers(target);
        }

        /// <summary>
        /// Tạo khối tường cổng vòm toàn màn hình kiểu Pixelora Flow:
        /// phủ kín toàn bộ vùng Trái – Trên (sau HUD) – Phải quanh lòng hố tranh <paramref name="innerSize"/>,
        /// khoét hố sâu từ cạnh đáy (-Z), bo tròn 2 góc trên trong và bo lượn 2 góc đáy của hai trụ tường bên,
        /// kèm mép vát 3D sắc nét quanh toàn bộ đường viền khoét.
        /// Tâm XZ của lòng hố nằm ở (0, 0), đáy tường ở y = 0, mặt trên ở y = <paramref name="height"/>.
        /// </summary>
        public static void FillPixeloraArchWall(
            Mesh target,
            Vector2 innerSize,
            float sideWidth,
            float topHeight,
            float innerCornerRadius,
            float bottomCornerRadius,
            float height,
            int cornerSegments)
        {
            if (target == null)
            {
                return;
            }

            float innerW = Mathf.Max(MinExtent * 4f, innerSize.x);
            float innerH = Mathf.Max(MinExtent * 4f, innerSize.y);
            float safeSide = Mathf.Max(0.2f, sideWidth);
            float safeTop = Mathf.Max(0.2f, topHeight);
            float safeHeight = Mathf.Max(MinExtent, height);
            int s = Mathf.Clamp(cornerSegments, MinRectCornerSegments, MaxRectCornerSegments);

            float halfInnerW = innerW * 0.5f;
            float halfInnerH = innerH * 0.5f;
            float outerHalfW = halfInnerW + safeSide;
            float outerMaxZ = halfInnerH + safeTop;

            float rTop = Mathf.Clamp(innerCornerRadius, 0f, Mathf.Min(halfInnerW * 0.45f, innerH * 0.35f));
            float rBot = Mathf.Clamp(bottomCornerRadius, 0f, Mathf.Min(safeSide * 0.85f, innerH * 0.45f));

            // Bề rộng mép vát đủ rõ khi nhìn thẳng 90° từ trên xuống.
            float bevel = Mathf.Clamp(Mathf.Min(safeHeight * 0.32f, Mathf.Min(safeSide, safeTop) * 0.25f), 0.04f, 0.12f);
            float shoulderY = Mathf.Max(MinExtent, safeHeight - bevel);

            OuterLoopPts.Clear();
            OuterLoopNormals.Clear();

            // Dựng một đường biên liên tục P[0..M-1] theo chiều từ đáy phải -> trụ phải -> hố trên -> trụ trái -> đáy trái.
            // Mọi đoạn P[i] -> P[i+1] luôn có khối tường đặc ở bên phải và khoảng trống (pháp tuyến N[i]) ở bên trái.
            // 1) Mép ngoài đáy bên phải.
            OuterLoopPts.Add(new Vector2(outerHalfW, -halfInnerH));
            OuterLoopNormals.Add(new Vector2(0f, -1f));

            // 2) Bo lồi góc đáy trụ phải: tâm (+halfInnerW + rBot, -halfInnerH + rBot), góc -pi/2 -> -pi.
            float brCx = halfInnerW + rBot;
            float brCz = -halfInnerH + rBot;
            for (int k = 0; k <= s; k++)
            {
                float angle = (-Mathf.PI * 0.5f) - (((float)k / s) * (Mathf.PI * 0.5f));
                float cosA = Mathf.Cos(angle);
                float sinA = Mathf.Sin(angle);
                OuterLoopPts.Add(new Vector2(brCx + (rBot * cosA), brCz + (rBot * sinA)));
                OuterLoopNormals.Add(new Vector2(cosA, sinA));
            }

            // 3) Bo lõm góc trên phải lòng hố: tâm (+halfInnerW - rTop, +halfInnerH - rTop), góc 0 -> +pi/2.
            float trCx = halfInnerW - rTop;
            float trCz = halfInnerH - rTop;
            for (int k = 0; k <= s; k++)
            {
                float angle = ((float)k / s) * (Mathf.PI * 0.5f);
                float cosA = Mathf.Cos(angle);
                float sinA = Mathf.Sin(angle);
                OuterLoopPts.Add(new Vector2(trCx + (rTop * cosA), trCz + (rTop * sinA)));
                OuterLoopNormals.Add(new Vector2(-cosA, -sinA));
            }

            // Điểm giữa chính tâm cạnh trên hố (x = 0) để tách 2 quạt tam giác mặt trên không chồng chéo.
            int topCenterIndex = OuterLoopPts.Count;
            OuterLoopPts.Add(new Vector2(0f, halfInnerH));
            OuterLoopNormals.Add(new Vector2(0f, -1f));

            // 4) Bo lõm góc trên trái lòng hố: tâm (-halfInnerW + rTop, +halfInnerH - rTop), góc +pi/2 -> +pi.
            float tlCx = -halfInnerW + rTop;
            float tlCz = halfInnerH - rTop;
            for (int k = 0; k <= s; k++)
            {
                float angle = (Mathf.PI * 0.5f) + (((float)k / s) * (Mathf.PI * 0.5f));
                float cosA = Mathf.Cos(angle);
                float sinA = Mathf.Sin(angle);
                OuterLoopPts.Add(new Vector2(tlCx + (rTop * cosA), tlCz + (rTop * sinA)));
                OuterLoopNormals.Add(new Vector2(-cosA, -sinA));
            }

            // 5) Bo lồi góc đáy trụ trái: tâm (-halfInnerW - rBot, -halfInnerH + rBot), góc 0 -> -pi/2.
            float blCx = -halfInnerW - rBot;
            float blCz = -halfInnerH + rBot;
            for (int k = 0; k <= s; k++)
            {
                float angle = -(((float)k / s) * (Mathf.PI * 0.5f));
                float cosA = Mathf.Cos(angle);
                float sinA = Mathf.Sin(angle);
                OuterLoopPts.Add(new Vector2(blCx + (rBot * cosA), blCz + (rBot * sinA)));
                OuterLoopNormals.Add(new Vector2(cosA, sinA));
            }

            // 6) Mép ngoài đáy bên trái.
            OuterLoopPts.Add(new Vector2(-outerHalfW, -halfInnerH));
            OuterLoopNormals.Add(new Vector2(0f, -1f));

            ClearBuffers();

            int count = OuterLoopPts.Count;
            float uvWidth = outerHalfW * 2f;
            float uvDepth = outerMaxZ + halfInnerH;

            // Vòng chân tường (y = 0) & vai tường đứng (y = shoulderY).
            int r0 = Vertices.Count;
            for (int i = 0; i < count; i++)
            {
                Vector2 p = OuterLoopPts[i];
                Vector2 n = OuterLoopNormals[i];
                AddPlanarVertex(new Vector3(p.x, 0f, p.y), new Vector3(n.x, 0f, n.y), uvWidth, uvDepth);
            }

            int r1 = Vertices.Count;
            for (int i = 0; i < count; i++)
            {
                Vector2 p = OuterLoopPts[i];
                Vector2 n = OuterLoopNormals[i];
                AddPlanarVertex(new Vector3(p.x, shoulderY, p.y), new Vector3(n.x, 0f, n.y), uvWidth, uvDepth);
            }

            // Dải vát cạnh trên (tách pháp tuyến nghiêng 45° để cạnh vòm bắt sáng 3D sắc nét ở góc cam 90°).
            int rBevelLow = Vertices.Count;
            for (int i = 0; i < count; i++)
            {
                Vector2 p = OuterLoopPts[i];
                Vector2 n = OuterLoopNormals[i];
                Vector3 bn = new Vector3(n.x * 0.70710678f, 0.70710678f, n.y * 0.70710678f);
                AddPlanarVertex(new Vector3(p.x, shoulderY, p.y), bn, uvWidth, uvDepth);
            }

            int rBevelHigh = Vertices.Count;
            for (int i = 0; i < count; i++)
            {
                Vector2 p = OuterLoopPts[i] - (OuterLoopNormals[i] * bevel);
                Vector2 n = OuterLoopNormals[i];
                Vector3 bn = new Vector3(n.x * 0.55f, 0.83516465f, n.y * 0.55f);
                AddPlanarVertex(new Vector3(p.x, safeHeight, p.y), bn, uvWidth, uvDepth);
            }

            // Vòng đỉnh phẳng mặt trên (+Y) nằm đúng cùng đường biên rBevelHigh.
            int rTopDeck = Vertices.Count;
            for (int i = 0; i < count; i++)
            {
                Vector2 p = OuterLoopPts[i] - (OuterLoopNormals[i] * bevel);
                AddPlanarVertex(new Vector3(p.x, safeHeight, p.y), Vector3.up, uvWidth, uvDepth);
            }

            // 2 đỉnh góc ngoài trên phải & trên trái để quạt mặt phẳng trên phủ kín 100% không chồng chéo.
            int outerTR = Vertices.Count;
            AddPlanarVertex(new Vector3(outerHalfW, safeHeight, outerMaxZ), Vector3.up, uvWidth, uvDepth);
            int outerTL = Vertices.Count;
            AddPlanarVertex(new Vector3(-outerHalfW, safeHeight, outerMaxZ), Vector3.up, uvWidth, uvDepth);

            // Nối thành đứng (r0 -> r1) và mép vát (rBevelLow -> rBevelHigh) hướng pháp tuyến ra ngoài khối tường.
            ConnectArchSkirt(r0, r1, count);
            ConnectArchSkirt(rBevelLow, rBevelHigh, count);

            // Quạt mặt trên nửa phải (tâm outerTR) từ i = 0 .. topCenterIndex.
            for (int i = 0; i < topCenterIndex; i++)
            {
                AddTriangle(outerTR, rTopDeck + i, rTopDeck + i + 1);
            }

            // Tam giác nối đỉnh giữa trên (outerTR -> topCenter -> outerTL).
            AddTriangle(outerTR, rTopDeck + topCenterIndex, outerTL);

            // Quạt mặt trên nửa trái (tâm outerTL) từ i = topCenterIndex .. count - 1.
            for (int i = topCenterIndex; i < count - 1; i++)
            {
                AddTriangle(outerTL, rTopDeck + i, rTopDeck + i + 1);
            }

            ApplyBuffers(target);
        }

        private static void ConnectArchSkirt(int lowerStart, int upperStart, int count)
        {
            for (int i = 0; i < count - 1; i++)
            {
                int l0 = lowerStart + i;
                int l1 = lowerStart + i + 1;
                int u0 = upperStart + i;
                int u1 = upperStart + i + 1;

                AddTriangle(l0, l1, u1);
                AddTriangle(l0, u1, u0);
            }
        }

        /// <summary>
        /// Tạo tường chữ U ngược bao kín 3 cạnh Trái - Trên - Phải quanh lòng <paramref name="innerSize"/>,
        /// mở hoàn toàn cạnh đáy (-Z) để rắn đi thẳng từ khay vào tranh, 2 góc trên bo tròn mượt và có nắp bịt 2 đầu đáy.
        /// Tâm XZ của lòng nằm ở (0, 0), chân tường ở y = 0, đỉnh tường ở y = <paramref name="height"/>.
        /// </summary>
        public static void FillOpenBottomUFrame(
            Mesh target,
            Vector2 innerSize,
            float border,
            float innerCornerRadius,
            float height,
            int cornerSegments)
        {
            if (target == null)
            {
                return;
            }

            float innerW = Mathf.Max(MinExtent * 4f, innerSize.x);
            float innerH = Mathf.Max(MinExtent * 4f, innerSize.y);
            float safeBorder = Mathf.Max(MinExtent, border);
            float innerR = Mathf.Clamp(innerCornerRadius, 0f, Mathf.Min(innerW * 0.5f, innerH * 0.5f));
            float outerR = innerR + safeBorder;
            float outerW = innerW + (safeBorder * 2f);
            float outerH = innerH + safeBorder;
            float safeHeight = Mathf.Max(MinExtent, height);
            int s = Mathf.Clamp(cornerSegments, MinRectCornerSegments, MaxRectCornerSegments);

            float bevel = Mathf.Min(safeHeight * 0.25f, safeBorder * 0.22f);
            float shoulderY = safeHeight - bevel;

            OuterLoopPts.Clear();
            OuterLoopNormals.Clear();
            InnerLoopPts.Clear();
            InnerLoopNormals.Clear();

            float halfInnerW = innerW * 0.5f;
            float halfInnerH = innerH * 0.5f;
            float topCornerZ = halfInnerH - innerR;
            float rightCornerX = halfInnerW - innerR;
            float leftCornerX = -halfInnerW + innerR;

            // Đi ngược chiều kim đồng hồ: chân phải -> góc trên phải (0..pi/2) -> góc trên trái (pi/2..pi) -> chân trái.
            InnerLoopPts.Add(new Vector2(halfInnerW, -halfInnerH));
            InnerLoopNormals.Add(new Vector2(1f, 0f));
            OuterLoopPts.Add(new Vector2(halfInnerW + safeBorder, -halfInnerH));
            OuterLoopNormals.Add(new Vector2(1f, 0f));

            for (int k = 0; k <= s; k++)
            {
                float angle = ((float)k / s) * (Mathf.PI * 0.5f);
                float cosA = Mathf.Cos(angle);
                float sinA = Mathf.Sin(angle);
                Vector2 n = new Vector2(cosA, sinA);
                InnerLoopPts.Add(new Vector2(rightCornerX + (innerR * cosA), topCornerZ + (innerR * sinA)));
                InnerLoopNormals.Add(n);
                OuterLoopPts.Add(new Vector2(rightCornerX + (outerR * cosA), topCornerZ + (outerR * sinA)));
                OuterLoopNormals.Add(n);
            }

            for (int k = 0; k <= s; k++)
            {
                float angle = (Mathf.PI * 0.5f) + (((float)k / s) * (Mathf.PI * 0.5f));
                float cosA = Mathf.Cos(angle);
                float sinA = Mathf.Sin(angle);
                Vector2 n = new Vector2(cosA, sinA);
                InnerLoopPts.Add(new Vector2(leftCornerX + (innerR * cosA), topCornerZ + (innerR * sinA)));
                InnerLoopNormals.Add(n);
                OuterLoopPts.Add(new Vector2(leftCornerX + (outerR * cosA), topCornerZ + (outerR * sinA)));
                OuterLoopNormals.Add(n);
            }

            InnerLoopPts.Add(new Vector2(-halfInnerW, -halfInnerH));
            InnerLoopNormals.Add(new Vector2(-1f, 0f));
            OuterLoopPts.Add(new Vector2(-halfInnerW - safeBorder, -halfInnerH));
            OuterLoopNormals.Add(new Vector2(-1f, 0f));

            ClearBuffers();

            int count = OuterLoopPts.Count;

            int r0 = Vertices.Count;
            for (int i = 0; i < count; i++)
            {
                Vector2 p = OuterLoopPts[i];
                Vector2 n = OuterLoopNormals[i];
                AddPlanarVertex(new Vector3(p.x, 0f, p.y), new Vector3(n.x, 0f, n.y), outerW, outerH);
            }

            int r1 = Vertices.Count;
            for (int i = 0; i < count; i++)
            {
                Vector2 p = OuterLoopPts[i];
                Vector2 n = OuterLoopNormals[i];
                AddPlanarVertex(new Vector3(p.x, shoulderY, p.y), new Vector3(n.x, 0f, n.y), outerW, outerH);
            }

            int r2 = Vertices.Count;
            for (int i = 0; i < count; i++)
            {
                Vector2 p = OuterLoopPts[i] - (OuterLoopNormals[i] * bevel);
                AddPlanarVertex(new Vector3(p.x, safeHeight, p.y), Vector3.up, outerW, outerH);
            }

            int r3 = Vertices.Count;
            for (int i = 0; i < count; i++)
            {
                Vector2 p = InnerLoopPts[i] + (InnerLoopNormals[i] * bevel);
                AddPlanarVertex(new Vector3(p.x, safeHeight, p.y), Vector3.up, outerW, outerH);
            }

            int r4 = Vertices.Count;
            for (int i = 0; i < count; i++)
            {
                Vector2 p = InnerLoopPts[i];
                Vector2 n = InnerLoopNormals[i];
                AddPlanarVertex(new Vector3(p.x, shoulderY, p.y), new Vector3(-n.x, 0f, -n.y), outerW, outerH);
            }

            int r5 = Vertices.Count;
            for (int i = 0; i < count; i++)
            {
                Vector2 p = InnerLoopPts[i];
                Vector2 n = InnerLoopNormals[i];
                AddPlanarVertex(new Vector3(p.x, 0f, p.y), new Vector3(-n.x, 0f, -n.y), outerW, outerH);
            }

            ConnectOpenStrip(r0, r1, count);
            ConnectOpenStrip(r1, r2, count);
            ConnectOpenStrip(r2, r3, count);
            ConnectOpenStrip(r3, r4, count);
            ConnectOpenStrip(r4, r5, count);

            // Bịt kín 2 mặt cắt cuối ở cạnh đáy (-Z) tại đầu phải (i = 0) và đầu trái (i = count - 1).
            AddWallEndCap(r0, r1, r2, r3, r4, r5, 0, reverseWinding: true, outerW, outerH);
            AddWallEndCap(r0, r1, r2, r3, r4, r5, count - 1, reverseWinding: false, outerW, outerH);

            ApplyBuffers(target);
        }

        private static void ConnectOpenStrip(int ringAStart, int ringBStart, int count)
        {
            for (int i = 0; i < count - 1; i++)
            {
                int a0 = ringAStart + i;
                int a1 = ringAStart + i + 1;
                int b0 = ringBStart + i;
                int b1 = ringBStart + i + 1;

                AddTriangle(a0, b0, b1);
                AddTriangle(a0, b1, a1);
            }
        }

        private static void AddWallEndCap(
            int r0, int r1, int r2, int r3, int r4, int r5,
            int index, bool reverseWinding, float width, float depth)
        {
            int capBase = Vertices.Count;
            AddPlanarVertex(Vertices[r0 + index], Vector3.back, width, depth);
            AddPlanarVertex(Vertices[r1 + index], Vector3.back, width, depth);
            AddPlanarVertex(Vertices[r2 + index], Vector3.back, width, depth);
            AddPlanarVertex(Vertices[r3 + index], Vector3.back, width, depth);
            AddPlanarVertex(Vertices[r4 + index], Vector3.back, width, depth);
            AddPlanarVertex(Vertices[r5 + index], Vector3.back, width, depth);

            if (reverseWinding)
            {
                AddTriangle(capBase + 5, capBase + 4, capBase + 3);
                AddTriangle(capBase + 5, capBase + 3, capBase + 2);
                AddTriangle(capBase + 5, capBase + 2, capBase + 1);
                AddTriangle(capBase + 5, capBase + 1, capBase + 0);
            }
            else
            {
                AddTriangle(capBase + 0, capBase + 1, capBase + 2);
                AddTriangle(capBase + 0, capBase + 2, capBase + 3);
                AddTriangle(capBase + 0, capBase + 3, capBase + 4);
                AddTriangle(capBase + 0, capBase + 4, capBase + 5);
            }
        }

        /// <summary>Uốn tiết diện tường thẳng một góc 90° quanh mép trong của khung.</summary>
        internal static Mesh BendWallTileCorner(Mesh straightTile, Quaternion sourceRotation, float innerRadius)
        {
            const int segments = 16;
            // Mẫu mở về phía -X, có tiết diện giống nhau tại hai đầu Z = ±0.5.
            Vector3[] sourceVertices = straightTile.vertices;
            Vector3[] sourceNormals = straightTile.normals;
            Vector2[] sourceUvs = straightTile.uv;
            int[] sourceTriangles = straightTile.triangles;

            ClearBuffers();
            for (int segment = 0; segment < segments; segment++)
            {
                int first = Vertices.Count;
                for (int i = 0; i < sourceVertices.Length; i++)
                {
                    Vector3 point = sourceRotation * sourceVertices[i];
                    Vector3 normal = sourceRotation * sourceNormals[i];
                    float along = segment + (point.z >= 0f ? 1f : 0f);
                    float angle = along * (Mathf.PI * 0.5f / segments);
                    Vector3 radial = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle));
                    Vector3 tangent = new Vector3(-radial.z, 0f, radial.x);
                    float radius = innerRadius + point.x + 0.5f;
                    Vertices.Add((radial * radius) + (Vector3.up * point.y));
                    Normals.Add((radial * normal.x) + (Vector3.up * normal.y) + (tangent * normal.z));
                    Uvs.Add(sourceUvs[i]);
                    Colors.Add(Color.white);
                }

                foreach (int index in sourceTriangles)
                {
                    Triangles.Add(first + index);
                }
            }

            Mesh mesh = new Mesh { name = straightTile.name + "_RoundedBend" };
            ApplyBuffers(mesh);
            return mesh;
        }

        /// <summary>
        /// Tạo tấm đặc bo góc (mặt trên + mép vát nhẹ + thành bên) cao <paramref name="height"/>, đáy ở y = 0, tâm XZ ở 0.
        /// Dùng làm lòng panel.
        /// </summary>
        public static Mesh RoundedRectPlate(Vector2 size, float cornerRadius, float height, int cornerSegments)
        {
            Mesh mesh = new Mesh();
            mesh.name = "Procedural_RoundedRectPlate";
            FillRoundedRectPlate(mesh, size, cornerRadius, height, cornerSegments);
            return mesh;
        }

        /// <summary>
        /// Điền lại dữ liệu tấm đặc bo góc vào <paramref name="target"/> (tái sử dụng mesh).
        /// </summary>
        public static void FillRoundedRectPlate(
            Mesh target,
            Vector2 size,
            float cornerRadius,
            float height,
            int cornerSegments)
        {
            if (target == null)
            {
                return;
            }

            float w = Mathf.Max(MinExtent * 2f, size.x);
            float h = Mathf.Max(MinExtent * 2f, size.y);
            float r = Mathf.Clamp(cornerRadius, 0f, Mathf.Min(w, h) * 0.5f);
            float safeHeight = Mathf.Max(MinExtent, height);
            int s = Mathf.Clamp(cornerSegments, MinRectCornerSegments, MaxRectCornerSegments);

            float bevel = Mathf.Min(safeHeight * 0.25f, Mathf.Min(w, h) * 0.1f);
            float shoulderY = safeHeight - bevel;

            BuildRoundedRectLoop(w, h, r, s, OuterLoopPts, OuterLoopNormals);

            ClearBuffers();

            int loopCount = OuterLoopPts.Count;

            // Đỉnh tâm mặt trên ở chỉ số 0.
            int centerIndex = Vertices.Count;
            AddPlanarVertex(new Vector3(0f, safeHeight, 0f), Vector3.up, w, h);

            int r0 = Vertices.Count;
            for (int i = 0; i < loopCount; i++)
            {
                Vector2 p = OuterLoopPts[i];
                Vector2 n = OuterLoopNormals[i];
                AddPlanarVertex(new Vector3(p.x, 0f, p.y), new Vector3(n.x, 0f, n.y), w, h);
            }

            int r1 = Vertices.Count;
            for (int i = 0; i < loopCount; i++)
            {
                Vector2 p = OuterLoopPts[i];
                Vector2 n = OuterLoopNormals[i];
                AddPlanarVertex(new Vector3(p.x, shoulderY, p.y), new Vector3(n.x, 0f, n.y), w, h);
            }

            int r2 = Vertices.Count;
            for (int i = 0; i < loopCount; i++)
            {
                Vector2 p = OuterLoopPts[i] - (OuterLoopNormals[i] * bevel);
                AddPlanarVertex(new Vector3(p.x, safeHeight, p.y), Vector3.up, w, h);
            }

            ConnectLoopStrip(r0, r1, loopCount);
            ConnectLoopStrip(r1, r2, loopCount);

            // Quạt mặt phẳng trên (+Y).
            for (int i = 0; i < loopCount; i++)
            {
                int iNext = (i + 1) % loopCount;
                AddTriangle(centerIndex, r2 + iNext, r2 + i);
            }

            ApplyBuffers(target);
        }

        private static void AppendBoxRing(
            Vector2 c0,
            Vector2 c1,
            Vector2 c2,
            Vector2 c3,
            float sx,
            float sz,
            float r,
            float centerY,
            float elev,
            int cornerSegments)
        {
            float cosE = Mathf.Cos(elev);
            float sinE = Mathf.Sin(elev);
            float y = centerY + (r * sinE);

            for (int q = 0; q < 4; q++)
            {
                Vector2 cornerCenter = q == 0 ? c0 : (q == 1 ? c1 : (q == 2 ? c2 : c3));
                float startAngle = q * (Mathf.PI * 0.5f);

                for (int k = 0; k <= cornerSegments; k++)
                {
                    float azim = startAngle + (((float)k / cornerSegments) * (Mathf.PI * 0.5f));
                    float cosA = Mathf.Cos(azim);
                    float sinA = Mathf.Sin(azim);

                    Vector3 normal = new Vector3(cosE * cosA, sinE, cosE * sinA);
                    Vector3 pos = new Vector3(
                        cornerCenter.x + (r * normal.x),
                        y,
                        cornerCenter.y + (r * normal.z));

                    AddBoxVertex(pos, normal, sx, sz);
                }
            }
        }

        private static void AddBoxVertex(Vector3 pos, Vector3 normal, float sx, float sz)
        {
            Vertices.Add(pos);
            Normals.Add(normal);
            Uvs.Add(new Vector2((pos.x / sx) + 0.5f, (pos.z / sz) + 0.5f));
            Colors.Add(Color.white);
        }

        private static void AddPlanarVertex(Vector3 pos, Vector3 normal, float width, float depth)
        {
            Vertices.Add(pos);
            Normals.Add(normal);
            Uvs.Add(new Vector2((pos.x / width) + 0.5f, (pos.z / depth) + 0.5f));
            Colors.Add(Color.white);
        }

        private static void BuildRoundedRectLoop(
            float width,
            float height,
            float radius,
            int cornerSegments,
            List<Vector2> outPoints,
            List<Vector2> outNormals)
        {
            outPoints.Clear();
            outNormals.Clear();

            float cx = (width * 0.5f) - radius;
            float cz = (height * 0.5f) - radius;

            for (int q = 0; q < 4; q++)
            {
                float centerX = (q == 0 || q == 3) ? cx : -cx;
                float centerZ = (q == 0 || q == 1) ? cz : -cz;
                float startAngle = q * (Mathf.PI * 0.5f);

                for (int k = 0; k <= cornerSegments; k++)
                {
                    float angle = startAngle + (((float)k / cornerSegments) * (Mathf.PI * 0.5f));
                    float cosA = Mathf.Cos(angle);
                    float sinA = Mathf.Sin(angle);

                    outPoints.Add(new Vector2(centerX + (radius * cosA), centerZ + (radius * sinA)));
                    outNormals.Add(new Vector2(cosA, sinA));
                }
            }
        }

        private static void ConnectLoopStrip(int ringAStart, int ringBStart, int count)
        {
            for (int i = 0; i < count; i++)
            {
                int iNext = (i + 1) % count;
                int a0 = ringAStart + i;
                int a1 = ringAStart + iNext;
                int b0 = ringBStart + i;
                int b1 = ringBStart + iNext;

                AddTriangle(a0, b0, b1);
                AddTriangle(a0, b1, a1);
            }
        }

        private static void AddTriangle(int i0, int i1, int i2)
        {
            Triangles.Add(i0);
            Triangles.Add(i1);
            Triangles.Add(i2);
        }

        private static void ClearBuffers()
        {
            Vertices.Clear();
            Normals.Clear();
            Uvs.Clear();
            Colors.Clear();
            Triangles.Clear();
        }

        private static void ApplyBuffers(Mesh target)
        {
            target.Clear();
            target.SetVertices(Vertices);
            target.SetNormals(Normals);
            target.SetUVs(0, Uvs);
            target.SetColors(Colors);
            target.SetTriangles(Triangles, 0, true);
            target.RecalculateBounds();
        }
        /// <summary>
        /// Khối ô tranh đầu bo tròn rộng (bo cả mép trên lẫn góc theo <paramref name="roundRatio"/> × nửa bề ngang),
        /// góc đứng và mép đáy cũng bo cùng bán kính (4 ô gặp nhau để hở khe nhỏ). Đáy 1 × 1 tâm ở gốc, cao từ y = 0 tới <paramref name="height"/>, không có mặt đáy.
        /// </summary>
        public static Mesh PictureCell(float height, float roundRatio, int bevelSegments, int cornerSegments, int wallSegments)
        {
            const float half = 0.5f;
            float r = half * Mathf.Clamp(roundRatio, 0.05f, 1f);
            height = Mathf.Max((2f * r) + MinExtent, height);
            bevelSegments = Mathf.Max(1, bevelSegments);
            cornerSegments = Mathf.Max(1, cornerSegments);
            wallSegments = Mathf.Max(1, wallSegments);

            // Chu vi: mỗi góc 1 cung 90°, giữa các góc là cạnh thẳng; (hướng pháp tuyến ngang, dấu góc).
            var dirs = new List<Vector2>();
            var signs = new List<Vector2>();
            Vector2[] corners = { new Vector2(1, 1), new Vector2(-1, 1), new Vector2(-1, -1), new Vector2(1, -1) };
            for (int c = 0; c < 4; c++)
            {
                for (int i = 0; i <= cornerSegments; i++)
                {
                    float a = (c * 90f + (90f * i / cornerSegments)) * Mathf.Deg2Rad;
                    dirs.Add(new Vector2(Mathf.Cos(a), Mathf.Sin(a)));
                    signs.Add(corners[c]);
                }
            }

            int ringSize = dirs.Count;
            // Mỗi vòng: (nửa bề ngang, bán kính góc, độ cao, góc vát). Mép đáy bo (góc vát -90° → 0°), thân thẳng, mép trên bo.
            var rings = new List<Vector4>();
            for (int i = 0; i <= bevelSegments; i++)
            {
                float a = (i - bevelSegments) * Mathf.PI * 0.5f / bevelSegments;
                float k = r * Mathf.Cos(a);
                rings.Add(new Vector4(half - r + k, k, r + (r * Mathf.Sin(a)), a));
            }

            for (int i = 1; i <= wallSegments; i++)
            {
                float t = (float)i / wallSegments;
                rings.Add(new Vector4(half, r, r + ((height - (2f * r)) * t), 0f));
            }

            for (int i = 1; i <= bevelSegments; i++)
            {
                float a = i * Mathf.PI * 0.5f / bevelSegments;
                float k = r * Mathf.Cos(a);
                rings.Add(new Vector4(half - r + k, k, height - r + (r * Mathf.Sin(a)), a));
            }

            var verts = new List<Vector3>();
            var normals = new List<Vector3>();
            var uvs = new List<Vector2>();
            foreach (Vector4 ring in rings)
            {
                for (int j = 0; j < ringSize; j++)
                {
                    Vector2 center = signs[j] * (ring.x - ring.y);
                    Vector2 p = center + (dirs[j] * ring.y);
                    verts.Add(new Vector3(p.x, ring.z, p.y));
                    float cos = Mathf.Cos(ring.w);
                    normals.Add(new Vector3(dirs[j].x * cos, Mathf.Sin(ring.w), dirs[j].y * cos).normalized);
                    uvs.Add(new Vector2((float)j / ringSize, ring.z / height));
                }
            }

            var tris = new List<int>();
            for (int ri = 0; ri < rings.Count - 1; ri++)
            {
                int lo = ri * ringSize;
                int hi = lo + ringSize;
                for (int j = 0; j < ringSize; j++)
                {
                    int jn = (j + 1) % ringSize;
                    AddOrientedTriangle(verts, normals, tris, lo + j, lo + jn, hi + jn);
                    AddOrientedTriangle(verts, normals, tris, lo + j, hi + jn, hi + j);
                }
            }

            // Nắp phẳng: quạt từ tâm tới vòng trên cùng.
            int capCenter = verts.Count;
            verts.Add(new Vector3(0f, height, 0f));
            normals.Add(Vector3.up);
            uvs.Add(new Vector2(0.5f, 1f));
            int top = (rings.Count - 1) * ringSize;
            for (int j = 0; j < ringSize; j++)
            {
                AddOrientedTriangle(verts, normals, tris, capCenter, top + j, top + ((j + 1) % ringSize));
            }

            var mesh = new Mesh { name = "Procedural_PictureCell" };
            mesh.SetVertices(verts);
            mesh.SetNormals(normals);
            mesh.SetUVs(0, uvs);
            var white = new List<Color>(verts.Count);
            for (int i = 0; i < verts.Count; i++) white.Add(Color.white);
            mesh.SetColors(white);
            mesh.SetTriangles(tris, 0, true);
            mesh.RecalculateBounds();
            return mesh;
        }

        // Bỏ tam giác suy biến (góc vuông ở chân); đảo thứ tự đỉnh cho mặt trước cùng hướng pháp tuyến.
        private static void AddOrientedTriangle(List<Vector3> verts, List<Vector3> normals, List<int> tris, int a, int b, int c)
        {
            Vector3 cross = Vector3.Cross(verts[b] - verts[a], verts[c] - verts[a]);
            if (cross.sqrMagnitude < 1e-12f) return;
            bool flip = Vector3.Dot(cross, normals[a] + normals[b] + normals[c]) < 0f;
            tris.Add(a);
            tris.Add(flip ? c : b);
            tris.Add(flip ? b : c);
        }

        /// <summary>
        /// Tường 3D kiểu HoleOut: quét tiết diện (mặt trong đứng, vai bo tròn 2 bên, mặt ngoài đứng) dọc mọi đường biên giữa
        /// ô chơi được và ô chặn / ngoài lưới. Góc lồi: mặt trong vuông, mặt ngoài bo bán kính = <paramref name="thickness"/>;
        /// góc lõm bo <paramref name="concaveRadius"/>. Lưới <paramref name="cols"/> × <paramref name="rows"/> ô cỡ
        /// <paramref name="cellSize"/>, tâm lưới ở gốc, hàng 0 ở +Z, đỉnh ô y = 0. <paramref name="blocked"/> theo [hàng, cột], null = không có ô chặn.
        /// </summary>
        // Port từ HoleOut BoardShapeMesh.BuildRimWall (bỏ phần cổng).
        public static void FillRimWall(
            Mesh target,
            int cols,
            int rows,
            bool[,] blocked,
            float cellSize,
            float thickness,
            float top,
            float bottom,
            float bevel,
            float concaveRadius,
            int bevelSteps = 4,
            int arcSteps = 12)
        {
            if (target == null)
            {
                return;
            }

            // Tiết diện (x = dịch ra ngoài từ mép ô chơi được, y = độ cao) và pháp tuyến 2D.
            var profile = new List<Vector2> { new Vector2(0f, bottom) };
            var profileNormals = new List<Vector2> { Vector2.left };
            float shoulder = top - bevel;
            for (int i = 0; i <= bevelSteps; i++)
            {
                float a = i * Mathf.PI / (2 * bevelSteps);
                profile.Add(new Vector2(bevel * (1f - Mathf.Cos(a)), shoulder + (bevel * Mathf.Sin(a))));
                profileNormals.Add(new Vector2(-Mathf.Cos(a), Mathf.Sin(a)));
            }

            for (int i = 0; i <= bevelSteps; i++)
            {
                float a = i * Mathf.PI / (2 * bevelSteps);
                profile.Add(new Vector2(thickness - (bevel * (1f - Mathf.Sin(a))), shoulder + (bevel * Mathf.Cos(a))));
                profileNormals.Add(new Vector2(Mathf.Sin(a), Mathf.Cos(a)));
            }

            profile.Add(new Vector2(thickness, bottom));
            profileNormals.Add(Vector2.right);
            int stride = profile.Count;

            var vertices = new List<Vector3>();
            var normals = new List<Vector3>();
            var triangles = new List<int>();
            List<List<Vector2>> contours = ExtractWallContours(cols, rows, blocked, cellSize);
            for (int ci = 0; ci < contours.Count; ci++)
            {
                List<Vector2> corners = contours[ci];
                int n = corners.Count;
                ComputeCornerGeometry(corners, 0f, concaveRadius, out Vector2[] dirs, out float[] lengths, out bool[] convex, out float[] radii);

                for (int i = 0; i < n; i++)
                {
                    Vector2 p = corners[i];
                    Vector2 dPrev = dirs[(i + n - 1) % n];
                    Vector2 dNext = dirs[i];
                    var nPrev = new Vector2(dPrev.y, -dPrev.x);
                    float r = radii[i];
                    Vector2 center = p - (dPrev * r) + (dNext * r);

                    int arcStart = vertices.Count;
                    float a0 = convex[i] ? Mathf.Atan2(nPrev.y, nPrev.x) : Mathf.Atan2(-nPrev.y, -nPrev.x);
                    for (int s = 0; s <= arcSteps; s++)
                    {
                        float a = convex[i] ? a0 + (Mathf.PI * 0.5f * s / arcSteps) : a0 - (Mathf.PI * 0.5f * s / arcSteps);
                        var radial = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
                        Vector2 nOut = convex[i] ? radial : -radial;
                        for (int j = 0; j < stride; j++)
                        {
                            float arcR = Mathf.Max(0.002f, convex[i] ? r + profile[j].x : r - profile[j].x);
                            Vector2 pt = center + (radial * arcR);
                            vertices.Add(new Vector3(pt.x, profile[j].y, pt.y));
                            Vector2 pn = profileNormals[j];
                            normals.Add(new Vector3(nOut.x * pn.x, pn.y, nOut.y * pn.x).normalized);
                        }
                    }

                    EmitSweepQuads(arcStart, arcSteps + 1, stride, triangles);

                    // Đoạn tường thẳng từ sau góc i tới trước góc i + 1.
                    float t0 = radii[i];
                    float t1 = lengths[i] - radii[(i + 1) % n];
                    if (t1 - t0 <= 1e-4f)
                    {
                        continue;
                    }

                    var edgeOut = new Vector2(dNext.y, -dNext.x);
                    int segStart = vertices.Count;
                    for (int end = 0; end < 2; end++)
                    {
                        Vector2 basePt = p + (dNext * (end == 0 ? t0 : t1));
                        for (int j = 0; j < stride; j++)
                        {
                            Vector2 pt = basePt + (edgeOut * profile[j].x);
                            vertices.Add(new Vector3(pt.x, profile[j].y, pt.y));
                            Vector2 pn = profileNormals[j];
                            normals.Add(new Vector3(edgeOut.x * pn.x, pn.y, edgeOut.y * pn.x).normalized);
                        }
                    }

                    EmitSweepQuads(segStart, 2, stride, triangles);
                }
            }

            target.Clear();
            target.indexFormat = vertices.Count > 65000 ? UnityEngine.Rendering.IndexFormat.UInt32 : UnityEngine.Rendering.IndexFormat.UInt16;
            target.SetVertices(vertices);
            target.SetNormals(normals);
            target.SetTriangles(triangles, 0);
            target.RecalculateBounds();
        }

        /// <summary>
        /// Một khối liền cho mọi ô chặn: ô kề nhau gộp thành một khối (lỗ khoét giữa các ô chặn được giữ), góc lồi bo tròn
        /// <paramref name="convexRadius"/>, góc lõm bo mềm <paramref name="concaveRadius"/>, thành đứng + vai vát <paramref name="bevel"/>
        /// rồi mặt phẳng trên. Cùng quy ước lưới với <see cref="FillRimWall"/> (tâm lưới ở gốc, hàng 0 ở +Z, đáy khối y = 0, đỉnh y = <paramref name="height"/>).
        /// </summary>
        // Port từ HoleOut BoardShapeMesh.BuildBeveledPanel (vòng biên theo ô chặn thay vì ô chơi được).
        public static void FillSolidBlocks(
            Mesh target,
            int cols,
            int rows,
            bool[,] blocked,
            float cellSize,
            float height,
            float bevel,
            float convexRadius,
            float concaveRadius,
            int arcSteps = 8)
        {
            if (target == null)
            {
                return;
            }

            target.Clear();
            if (blocked == null)
            {
                return;
            }

            // ExtractWallContours lấy "ô chơi được" = ô không chặn: đảo mặt nạ để lấy biên của khối ô chặn.
            var open = new bool[rows, cols];
            bool any = false;
            for (int y = 0; y < rows; y++)
            {
                for (int x = 0; x < cols; x++)
                {
                    open[y, x] = !blocked[y, x];
                    any |= blocked[y, x];
                }
            }

            if (!any)
            {
                return;
            }

            var vertices = new List<Vector3>();
            var triangles = new List<int>();
            var outerTopLoops = new List<List<Vector2>>();
            var holeTopLoops = new List<List<Vector2>>();
            float safeBevel = Mathf.Clamp(bevel, 0f, Mathf.Max(0f, height - 0.001f));
            List<List<Vector2>> contours = ExtractWallContours(cols, rows, open, cellSize);
            for (int ci = 0; ci < contours.Count; ci++)
            {
                List<Vector2> outerRing = SampleFilletLoop(contours[ci], 0f, convexRadius, concaveRadius, arcSteps);
                List<Vector2> topRing = SampleFilletLoop(contours[ci], -safeBevel, convexRadius, concaveRadius, arcSteps);
                int n = outerRing.Count;
                if (n < 3)
                {
                    continue;
                }

                // Thành bên 3 vòng: đáy -> vai vát -> mép trên.
                int baseIdx = vertices.Count;
                for (int i = 0; i < n; i++) vertices.Add(new Vector3(outerRing[i].x, 0f, outerRing[i].y));
                for (int i = 0; i < n; i++) vertices.Add(new Vector3(outerRing[i].x, height - safeBevel, outerRing[i].y));
                for (int i = 0; i < n; i++) vertices.Add(new Vector3(topRing[i].x, height, topRing[i].y));
                for (int ring = 0; ring < 2; ring++)
                {
                    int r0 = baseIdx + (ring * n);
                    int r1 = r0 + n;
                    for (int i = 0; i < n; i++)
                    {
                        int ni = (i + 1) % n;
                        triangles.Add(r0 + i); triangles.Add(r1 + i); triangles.Add(r0 + ni);
                        triangles.Add(r0 + ni); triangles.Add(r1 + i); triangles.Add(r1 + ni);
                    }
                }

                List<Vector2> dedupTop = DeduplicateLoop(topRing);
                if (dedupTop.Count >= 3)
                {
                    if (SignedArea(contours[ci]) < 0f) holeTopLoops.Add(dedupTop);
                    else outerTopLoops.Add(dedupTop);
                }
            }

            // Gắn từng lỗ vào vòng ngoài nhỏ nhất chứa nó rồi cắt tai cho mặt trên.
            var holesPerOuter = new List<List<Vector2>>[outerTopLoops.Count];
            for (int i = 0; i < outerTopLoops.Count; i++) holesPerOuter[i] = new List<List<Vector2>>();
            for (int h = 0; h < holeTopLoops.Count; h++)
            {
                int owner = -1;
                float bestArea = float.MaxValue;
                for (int o = 0; o < outerTopLoops.Count; o++)
                {
                    if (!PointInPolygon(holeTopLoops[h][0], outerTopLoops[o]))
                    {
                        continue;
                    }

                    float area = Mathf.Abs(SignedArea(outerTopLoops[o]));
                    if (area < bestArea)
                    {
                        bestArea = area;
                        owner = o;
                    }
                }

                if (owner >= 0) holesPerOuter[owner].Add(holeTopLoops[h]);
            }

            for (int o = 0; o < outerTopLoops.Count; o++)
            {
                List<Vector2> merged = MergeHoles(outerTopLoops[o], holesPerOuter[o]);
                int capStart = vertices.Count;
                for (int i = 0; i < merged.Count; i++) vertices.Add(new Vector3(merged[i].x, height, merged[i].y));
                TriangulatePolygon(merged, capStart, triangles);
            }

            target.indexFormat = vertices.Count > 65000 ? UnityEngine.Rendering.IndexFormat.UInt32 : UnityEngine.Rendering.IndexFormat.UInt16;
            target.SetVertices(vertices);
            target.SetTriangles(triangles, 0);
            target.RecalculateNormals();
            var white = new List<Color>(vertices.Count);
            for (int i = 0; i < vertices.Count; i++) white.Add(Color.white);
            target.SetColors(white);
            target.RecalculateBounds();
        }

        /// <summary>
        /// Các vòng biên (đỉnh góc vuông, đã bỏ đỉnh thẳng hàng) giữa ô chơi được và ô chặn / ngoài lưới; ô chơi được nằm bên trái
        /// khi đi theo vòng (nhìn từ +Y). <paramref name="blocked"/> theo [hàng, cột], null = không có ô chặn.
        /// </summary>
        // Port từ HoleOut BoardShapeMesh.ExtractContours.
        public static List<List<Vector2>> ExtractWallContours(int cols, int rows, bool[,] blocked, float cellSize)
        {
            int stride = cols + 1;
            var outgoing = new Dictionary<int, List<(int to, int dir)>>();

            void AddEdge(int x0, int y0, int x1, int y1, int dir)
            {
                int k0 = x0 + (y0 * stride);
                if (!outgoing.TryGetValue(k0, out List<(int to, int dir)> list))
                {
                    outgoing[k0] = list = new List<(int to, int dir)>(2);
                }

                list.Add((x1 + (y1 * stride), dir));
            }

            bool Playable(int x, int y) => x >= 0 && x < cols && y >= 0 && y < rows && (blocked == null || !blocked[y, x]);

            // Mã hướng trong mặt XZ: 0 = +X, 1 = +Z (hàng giảm), 2 = -X, 3 = -Z (hàng tăng).
            for (int y = 0; y < rows; y++)
            {
                for (int x = 0; x < cols; x++)
                {
                    if (!Playable(x, y))
                    {
                        continue;
                    }

                    if (!Playable(x, y + 1)) AddEdge(x, y + 1, x + 1, y + 1, 0);
                    if (!Playable(x + 1, y)) AddEdge(x + 1, y + 1, x + 1, y, 1);
                    if (!Playable(x, y - 1)) AddEdge(x + 1, y, x, y, 2);
                    if (!Playable(x - 1, y)) AddEdge(x, y, x, y + 1, 3);
                }
            }

            var contours = new List<List<Vector2>>();
            var used = new HashSet<(int from, int to)>();
            float halfW = cols * 0.5f;
            float halfH = rows * 0.5f;
            Vector2 ToLocal(int key) => new Vector2(((key % stride) - halfW) * cellSize, (halfH - (key / stride)) * cellSize);

            foreach (KeyValuePair<int, List<(int to, int dir)>> kv in outgoing)
            {
                int startKey = kv.Key;
                foreach ((int to, int dir) first in kv.Value)
                {
                    if (!used.Add((startKey, first.to)))
                    {
                        continue;
                    }

                    var raw = new List<Vector2> { ToLocal(startKey) };
                    int next = first.to;
                    int dir = first.dir;
                    while (next != startKey)
                    {
                        int cur = next;
                        raw.Add(ToLocal(cur));
                        List<(int to, int dir)> cands = outgoing[cur];
                        // Đỉnh yên ngựa (2 cạnh đi ra): ưu tiên rẽ phải để các vòng không tự cắt.
                        int chosenTo = -1;
                        int chosenDir = -1;
                        int bestRank = 99;
                        for (int i = 0; i < cands.Count; i++)
                        {
                            if (used.Contains((cur, cands[i].to)))
                            {
                                continue;
                            }

                            int turn = (cands[i].dir - dir + 4) & 3;
                            int rank = turn == 3 ? 0 : turn == 0 ? 1 : 2;
                            if (rank < bestRank)
                            {
                                bestRank = rank;
                                chosenTo = cands[i].to;
                                chosenDir = cands[i].dir;
                            }
                        }

                        if (chosenTo < 0)
                        {
                            break;
                        }

                        used.Add((cur, chosenTo));
                        next = chosenTo;
                        dir = chosenDir;
                    }

                    // Bỏ đỉnh thẳng hàng.
                    var simplified = new List<Vector2>(raw.Count);
                    for (int i = 0; i < raw.Count; i++)
                    {
                        Vector2 prev = raw[(i + raw.Count - 1) % raw.Count];
                        Vector2 curr = raw[i];
                        Vector2 nxt = raw[(i + 1) % raw.Count];
                        if (Mathf.Abs(Cross2(curr - prev, nxt - curr)) > 1e-4f)
                        {
                            simplified.Add(curr);
                        }
                    }

                    if (simplified.Count >= 4)
                    {
                        contours.Add(simplified);
                    }
                }
            }

            return contours;
        }

        // Hướng cạnh, độ dài, góc lồi / lõm và bán kính bo từng góc; kẹp bán kính khi 2 góc kề nhau vượt chiều dài cạnh.
        // Port từ HoleOut BoardShapeMesh.ComputeCornerGeometry.
        private static void ComputeCornerGeometry(
            List<Vector2> corners,
            float convexRadius,
            float concaveRadius,
            out Vector2[] dirs,
            out float[] lengths,
            out bool[] convex,
            out float[] radii)
        {
            int n = corners.Count;
            dirs = new Vector2[n];
            lengths = new float[n];
            convex = new bool[n];
            radii = new float[n];
            for (int i = 0; i < n; i++)
            {
                Vector2 edge = corners[(i + 1) % n] - corners[i];
                lengths[i] = edge.magnitude;
                dirs[i] = lengths[i] > 1e-5f ? edge / lengths[i] : Vector2.right;
            }

            for (int i = 0; i < n; i++)
            {
                convex[i] = Cross2(dirs[(i + n - 1) % n], dirs[i]) > 0f;
                radii[i] = convex[i] ? convexRadius : concaveRadius;
            }

            for (int i = 0; i < n; i++)
            {
                int ni = (i + 1) % n;
                float sum = radii[i] + radii[ni];
                float maxSum = lengths[i] - 0.002f;
                if (sum > maxSum && sum > 1e-5f)
                {
                    float k = Mathf.Max(0f, maxSum / sum);
                    radii[i] *= k;
                    radii[ni] *= k;
                }
            }
        }

        // Vòng biên đã bo góc, dịch ra ngoài <paramref name="offset"/> (âm = thụt vào); mỗi góc là 1 cung arcSteps + 1 điểm.
        // Port từ HoleOut BoardShapeMesh.SampleOffsetLoop.
        private static List<Vector2> SampleFilletLoop(List<Vector2> corners, float offset, float convexRadius, float concaveRadius, int arcSteps)
        {
            int n = corners.Count;
            ComputeCornerGeometry(corners, convexRadius, concaveRadius, out Vector2[] dirs, out _, out bool[] convex, out float[] radii);
            var result = new List<Vector2>(n * (arcSteps + 1));
            for (int i = 0; i < n; i++)
            {
                Vector2 dPrev = dirs[(i + n - 1) % n];
                Vector2 dNext = dirs[i];
                var nPrev = new Vector2(dPrev.y, -dPrev.x);
                float r = radii[i];
                Vector2 center = corners[i] - (dPrev * r) + (dNext * r);
                float arcR = Mathf.Max(0.002f, convex[i] ? r + offset : r - offset);
                float a0 = convex[i] ? Mathf.Atan2(nPrev.y, nPrev.x) : Mathf.Atan2(-nPrev.y, -nPrev.x);
                for (int s = 0; s <= arcSteps; s++)
                {
                    float a = convex[i] ? a0 + (Mathf.PI * 0.5f * s / arcSteps) : a0 - (Mathf.PI * 0.5f * s / arcSteps);
                    result.Add(center + (new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * arcR));
                }
            }

            return result;
        }

        private static void EmitSweepQuads(int startVertex, int ringCount, int stride, List<int> triangles)
        {
            for (int r = 0; r < ringCount - 1; r++)
            {
                int r0 = startVertex + (r * stride);
                int r1 = r0 + stride;
                for (int j = 0; j < stride - 1; j++)
                {
                    int a = r0 + j;
                    int b = a + 1;
                    int c = r1 + j;
                    int d = c + 1;
                    triangles.Add(a); triangles.Add(c); triangles.Add(d);
                    triangles.Add(a); triangles.Add(d); triangles.Add(b);
                }
            }
        }

        // ---- Hình học 2D cho mặt trên khối (cắt tai + nối lỗ); port từ HoleOut BoardShapeMesh ----

        private static float Cross2(Vector2 a, Vector2 b) => (a.x * b.y) - (a.y * b.x);

        private static float SignedArea(List<Vector2> pts)
        {
            float sum = 0f;
            for (int i = 0; i < pts.Count; i++)
            {
                Vector2 a = pts[i];
                Vector2 b = pts[(i + 1) % pts.Count];
                sum += (a.x * b.y) - (b.x * a.y);
            }

            return sum * 0.5f;
        }

        private static List<Vector2> DeduplicateLoop(List<Vector2> pts)
        {
            var res = new List<Vector2>(pts.Count);
            for (int i = 0; i < pts.Count; i++)
            {
                if (res.Count == 0 || (pts[i] - res[res.Count - 1]).sqrMagnitude > 1e-6f)
                {
                    res.Add(pts[i]);
                }
            }

            while (res.Count > 1 && (res[0] - res[res.Count - 1]).sqrMagnitude <= 1e-6f)
            {
                res.RemoveAt(res.Count - 1);
            }

            return res;
        }

        private static bool PointInPolygon(Vector2 p, List<Vector2> poly)
        {
            bool inside = false;
            for (int i = 0, j = poly.Count - 1; i < poly.Count; j = i++)
            {
                Vector2 a = poly[i];
                Vector2 b = poly[j];
                if ((a.y > p.y) != (b.y > p.y) && p.x < (((b.x - a.x) * (p.y - a.y)) / (b.y - a.y)) + a.x)
                {
                    inside = !inside;
                }
            }

            return inside;
        }

        private static bool PointInTriangle(Vector2 p, Vector2 a, Vector2 b, Vector2 c)
        {
            float s1 = Cross2(b - a, p - a);
            float s2 = Cross2(c - b, p - b);
            float s3 = Cross2(a - c, p - c);
            bool hasNeg = s1 < -1e-6f || s2 < -1e-6f || s3 < -1e-6f;
            bool hasPos = s1 > 1e-6f || s2 > 1e-6f || s3 > 1e-6f;
            return !(hasNeg && hasPos);
        }

        private static List<Vector2> MergeHoles(List<Vector2> outer, List<List<Vector2>> holes)
        {
            var poly = new List<Vector2>(outer);
            if (holes == null || holes.Count == 0)
            {
                return poly;
            }

            // Nối lỗ có đỉnh phải nhất lớn nhất trước để tia +X không cắt lỗ chưa nối.
            var ordered = new List<(List<Vector2> hole, int maxIdx, float maxX)>(holes.Count);
            for (int h = 0; h < holes.Count; h++)
            {
                List<Vector2> hole = holes[h];
                int m = 0;
                for (int i = 1; i < hole.Count; i++)
                {
                    if (hole[i].x > hole[m].x) m = i;
                }

                ordered.Add((hole, m, hole[m].x));
            }

            ordered.Sort((a, b) => b.maxX.CompareTo(a.maxX));
            for (int h = 0; h < ordered.Count; h++)
            {
                List<Vector2> hole = ordered[h].hole;
                int mIdx = ordered[h].maxIdx;
                int bridgeIdx = FindVisibleBridgeVertex(poly, hole[mIdx]);
                if (bridgeIdx < 0)
                {
                    continue;
                }

                var merged = new List<Vector2>(poly.Count + hole.Count + 2);
                for (int i = 0; i <= bridgeIdx; i++) merged.Add(poly[i]);
                for (int i = 0; i < hole.Count; i++) merged.Add(hole[(mIdx + i) % hole.Count]);
                merged.Add(hole[mIdx]);
                merged.Add(poly[bridgeIdx]);
                for (int i = bridgeIdx + 1; i < poly.Count; i++) merged.Add(poly[i]);
                poly = merged;
            }

            return poly;
        }

        private static int FindVisibleBridgeVertex(List<Vector2> poly, Vector2 m)
        {
            const float eps = 1e-5f;
            int n = poly.Count;
            float bestX = float.MaxValue;
            int hitEdge = -1;
            int exactVert = -1;
            for (int i = 0; i < n; i++)
            {
                Vector2 a = poly[i];
                Vector2 b = poly[(i + 1) % n];
                if (Mathf.Abs(a.y - m.y) <= eps && a.x >= m.x - eps && a.x < bestX)
                {
                    bestX = a.x;
                    hitEdge = i;
                    exactVert = i;
                    continue;
                }

                bool crosses = (a.y <= m.y && b.y > m.y) || (b.y <= m.y && a.y > m.y);
                if (!crosses)
                {
                    continue;
                }

                float t = (m.y - a.y) / (b.y - a.y);
                float ix = a.x + (t * (b.x - a.x));
                if (ix < m.x - eps || ix >= bestX)
                {
                    continue;
                }

                bestX = ix;
                hitEdge = i;
                exactVert = t < eps ? i : t > 1f - eps ? (i + 1) % n : -1;
            }

            if (exactVert >= 0)
            {
                return exactVert;
            }

            if (hitEdge < 0)
            {
                int fallback = 0;
                float bestDist = float.MaxValue;
                for (int i = 0; i < n; i++)
                {
                    float d = (poly[i] - m).sqrMagnitude;
                    if (d < bestDist)
                    {
                        bestDist = d;
                        fallback = i;
                    }
                }

                return fallback;
            }

            Vector2 ea = poly[hitEdge];
            Vector2 eb = poly[(hitEdge + 1) % n];
            int pIdx = ea.x >= eb.x ? hitEdge : (hitEdge + 1) % n;
            Vector2 p = poly[pIdx];
            var inter = new Vector2(bestX, m.y);
            int bestIdx = pIdx;
            float bestAngle = float.MaxValue;
            float bestDistSq = float.MaxValue;
            for (int i = 0; i < n; i++)
            {
                if (i == pIdx)
                {
                    continue;
                }

                Vector2 r = poly[i];
                if (r.x < m.x - eps || !PointInTriangle(r, m, inter, p))
                {
                    continue;
                }

                float angle = Mathf.Abs(Mathf.Atan2(r.y - m.y, r.x - m.x));
                float distSq = (r - m).sqrMagnitude;
                if (angle < bestAngle - 1e-5f || (Mathf.Abs(angle - bestAngle) <= 1e-5f && distSq < bestDistSq))
                {
                    bestAngle = angle;
                    bestDistSq = distSq;
                    bestIdx = i;
                }
            }

            return bestIdx;
        }

        private static void TriangulatePolygon(List<Vector2> poly, int vertexOffset, List<int> triangles)
        {
            int n = poly.Count;
            if (n < 3)
            {
                return;
            }

            var ring = new List<int>(n);
            for (int i = 0; i < n; i++) ring.Add(i);

            int guard = (n * n) + 16;
            while (ring.Count > 3 && guard-- > 0)
            {
                bool clipped = false;
                int count = ring.Count;
                for (int i = 0; i < count; i++)
                {
                    int iPrev = ring[(i + count - 1) % count];
                    int iCurr = ring[i];
                    int iNext = ring[(i + 1) % count];
                    Vector2 a = poly[iPrev];
                    Vector2 b = poly[iCurr];
                    Vector2 c = poly[iNext];
                    if (Cross2(b - a, c - b) <= 1e-6f)
                    {
                        continue;
                    }

                    bool hasInside = false;
                    for (int j = 0; j < count; j++)
                    {
                        int k = ring[j];
                        if (k == iPrev || k == iCurr || k == iNext)
                        {
                            continue;
                        }

                        Vector2 pt = poly[k];
                        if ((pt - a).sqrMagnitude < 1e-8f || (pt - b).sqrMagnitude < 1e-8f || (pt - c).sqrMagnitude < 1e-8f)
                        {
                            continue;
                        }

                        if (PointInTriangle(pt, a, b, c))
                        {
                            hasInside = true;
                            break;
                        }
                    }

                    if (hasInside)
                    {
                        continue;
                    }

                    triangles.Add(vertexOffset + iPrev);
                    triangles.Add(vertexOffset + iNext);
                    triangles.Add(vertexOffset + iCurr);
                    ring.RemoveAt(i);
                    clipped = true;
                    break;
                }

                if (clipped)
                {
                    continue;
                }

                // Không cắt được tai nào: bỏ 1 đỉnh thẳng hàng rồi thử lại, hết đỉnh như vậy thì dừng.
                bool removedDegenerate = false;
                for (int i = 0; i < ring.Count; i++)
                {
                    Vector2 a = poly[ring[(i + ring.Count - 1) % ring.Count]];
                    Vector2 b = poly[ring[i]];
                    Vector2 c = poly[ring[(i + 1) % ring.Count]];
                    if (Mathf.Abs(Cross2(b - a, c - b)) <= 1e-5f)
                    {
                        ring.RemoveAt(i);
                        removedDegenerate = true;
                        break;
                    }
                }

                if (!removedDegenerate)
                {
                    break;
                }
            }

            if (ring.Count == 3)
            {
                triangles.Add(vertexOffset + ring[0]);
                triangles.Add(vertexOffset + ring[2]);
                triangles.Add(vertexOffset + ring[1]);
            }
        }
    }
}
