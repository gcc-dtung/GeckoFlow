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
        /// chân vuông dần để 4 ô gặp nhau vẫn kín. Đáy 1 × 1 tâm ở gốc, cao từ y = 0 tới <paramref name="height"/>, không có mặt đáy.
        /// </summary>
        public static Mesh PictureCell(float height, float roundRatio, int bevelSegments, int cornerSegments, int wallSegments)
        {
            const float half = 0.5f;
            float r = half * Mathf.Clamp(roundRatio, 0.05f, 1f);
            height = Mathf.Max(r + MinExtent, height);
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
            // Mỗi vòng: (nửa bề ngang, bán kính góc, độ cao, góc vát). Thân: góc vuông ở chân → tròn sát mép bo.
            var rings = new List<Vector4>();
            for (int i = 0; i <= wallSegments; i++)
            {
                float t = (float)i / wallSegments;
                rings.Add(new Vector4(half, r * t * t, (height - r) * t, 0f));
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
    }
}
