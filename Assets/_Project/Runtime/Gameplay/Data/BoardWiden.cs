namespace SnackyGo.Features.Gameplay
{
    /// <summary>
    /// Nới bảng thêm cột trống 2 bên (dời mọi đối tượng sang phải) để bảng lấp kín bề ngang khi bảng đang bị giới hạn theo chiều cao.
    /// </summary>
    public static class BoardWiden
    {
        /// <summary>Tỉ lệ màn tham chiếu khi gợi ý số cột (1080×1920).</summary>
        public const float ReferenceAspect = 1080f / 1920f;

        /// <summary>Cho phép ô bảng nhỏ đi tối đa chừng này so với lúc chưa nới.</summary>
        public const float MaxCellShrink = 0.97f;

        /// <summary>
        /// Gợi ý số cột thêm mỗi bên: lớn nhất mà cỡ ô bảng ở màn tham chiếu vẫn ≥ <see cref="MaxCellShrink"/> cỡ ô ban đầu
        /// và tổng số cột ≤ <see cref="LevelEditOps.MaxBoardCols"/>.
        /// </summary>
        public static int SuggestColumnsPerSide(LevelData level, PictureData picture)
        {
            if (level?.board == null) return 0;
            int rows = level.board.rows, cols = level.board.cols;
            float baseCell = CellSize(picture, rows, cols);
            int best = 0;
            for (int k = 1; cols + 2 * k <= LevelEditOps.MaxBoardCols; k++)
            {
                if (CellSize(picture, rows, cols + 2 * k) < baseCell * MaxCellShrink) break;
                best = k;
            }
            return best;
        }

        /// <summary>Cỡ ô bảng (đơn vị thế giới) ở màn tham chiếu.</summary>
        public static float CellSize(PictureData picture, int rows, int cols)
        {
            LayoutMath.LayoutResult layout = LayoutMath.Compute(ReferenceAspect, 0f, 0f,
                picture != null ? picture.width : 0, picture != null ? picture.height : 0, rows, cols);
            return BoardGeometry.Compute(layout.Board, rows, cols).CellSize;
        }

        /// <summary>Thêm <paramref name="perSide"/> cột trống mỗi bên; mọi tường / lỗ / tắc kè / vật / sàn dời sang phải.</summary>
        public static bool TryWiden(LevelData level, int perSide, out string error)
        {
            error = null;
            BoardData b = level?.board;
            if (b == null) { error = "Màn chưa có bảng."; return false; }
            if (perSide <= 0) { error = "Số cột mỗi bên phải > 0."; return false; }
            if (b.cols + 2 * perSide > LevelEditOps.MaxBoardCols)
            {
                error = $"Bảng {b.cols} cột + {2 * perSide} vượt tối đa {LevelEditOps.MaxBoardCols}.";
                return false;
            }

            if (b.walls != null) foreach (CellData w in b.walls) w.c += perSide;
            if (b.holes != null) foreach (HoleData h in b.holes) h.c += perSide;
            if (b.floors != null) foreach (FloorData f in b.floors) f.c += perSide;
            if (b.geckos != null) foreach (GeckoData g in b.geckos) if (g.cells != null) foreach (CellData c in g.cells) c.c += perSide;
            if (b.objects != null) foreach (ObjectData o in b.objects) if (o.cells != null) foreach (CellData c in o.cells) c.c += perSide;
            b.cols += 2 * perSide;
            return true;
        }
    }
}
