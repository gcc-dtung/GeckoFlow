using UnityEngine;

namespace SnackyGo.Features.Gameplay
{
    /// <summary>
    /// Toán học căn khung và chuyển đổi tọa độ ô lưới ↔ thế giới XZ cho <see cref="BoardView"/>.
    /// Quy ước: hàng 0 ở mép trên (+Z) tăng dần xuống dưới (-Z); cột 0 ở mép trái (-X) tăng dần sang phải (+X).
    /// </summary>
    public static class BoardGeometry
    {
        /// <summary>Lề tối thiểu ở mỗi cạnh bên trong vùng bảng (đơn vị thế giới, chừa chỗ cho viền dày).</summary>
        public const float DefaultMargin = 0.45f;

        /// <summary>Kích thước cạnh ô tối đa (đơn vị thế giới).</summary>
        public const float MaxCellSize = 2.2f;

        /// <summary>
        /// Thông số hình học của lưới bảng sau khi căn giữa trong vùng <c>Board</c> trên mặt phẳng XZ.
        /// </summary>
        public readonly struct Metrics
        {
            /// <summary>Số hàng của bảng.</summary>
            public readonly int Rows;

            /// <summary>Số cột của bảng.</summary>
            public readonly int Cols;

            /// <summary>Độ dài cạnh mỗi ô vuông (đơn vị thế giới).</summary>
            public readonly float CellSize;

            /// <summary>Tọa độ X mép trái của cột 0.</summary>
            public readonly float OriginX;

            /// <summary>Tọa độ Z mép trên của hàng 0.</summary>
            public readonly float TopZ;

            /// <summary>Khung bao thực tế của lưới trên mặt phẳng XZ (<c>x = minX</c>, <c>y = minZ</c>).</summary>
            public readonly Rect GridRect;

            /// <summary>Khởi tạo bộ thông số hình học lưới.</summary>
            public Metrics(int rows, int cols, float cellSize, float originX, float topZ)
            {
                Rows = rows;
                Cols = cols;
                CellSize = cellSize;
                OriginX = originX;
                TopZ = topZ;

                float gridWidth = cols * cellSize;
                float gridHeight = rows * cellSize;
                GridRect = new Rect(originX, topZ - gridHeight, gridWidth, gridHeight);
            }
        }

        /// <summary>
        /// Tính kích thước ô lớn nhất sao cho lưới <paramref name="cols"/> × <paramref name="rows"/>
        /// nằm gọn trong <paramref name="boardRect"/> (chừa lề <paramref name="margin"/> mỗi cạnh),
        /// chặn trần ở <paramref name="maxCellSize"/> và căn giữa trong vùng bảng.
        /// </summary>
        public static Metrics Compute(
            Rect boardRect,
            int rows,
            int cols,
            float margin = DefaultMargin,
            float maxCellSize = MaxCellSize)
        {
            if (rows <= 0 || cols <= 0)
            {
                return new Metrics(0, 0, 0f, boardRect.center.x, boardRect.center.y);
            }

            float safeMargin = Mathf.Max(0f, margin);
            float availWidth = Mathf.Max(0f, boardRect.width - (safeMargin * 2f));
            float availHeight = Mathf.Max(0f, boardRect.height - (safeMargin * 2f));

            float sizeByWidth = availWidth / cols;
            float sizeByHeight = availHeight / rows;
            float cellSize = Mathf.Min(sizeByWidth, sizeByHeight);

            if (maxCellSize > 0f && cellSize > maxCellSize)
            {
                cellSize = maxCellSize;
            }

            float gridWidth = cols * cellSize;
            float gridHeight = rows * cellSize;
            float originX = boardRect.center.x - (gridWidth * 0.5f);
            // Lưới bám mép trên vùng bảng (sát khay như HoleOut); chỗ dư dồn xuống dưới để bảng giãn xuống.
            float topZ = boardRect.yMax - safeMargin;

            return new Metrics(rows, cols, cellSize, originX, topZ);
        }

        /// <summary>
        /// Chuyển tọa độ ô lưới <paramref name="cell"/> sang tọa độ tâm ô trên thế giới ở độ cao <paramref name="y"/>.
        /// </summary>
        public static Vector3 CellToWorld(in Metrics metrics, Cell cell, float y = 0f)
        {
            float x = metrics.OriginX + ((cell.C + 0.5f) * metrics.CellSize);
            float z = metrics.TopZ - ((cell.R + 0.5f) * metrics.CellSize);
            return new Vector3(x, y, z);
        }

        /// <summary>
        /// Chuyển tọa độ thế giới XZ sang ô lưới tương ứng.
        /// Trả về <c>false</c> nếu điểm nằm ngoài biên lưới hoặc lưới chưa hợp lệ.
        /// </summary>
        public static bool TryWorldToCell(in Metrics metrics, Vector3 world, out Cell cell)
        {
            if (metrics.Rows <= 0 || metrics.Cols <= 0 || metrics.CellSize <= 0f)
            {
                cell = default;
                return false;
            }

            float localX = world.x - metrics.OriginX;
            float localZFromTop = metrics.TopZ - world.z;

            int col = Mathf.FloorToInt(localX / metrics.CellSize);
            int row = Mathf.FloorToInt(localZFromTop / metrics.CellSize);

            if (row < 0 || row >= metrics.Rows || col < 0 || col >= metrics.Cols)
            {
                cell = default;
                return false;
            }

            cell = new Cell(row, col);
            return true;
        }

