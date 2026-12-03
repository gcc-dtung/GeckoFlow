using UnityEngine;

namespace GeckoGo.Features.Gameplay
{
    /// <summary>
    /// Toán học bố cục màn chơi trên mặt phẳng thế giới XZ (y = 0) cho camera nhìn thẳng từ trên xuống.
    /// Quy ước (GDD 8.1): khung thiết kế 540×1000 px, 1 đơn vị thế giới = 1 ô bảng = 41 px thiết kế.
    /// </summary>
    public static class LayoutMath
    {
        /// <summary>Bề rộng khung thiết kế (pixel).</summary>
        public const float DesignWidth = 540f;

        /// <summary>Chiều cao khung thiết kế (pixel).</summary>
        public const float DesignHeight = 1000f;

        /// <summary>Số pixel thiết kế ứng với 1 đơn vị thế giới (1 ô bảng).</summary>
        public const float PxPerUnit = 41f;

        /// <summary>Mép trên vùng HUD (px tính từ đỉnh khung thiết kế).</summary>
        public const float HudTopPx = 0f;

        /// <summary>Mép dưới vùng HUD (px tính từ đỉnh khung thiết kế).</summary>
        public const float HudBottomPx = 74f;

        /// <summary>Bề rộng vùng HUD (toàn chiều rộng khung thiết kế).</summary>
        public const float HudWidthPx = DesignWidth;

        /// <summary>Mép trên vùng khung tranh (px tính từ đỉnh khung thiết kế).</summary>
        public const float PictureTopPx = 100f;

        /// <summary>Mép dưới vùng khung tranh (px tính từ đỉnh khung thiết kế).</summary>
        public const float PictureBottomPx = 490f;

        /// <summary>Bề rộng khung tranh căn giữa (492 px = 12 đơn vị thế giới).</summary>
        public const float PictureWidthPx = 390f;

        /// <summary>Mép trên vùng khay tắc kè (px tính từ đỉnh khung thiết kế).</summary>
        public const float TrayTopPx = 512f;

        /// <summary>Mép dưới vùng khay tắc kè (px tính từ đỉnh khung thiết kế).</summary>
        public const float TrayBottomPx = 566f;

        /// <summary>Bề rộng vùng khay căn giữa (492 px = 12 đơn vị thế giới).</summary>
        public const float TrayWidthPx = 400f;

        /// <summary>Mép trên vùng bảng tắc kè (px tính từ đỉnh khung thiết kế).</summary>
        public const float BoardTopPx = 594f;

        /// <summary>Mép dưới vùng bảng tắc kè (px tính từ đỉnh khung thiết kế, chừa 16 px đáy).</summary>
        public const float BoardBottomPx = 984f;

        /// <summary>Bề rộng vùng bảng căn giữa (492 px = 12 đơn vị thế giới).</summary>
        public const float BoardWidthPx = 492f;

        /// <summary>Mép trên dải booster (px tính từ đỉnh khung thiết kế; cao 0 để giữ tương thích).</summary>
        public const float BoosterTopPx = 1000f;

        /// <summary>Mép dưới dải booster (px tính từ đỉnh khung thiết kế).</summary>
        public const float BoosterBottomPx = 1000f;

        /// <summary>Bề rộng dải booster (toàn chiều rộng khung thiết kế).</summary>
        public const float BoosterWidthPx = DesignWidth;

        private const float MaxCombinedSafeFraction = 0.9f;
        private const float MinAspect = 0.01f;

        /// <summary>
        /// Kết quả bố cục trên mặt phẳng thế giới XZ.
        /// Mỗi <see cref="Rect"/> lưu <c>x = minX</c>, <c>y = minZ</c>, <c>width</c> theo trục X, <c>height</c> theo trục Z.
        /// </summary>
        public struct LayoutResult
        {
            /// <summary>Nửa chiều cao nhìn thấy theo trục Z của camera orthographic (khung nhìn Z là [-OrthoSize, +OrthoSize]).</summary>
            public float OrthoSize;

            /// <summary>Vùng HUD trên cùng (tọa độ thế giới XZ).</summary>
            public Rect Hud;

            /// <summary>Vùng khung tranh pixel (tọa độ thế giới XZ).</summary>
            public Rect Picture;

            /// <summary>Vùng khay 5 ô (tọa độ thế giới XZ).</summary>
            public Rect Tray;

            /// <summary>Vùng bảng tắc kè ≤ 9×9 (tọa độ thế giới XZ).</summary>
            public Rect Board;

            /// <summary>Dải nút booster dưới cùng (tọa độ thế giới XZ).</summary>
            public Rect Booster;
        }

