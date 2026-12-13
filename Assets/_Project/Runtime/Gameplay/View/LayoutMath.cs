using UnityEngine;

namespace SnackyGo.Features.Gameplay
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

        /// <summary>Mép trên vùng HUD (px tính từ mép trên vùng an toàn).</summary>
        public const float HudTopPx = 0f;

        /// <summary>Mép dưới vùng HUD (px ở bề rộng thiết kế: TopBar canvas 12 + 146 trên 1080 → 79). Canvas khớp bề rộng nên giá trị này nhân theo bề rộng nhìn thấy.</summary>
        public const float HudBottomPx = 79f;

        /// <summary>Bề rộng vùng HUD (toàn chiều rộng khung thiết kế).</summary>
        public const float HudWidthPx = DesignWidth;

        /// <summary>Bề rộng phần nội dung (tranh, bảng): gần kín 2 bên, chừa 8 px mỗi bên cho viền.</summary>
        public const float ContentWidthPx = 524f;

        /// <summary>Khoảng giữa đáy HUD và mép trên vùng tranh (px); đủ chỗ cho lề khung kem theme sáng không chạm HUD.</summary>
        public const float HudPictureGapPx = 24f;

        /// <summary>Khoảng giữa đáy vùng tranh và mép trên dải khay: hố khay không chạm khung tranh (T-113: 32 → 14 → 22).</summary>
        public const float TrayGapPx = 22f;

        /// <summary>Chiều cao dải khay ngay dưới tranh.</summary>
        public const float TrayHeightPx = 62f;

        /// <summary>Bề rộng dải khay (thụt vào trong khung tranh).</summary>
        public const float TrayWidthPx = 492f;

        /// <summary>Bề ngang vùng bảng (px thiết kế): bảng là chỗ chơi chính nên khung kem gần sát 2 mép màn hình (T-113, trước 467 ≈ 84 %).</summary>
        public const float BoardWidthPx = 520f;

        /// <summary>Khoảng giữa đáy khung tranh (gồm khay) và vùng bảng.</summary>
        public const float TrayBoardGapPx = 0f;

        /// <summary>Khoảng giữa đáy vùng bảng và dải booster.</summary>
        public const float BoardBoosterGapPx = 18f;

        /// <summary>Chiều cao dải booster neo đáy (px ở bề rộng thiết kế: BoosterDock canvas 184 trên 1080 → 92), nhân theo bề rộng nhìn thấy như HUD.</summary>
        public const float BoosterHeightPx = 92f;

        /// <summary>Bề rộng dải booster (toàn chiều rộng khung thiết kế).</summary>
        public const float BoosterWidthPx = DesignWidth;

        /// <summary>Cạnh ô bảng tối thiểu (px): thiếu chỗ thì tranh co lại trước, bảng giữ ô ≥ mức này.</summary>
        public const float MinBoardCellPx = 50f;

        /// <summary>Chiều cao bảng giả định khi chưa biết số hàng / cột.</summary>
        public const float DefaultBoardHeightPx = 262f;

        /// <summary>Tranh co tới chiều cao này (px) để nhường bảng đủ to; thấp hơn nữa thì bảng mới co (về <see cref="MinBoardCellPx"/>).</summary>
        public const float PreferredMinPictureHeightPx = 420f;

        /// <summary>Chiều cao tranh tối thiểu tuyệt đối (px) dù bảng rất cao.</summary>
        public const float MinPictureHeightPx = 160f;

        /// <summary>Bề ngang vùng tranh cố định (px thiết kế): cộng lề khung thì khung ≈ 89 % bề ngang màn hình như ảnh mẫu.</summary>
        public const float FixedPictureWidthPx = 455f;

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

            /// <summary>Dải khay ngay dưới tranh, cùng khung tranh (tọa độ thế giới XZ).</summary>
            public Rect Tray;

            /// <summary>Toàn bộ khoảng giữa khay và booster; bảng căn giữa trong vùng này (tọa độ thế giới XZ).</summary>
            public Rect Board;

            /// <summary>Dải nút booster dưới cùng (tọa độ thế giới XZ).</summary>
            public Rect Booster;
        }

        /// <summary>
        /// Tính kích thước camera orthographic và 5 vùng bố cục trên mặt phẳng XZ (GDD 8.1, bố cục SnakyLayout).
        /// Khớp bề rộng thiết kế 540 px; màn rộng hơn (hoặc safe area làm thấp đi) thì khớp chiều cao.
        /// Tranh rộng gần kín màn, dải khay nằm ngay dưới tranh; tranh và bảng co giãn cho nhau:
        /// tranh dẹt thì bảng được đẩy lên, thiếu chỗ thì tranh co trước để ô bảng ≥ <see cref="MinBoardCellPx"/>.
        /// Vùng bảng là toàn bộ khoảng giữa khay và booster, <see cref="BoardGeometry"/> căn bảng vào giữa vùng đó.
        /// </summary>
        /// <param name="screenAspect">Tỉ lệ màn hình (width / height).</param>
        /// <param name="safeTopFraction">Tỉ lệ chiều cao màn hình bị cắt ở mép trên bởi tai thỏ (0..1).</param>
        /// <param name="safeBottomFraction">Tỉ lệ chiều cao màn hình bị cắt ở mép dưới bởi thanh điều hướng (0..1).</param>
        /// <param name="pictureWidth">Số cột pixel tranh (0 = chưa biết, coi như tranh vuông).</param>
        /// <param name="pictureHeight">Số hàng pixel tranh.</param>
        /// <param name="boardRows">Số hàng bảng (0 = chưa biết).</param>
        /// <param name="boardCols">Số cột bảng.</param>
        /// <param name="boardViewSin">sin(góc nghiêng camera + góc dựng bảng): 1 = bảng vuông góc hướng nhìn.</param>
        public static LayoutResult Compute(
            float screenAspect,
            float safeTopFraction = 0f,
            float safeBottomFraction = 0f,
            int pictureWidth = 0,
            int pictureHeight = 0,
            int boardRows = 0,
            int boardCols = 0,
            float sinPitch = 1f,
            float pictureRowStretch = 1f,
            float fixedPictureShare = 0f,
            float boardViewSin = 1f)
        {
            // Camera nghiêng: 1 đơn vị Z trên mặt bàn chỉ chiếm sinPitch trên màn hình. Mọi px dưới đây là px màn hình;
            // đổi sang Z thì chia sinPitch để các vùng phủ kín màn (không thừa dải trống dưới bảng).
            float pitchScale = Mathf.Clamp(sinPitch, 0.2f, 1f);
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

            float widthFitVisibleHeight = designWidthUnits / aspect;
            float heightFitVisibleHeight = designHeightUnits / usableHeightFraction;
            float visibleHeight = Mathf.Max(widthFitVisibleHeight, heightFitVisibleHeight);
            float orthoSize = visibleHeight * 0.5f;

            float usableTopZ = orthoSize - (visibleHeight * topFraction);
            float usableBottomZ = -orthoSize + (visibleHeight * bottomFraction);
            float usableHeightPx = (usableTopZ - usableBottomZ) * PxPerUnit;

            // Tỉ lệ khung tranh gồm cả hành lang cho rắn (vuông khi chưa biết tranh).
            float pictureAspect = 1f;
            if (pictureWidth > 0 && pictureHeight > 0)
            {
                float columns = pictureWidth + 2 * PictureModel.SideCorridorWidth;
                float rows = pictureHeight + PictureModel.BottomCorridorRows - PictureModel.TopCorridorRow;
                pictureAspect = columns / rows;
            }

            // HUD / booster là UI canvas khớp bề rộng: trên màn rộng hơn thiết kế chúng cao hơn tính theo px thiết kế.
            float uiScale = Mathf.Max(1f, visibleHeight * aspect * PxPerUnit / DesignWidth);
            float hudBottomPx = HudBottomPx * uiScale;
            float pictureTopPx = hudBottomPx + HudPictureGapPx;
            float boosterTopPx = usableHeightPx - (BoosterHeightPx * uiScale);
            float flexPx = boosterTopPx - BoardBoosterGapPx - TrayBoardGapPx - TrayHeightPx - TrayGapPx - pictureTopPx;
            // Bảng được dựng về phía camera (BoardView.ApplyTilt): 1 đơn vị sâu của bảng = boardViewSin đơn vị màn hình (xem MakeFlatRect).
            // Hàng tranh giãn Z (PictureGeometry RowPitch) nên 1 hàng chiếm sinPitch × giãn trên màn hình.
            float pictureScreenScale = pitchScale * Mathf.Max(0.01f, pictureRowStretch);
            float pictureHeightPx = ComputePictureHeightPx(flexPx, ContentWidthPx / pictureAspect * pictureScreenScale, boardRows, boardCols);
            float pictureWidthPx = Mathf.Min(ContentWidthPx, pictureHeightPx / pictureScreenScale * pictureAspect);
            float trayExtraPx = 0f;
            if (fixedPictureShare > 0f)
            {
                // Khung rộng cố định, cao theo tỉ lệ màn hình (không vượt khung vuông); bảng lấy phần còn lại.
                pictureWidthPx = FixedPictureWidthPx;
                float pictureMaxPx = FixedPictureWidthPx * pictureScreenScale;
                float shareHeightPx = usableHeightPx * fixedPictureShare;
                float boardScreenPx = boardRows > 0 && boardCols > 0
                    ? BoardHeightPx(boardRows, boardCols, BoardGeometry.MaxCellSize * PxPerUnit) * Mathf.Clamp(boardViewSin, 0.2f, 1f)
                    : 0f;
                // Như HoleOut (CameraFitter): bảng chạm giới hạn bề ngang thì tranh nhận phần chiều cao dư (tới khung vuông) (T-106);
                // còn dư nữa thì 1/2 vào khoảng tranh → khay, 1/4 vào khay → bảng, 1/4 dưới đáy bảng (T-113, trước chia trên / dưới cả cụm).
                float spareForPicture = boardScreenPx > 0f ? flexPx - boardScreenPx : 0f;
                pictureHeightPx = Mathf.Clamp(Mathf.Max(shareHeightPx, spareForPicture), MinPictureHeightPx, pictureMaxPx);
                if (boardScreenPx > 0f)
                {
                    trayExtraPx = Mathf.Max(0f, flexPx - pictureHeightPx - boardScreenPx) * 0.5f;
                }
            }

            float pictureBottomPx = pictureTopPx + pictureHeightPx;
            float trayTopPx = pictureBottomPx + TrayGapPx + trayExtraPx;
            float trayBottomPx = trayTopPx + TrayHeightPx;
            float boardTopPx = trayBottomPx + TrayBoardGapPx + (trayExtraPx * 0.5f);
            float boardBottomPx = Mathf.Max(boardTopPx + 1f, boosterTopPx - BoardBoosterGapPx);

            LayoutResult result;
            result.OrthoSize = orthoSize;
            result.Hud = MakeRect(HudWidthPx, HudTopPx, hudBottomPx, usableTopZ, pitchScale);
            result.Picture = MakeRect(pictureWidthPx, pictureTopPx, pictureBottomPx, usableTopZ, pitchScale);
            result.Tray = MakeRect(TrayWidthPx, trayTopPx, trayBottomPx, usableTopZ, pitchScale);
            // Bảng dựng chưa hết về camera (boardViewSin = sin góc giữa mặt bảng và hướng nhìn) thì chiều sâu bảng dài thêm để phủ đúng vùng màn hình.
            result.Board = MakeFlatRect(MakeRect(BoardWidthPx, boardTopPx, boardBottomPx, usableTopZ, pitchScale), pitchScale / Mathf.Clamp(boardViewSin, 0.2f, 1f));
            result.Booster = MakeRect(BoosterWidthPx, boosterTopPx, usableHeightPx, usableTopZ, pitchScale);
            return result;
        }

        /// <summary>
        /// Chia phần co giãn giữa tranh và bảng: bảng lấy cỡ ô đầy bề rộng (≤ <see cref="BoardGeometry.MaxCellSize"/>) trước,
        /// tranh nhận phần còn lại; tranh co tới <see cref="PreferredMinPictureHeightPx"/> rồi bảng mới co về ô tối thiểu.
        /// </summary>
        public static float ComputePictureHeightPx(float flexPx, float naturalPictureHeightPx, int boardRows, int boardCols, float sinPitch = 1f)
        {
            float besideIdealBoard = flexPx - (BoardHeightPx(boardRows, boardCols, BoardGeometry.MaxCellSize * PxPerUnit) * sinPitch);
            float besideMinBoard = flexPx - (MinBoardHeightPx(boardRows, boardCols) * sinPitch);
            float height = Mathf.Max(besideIdealBoard, Mathf.Min(PreferredMinPictureHeightPx, besideMinBoard));
            return Mathf.Min(naturalPictureHeightPx, Mathf.Max(MinPictureHeightPx, height));
        }

        /// <summary>Chiều cao tối thiểu (px) vùng bảng cần để ô bảng không nhỏ hơn <see cref="MinBoardCellPx"/> (hoặc cỡ ô vừa bề rộng nếu bảng rất rộng).</summary>
        public static float MinBoardHeightPx(int boardRows, int boardCols)
        {
            return BoardHeightPx(boardRows, boardCols, MinBoardCellPx);
        }

        private static float BoardHeightPx(int boardRows, int boardCols, float maxCellPx)
        {
            if (boardRows <= 0 || boardCols <= 0)
            {
                return DefaultBoardHeightPx;
            }

            float marginPx = BoardGeometry.DefaultMargin * PxPerUnit;
            float cellByWidth = (BoardWidthPx - (marginPx * 2f)) / boardCols;
            return (boardRows * Mathf.Min(cellByWidth, maxCellPx)) + (marginPx * 2f);
        }

        /// <summary>
        /// Chuyển điểm 2D trên mặt phẳng bố cục (x, z) sang tọa độ thế giới 3D trên mặt bàn y = 0.
        /// </summary>
        public static Vector3 ToWorld(Vector2 xz) => new Vector3(xz.x, 0f, xz.y);

        // Vùng bảng nghiêng theo camera: giữ tâm (điểm xoay), chiều cao Z không chia sinPitch.
        private static Rect MakeFlatRect(Rect tiltedRect, float sinPitch)
        {
            float height = tiltedRect.height * sinPitch;
            return new Rect(tiltedRect.x, tiltedRect.center.y - (height * 0.5f), tiltedRect.width, height);
        }

        private static Rect MakeRect(float widthPx, float topPx, float bottomPx, float anchorTopZ, float sinPitch)
        {
            float width = widthPx / PxPerUnit;
            float height = (bottomPx - topPx) / PxPerUnit / sinPitch;
            return new Rect(-width * 0.5f, (anchorTopZ - (bottomPx / PxPerUnit)) / sinPitch, width, height);
        }
    }
}