        /// <summary>
        /// Chuyển tọa độ thế giới XZ sang ô lưới gần nhất bằng cách ép về biên lưới [0..Rows-1, 0..Cols-1].
        /// Dùng khi đang kéo ngón tay hơi trượt ra ngoài mép bảng.
        /// </summary>
        public static bool TryWorldToClampedCell(in Metrics metrics, Vector3 world, out Cell cell)
        {
            if (metrics.Rows <= 0 || metrics.Cols <= 0 || metrics.CellSize <= 0f)
            {
                cell = default;
                return false;
            }

            float localX = world.x - metrics.OriginX;
            float localZFromTop = metrics.TopZ - world.z;

            int col = Mathf.Clamp(Mathf.FloorToInt(localX / metrics.CellSize), 0, metrics.Cols - 1);
            int row = Mathf.Clamp(Mathf.FloorToInt(localZFromTop / metrics.CellSize), 0, metrics.Rows - 1);

            cell = new Cell(row, col);
            return true;
        }

        /// <summary>
        /// Tính bề rộng vòng tường bao ngoài quanh lưới (thu về <paramref name="maxMargin"/> nếu ô lớn hơn lề).
        /// </summary>
        public static float ComputePerimeterWidth(float cellSize, float maxMargin = DefaultMargin)
        {
            float safeCell = Mathf.Max(0f, cellSize);
            float safeMargin = Mathf.Max(0f, maxMargin);
            return Mathf.Min(safeCell, safeMargin);
        }

        /// <summary>
        /// Tính hình chữ nhật bệ đá căn giữa gốc tọa độ (0, 0) trên mặt phẳng XZ,
        /// bao trọn lưới <paramref name="rows"/> × <paramref name="cols"/> cùng vòng tường bao ngoài
        /// cộng thêm lề <paramref name="plinthMarginInCells"/> (theo số ô) ở mỗi phía.
        /// </summary>
        public static Rect ComputePlinthRect(
            int rows,
            int cols,
            float cellSize,
            float plinthMarginInCells,
            float wallMaxMargin = DefaultMargin)
        {
            if (rows <= 0 || cols <= 0 || cellSize <= 0f)
            {
                return Rect.zero;
            }

            float perimeterWidth = ComputePerimeterWidth(cellSize, wallMaxMargin);
            float safePlinthMargin = Mathf.Max(0f, plinthMarginInCells) * cellSize;
            float extraEachSide = perimeterWidth + safePlinthMargin;

            float width = (cols * cellSize) + (extraEachSide * 2f);
            float height = (rows * cellSize) + (extraEachSide * 2f);
            return new Rect(-width * 0.5f, -height * 0.5f, width, height);
        }

        /// <summary>
        /// Tính hình chữ nhật bệ đá trên mặt phẳng XZ theo <paramref name="metrics"/> của bảng,
        /// giữ nguyên tâm <see cref="Metrics.GridRect"/>.
        /// </summary>
        public static Rect ComputePlinthRect(
            in Metrics metrics,
            float plinthMarginInCells,
            float wallMaxMargin = DefaultMargin)
        {
            if (metrics.Rows <= 0 || metrics.Cols <= 0 || metrics.CellSize <= 0f)
            {
                Vector2 fallbackCenter = metrics.GridRect.center;
                return new Rect(fallbackCenter.x, fallbackCenter.y, 0f, 0f);
            }

            Rect local = ComputePlinthRect(
                metrics.Rows,
                metrics.Cols,
                metrics.CellSize,
                plinthMarginInCells,
                wallMaxMargin);
            Vector2 center = metrics.GridRect.center;
            return new Rect(
                center.x - (local.width * 0.5f),
                center.y - (local.height * 0.5f),
                local.width,
                local.height);
        }

        /// <summary>
        /// Tính hình chữ nhật bóng đổ mềm trên mặt phẳng XZ từ khung <paramref name="baseRect"/>:
        /// phóng theo <paramref name="shadowScale"/> và dịch về phía dưới màn hình (-Z) một đoạn <paramref name="shadowOffsetWorld"/>.
        /// </summary>
        public static Rect ComputeShadowRect(Rect baseRect, float shadowScale, float shadowOffsetWorld)
        {
            float safeScale = Mathf.Max(0f, shadowScale);
            float width = Mathf.Max(0f, baseRect.width) * safeScale;
            float height = Mathf.Max(0f, baseRect.height) * safeScale;
            float centerX = baseRect.center.x;
            float centerZ = baseRect.center.y - shadowOffsetWorld;
            return new Rect(centerX - (width * 0.5f), centerZ - (height * 0.5f), width, height);
        }
    }
}