        /// <summary>
        /// Tính kích thước camera orthographic và 5 vùng bố cục trên mặt phẳng XZ.
        /// Mặc định khớp bề rộng thiết kế 540 px; nếu màn hình rộng hơn tỉ lệ thiết kế (hoặc vùng an toàn
        /// làm chiều cao khả dụng nhỏ hơn chiều cao thiết kế) thì khớp chiều cao khả dụng để không chồng lấn.
        /// Nhóm trên (HUD, Tranh, Khay) neo mép trên dưới safe area; nhóm dưới (Bảng, Booster) neo mép dưới trên safe area;
        /// phần cao dư trên màn hình dài dồn vào vùng Bảng (mép trên giãn lên sát dưới Khay, bảng căn giữa vùng này).
        /// </summary>
        /// <param name="screenAspect">Tỉ lệ màn hình (width / height).</param>
        /// <param name="safeTopFraction">Tỉ lệ chiều cao màn hình bị cắt ở mép trên bởi tai thỏ (0..1).</param>
        /// <param name="safeBottomFraction">Tỉ lệ chiều cao màn hình bị cắt ở mép dưới bởi thanh điều hướng (0..1).</param>
        /// <returns>Kết quả <see cref="LayoutResult"/> với tọa độ thế giới XZ.</returns>
        public static LayoutResult Compute(
            float screenAspect,
            float safeTopFraction = 0f,
            float safeBottomFraction = 0f,
            int pictureWidth = 0,
            int pictureHeight = 0)
        {
            float aspect = screenAspect;
            if (float.IsNaN(aspect) || float.IsInfinity(aspect) || aspect < MinAspect)
            {
                aspect = DesignWidth / DesignHeight;
            }

            float topFraction = Mathf.Clamp01(safeTopFraction);
            float bottomFraction = Mathf.Clamp01(safeBottomFraction);
            float combinedSafe = topFraction + bottomFraction;
            if (combinedSafe > MaxCombinedSafeFraction)
            {
                float scale = MaxCombinedSafeFraction / combinedSafe;
                topFraction *= scale;
                bottomFraction *= scale;
            }

            float usableHeightFraction = 1f - topFraction - bottomFraction;

            float designWidthUnits = DesignWidth / PxPerUnit;
            float designHeightUnits = DesignHeight / PxPerUnit;

            // Khớp bề rộng thiết kế 540 px; nếu chiều cao khả dụng không đủ chứa 1000 px thiết kế thì khớp chiều cao.
            float widthFitVisibleHeight = designWidthUnits / aspect;
            float heightFitVisibleHeight = designHeightUnits / usableHeightFraction;
            float visibleHeight = Mathf.Max(widthFitVisibleHeight, heightFitVisibleHeight);
            float orthoSize = visibleHeight * 0.5f;

            // Mép khả dụng trên (+Z) và dưới (-Z) tính quanh tâm camera (0, 0).
            float usableTopZ = orthoSize - (visibleHeight * topFraction);
            float usableBottomZ = -orthoSize + (visibleHeight * bottomFraction);

            LayoutResult result;
            result.OrthoSize = orthoSize;

            // Nhóm trên neo sát usableTopZ.
            result.Hud = MakeTopAnchoredRect(HudWidthPx, HudTopPx, HudBottomPx, usableTopZ);
            result.Picture = MakeTopAnchoredRect(PictureWidthPx, PictureTopPx, PictureBottomPx, usableTopZ);
            result.Tray = MakeTopAnchoredRect(TrayWidthPx, TrayTopPx, TrayBottomPx, usableTopZ);

            if (pictureWidth > 0 && pictureHeight > 0)
            {
                // Khung ôm tranh và các hành lang cho tắc kè, không để khoảng trống lớn
                // khi level dùng tranh chữ nhật thay cho tranh vuông.
                float columns = pictureWidth + 2 * PictureModel.SideCorridorWidth;
                float rows = pictureHeight + PictureModel.BottomCorridorRows - PictureModel.TopCorridorRow;
                float pixelPx = Mathf.Min(PictureWidthPx / columns, (PictureBottomPx - PictureTopPx) / rows);
                float heightPx = rows * pixelPx;
                result.Picture = MakeTopAnchoredRect(columns * pixelPx, PictureTopPx, PictureTopPx + heightPx, usableTopZ);
                result.Tray.position += Vector2.up * ((PictureBottomPx - PictureTopPx - heightPx) / PxPerUnit);
            }

            // Nhóm dưới neo sát usableBottomZ.
            result.Board = MakeBottomAnchoredRect(BoardWidthPx, BoardTopPx, BoardBottomPx, usableBottomZ);
            result.Booster = MakeBottomAnchoredRect(BoosterWidthPx, BoosterTopPx, BoosterBottomPx, usableBottomZ);

            // Màn hình dài hơn khung thiết kế: giãn mép trên vùng bảng lên sát dưới khay (cách BoardTopPx - TrayBottomPx)
            // để BoardGeometry căn bảng vào giữa phần còn lại, không để khoảng trống lớn giữa khay và bảng (ảnh tham chiếu 3).
            float boardTopZ = result.Tray.yMin - ((BoardTopPx - TrayBottomPx) / PxPerUnit);
            if (boardTopZ > result.Board.yMax)
            {
                result.Board = Rect.MinMaxRect(result.Board.xMin, result.Board.yMin, result.Board.xMax, boardTopZ);
            }

            return result;
        }

        /// <summary>
        /// Chuyển điểm 2D trên mặt phẳng bố cục (x, z) sang tọa độ thế giới 3D trên mặt bàn y = 0.
        /// </summary>
        public static Vector3 ToWorld(Vector2 xz) => new Vector3(xz.x, 0f, xz.y);

        private static Rect MakeTopAnchoredRect(float widthPx, float topPx, float bottomPx, float anchorTopZ)
        {
            float width = widthPx / PxPerUnit;
            float height = (bottomPx - topPx) / PxPerUnit;
            float minX = -width * 0.5f;
            float minZ = anchorTopZ - (bottomPx / PxPerUnit);
            return new Rect(minX, minZ, width, height);
        }

        private static Rect MakeBottomAnchoredRect(float widthPx, float topPx, float bottomPx, float anchorBottomZ)
        {
            float width = widthPx / PxPerUnit;
            float height = (bottomPx - topPx) / PxPerUnit;
            float minX = -width * 0.5f;
            float minZ = anchorBottomZ + ((DesignHeight - bottomPx) / PxPerUnit);
            return new Rect(minX, minZ, width, height);
        }
    }
}
