using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace SnackyGo.Features.Gameplay.Tests
{
    /// <summary>
    /// EditMode: kiểm thử toán học bệ đá / bóng đổ trong <see cref="BoardGeometry"/>
    /// và hành vi dựng góc tường, bệ đá, bóng đổ của <see cref="BoardView"/> / <see cref="PictureView"/>.
    /// Chạy: Window → General → Test Runner → EditMode (lọc assembly SnackyGo.Tests).
    /// </summary>
    public class BoardGeometryTests
    {
        private const float Epsilon = 1e-4f;

        [Test]
        public void ComputePlinthRect_CoOTuongChuanVaCoONho_KhopVongTuongCongLeBe()
        {
            // Trường hợp 1: cellSize > DefaultMargin -> vòng tường bao rộng DefaultMargin (0.45).
            Rect standard = BoardGeometry.ComputePlinthRect(5, 4, 1f, 0.12f);
            float expectedExtra1 = BoardGeometry.DefaultMargin + (0.12f * 1f);
            Assert.AreEqual(4f + (expectedExtra1 * 2f), standard.width, Epsilon);
            Assert.AreEqual(5f + (expectedExtra1 * 2f), standard.height, Epsilon);
            Assert.AreEqual(0f, standard.center.x, Epsilon);
            Assert.AreEqual(0f, standard.center.y, Epsilon);

            // Trường hợp 2: cellSize < DefaultMargin -> vòng tường bao thu về bằng cellSize.
            Rect smallCell = BoardGeometry.ComputePlinthRect(4, 3, 0.3f, 0.12f);
            float expectedExtra2 = 0.3f + (0.12f * 0.3f);
            Assert.AreEqual((3f * 0.3f) + (expectedExtra2 * 2f), smallCell.width, Epsilon);
            Assert.AreEqual((4f * 0.3f) + (expectedExtra2 * 2f), smallCell.height, Epsilon);

            // Lề âm bị kẹp về 0; kích thước không hợp lệ trả về Rect.zero.
            Rect clampedMargin = BoardGeometry.ComputePlinthRect(4, 4, 1f, -0.5f);
            Assert.AreEqual(4f + (BoardGeometry.DefaultMargin * 2f), clampedMargin.width, Epsilon);
            Assert.AreEqual(Rect.zero, BoardGeometry.ComputePlinthRect(0, 4, 1f, 0.12f));
            Assert.AreEqual(Rect.zero, BoardGeometry.ComputePlinthRect(4, 4, 0f, 0.12f));
        }

        [Test]
        public void ComputePlinthRect_TheoMetrics_GiuDungTamGridRect()
        {
            Rect boardRect = new Rect(-4f, -9f, 12f, 12f);
            BoardGeometry.Metrics metrics = BoardGeometry.Compute(boardRect, 5, 4);

            Rect plinth = BoardGeometry.ComputePlinthRect(metrics, 0.12f);
            Rect local = BoardGeometry.ComputePlinthRect(metrics.Rows, metrics.Cols, metrics.CellSize, 0.12f);

            Assert.AreEqual(metrics.GridRect.center.x, plinth.center.x, Epsilon);
            Assert.AreEqual(metrics.GridRect.center.y, plinth.center.y, Epsilon);
            Assert.AreEqual(local.width, plinth.width, Epsilon);
            Assert.AreEqual(local.height, plinth.height, Epsilon);
        }

        [Test]
        public void ComputeShadowRect_PhongCoVaLechVePhiaDuoiManHinhAmZ()
        {
            Rect baseRect = new Rect(-3f, -4f, 6f, 8f);
            Rect shadow = BoardGeometry.ComputeShadowRect(baseRect, 1.18f, 0.35f);

            Assert.AreEqual(6f * 1.18f, shadow.width, Epsilon);
            Assert.AreEqual(8f * 1.18f, shadow.height, Epsilon);
            Assert.AreEqual(0f, shadow.center.x, Epsilon);
            Assert.AreEqual(-0.35f, shadow.center.y, Epsilon);

            // Tỉ lệ âm bị kẹp về 0.
            Rect zeroShadow = BoardGeometry.ComputeShadowRect(baseRect, -1f, 0.35f);
            Assert.AreEqual(0f, zeroShadow.width, Epsilon);
            Assert.AreEqual(0f, zeroShadow.height, Epsilon);
        }

        [Test]
        public void BoardView_PlinthVaShadow_AnToanKhiNullVaDungKichThuocKhiGan()
        {
            GameObject root = new GameObject("BoardView_PlinthShadow_Test");
            root.SetActive(false);

            try
            {
                BoardView view = root.AddComponent<BoardView>();
                BoardModel board = new BoardModel(5, 4);
                Color[] palette = { Color.red };

                // Không gán plinthMeshFilter / boardShadow vẫn khởi tạo bình thường, không lỗi.
                Assert.DoesNotThrow(() => view.Init(board, palette, null));

                GameObject plinthGo = new GameObject("Plinth");
                plinthGo.transform.SetParent(root.transform, false);
                MeshFilter plinthFilter = plinthGo.AddComponent<MeshFilter>();

                GameObject shadowGo = new GameObject("BoardShadow");
                shadowGo.transform.SetParent(root.transform, false);

                SerializedObject so = new SerializedObject(view);
                so.FindProperty("plinthMeshFilter").objectReferenceValue = plinthFilter;
                so.FindProperty("boardShadow").objectReferenceValue = shadowGo.transform;
                // Kiểm kiểu bệ đá đầy đủ; khung mỏng (mặc định của scene) có bệ riêng sát lưới.
                so.FindProperty("useSlimFrame").boolValue = false;
                so.ApplyModifiedPropertiesWithoutUndo();

                view.Init(board, palette, null);

                Rect expectedPlinth = BoardGeometry.ComputePlinthRect(view.Metrics, 0.12f);
                Rect expectedShadow = BoardGeometry.ComputeShadowRect(expectedPlinth, 1.18f, 0.35f * view.CellSize);

                Assert.IsTrue(plinthGo.activeSelf);
                Assert.IsNotNull(plinthFilter.sharedMesh);
                Assert.Greater(plinthFilter.sharedMesh.vertexCount, 0);
                Assert.AreEqual(expectedPlinth.width, plinthFilter.sharedMesh.bounds.size.x, 1e-2f);
                Assert.AreEqual(expectedPlinth.height, plinthFilter.sharedMesh.bounds.size.z, 1e-2f);
                Assert.AreEqual(expectedPlinth.center.x, plinthGo.transform.localPosition.x, Epsilon);
                Assert.AreEqual(expectedPlinth.center.y, plinthGo.transform.localPosition.z, Epsilon);

                // Đáy bệ thấp hơn sàn (-0.15) đúng 0.55 ô; đỉnh bệ thấp hơn mặt sàn 0.02 đơn vị
                // (bệ là khối đặc, nằm dưới sàn để không che ô chơi).
                float expectedBottomY = -0.15f - (0.55f * view.CellSize);
                Assert.AreEqual(expectedBottomY, plinthGo.transform.localPosition.y, Epsilon);
                Assert.AreEqual(
                    -0.15f - 0.02f,
                    plinthGo.transform.localPosition.y + plinthFilter.sharedMesh.bounds.size.y,
                    1e-2f);

                // Bóng đổ đặt dưới đáy bệ, xoay nằm trên mặt XZ, phóng cỡ và lệch về -Z.
                Assert.IsTrue(shadowGo.activeSelf);
                Assert.Less(shadowGo.transform.localPosition.y, plinthGo.transform.localPosition.y);
                Assert.AreEqual(expectedShadow.center.x, shadowGo.transform.localPosition.x, Epsilon);
                Assert.AreEqual(expectedShadow.center.y, shadowGo.transform.localPosition.z, Epsilon);
                Assert.AreEqual(expectedShadow.width, shadowGo.transform.localScale.x, Epsilon);
                Assert.AreEqual(expectedShadow.height, shadowGo.transform.localScale.y, Epsilon);
                Assert.AreEqual(1f, shadowGo.transform.localScale.z, Epsilon);
                Assert.Less(Quaternion.Angle(Quaternion.Euler(90f, 0f, 0f), shadowGo.transform.localRotation), 0.01f);

                // Khi xóa bảng (Init null), cả bệ và bóng đều ẩn.
                view.Init(null, null, null);
                Assert.IsFalse(plinthGo.activeSelf);
                Assert.IsFalse(shadowGo.activeSelf);
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void BoardView_BuildWalls_LapDuBonGocNgoaiFullMask()
        {
            GameObject root = new GameObject("BoardView_WallCorners_Test");
            root.SetActive(false);
            WallTileSet tileSet = ScriptableObject.CreateInstance<WallTileSet>();
            Mesh dummyMesh = ProceduralMeshes.RoundedBox(new Vector3(1f, 0.5f, 1f), 0.05f, 2, false);

            try
            {
                byte[] indices = new byte[WallTileSet.MaskTableSize];
                byte[] turns = new byte[WallTileSet.MaskTableSize];
                tileSet.SetBakedData(new[] { dummyMesh }, indices, turns);

                GameObject containerGo = new GameObject("Container");
                containerGo.transform.SetParent(root.transform, false);

                GameObject wallTemplateGo = new GameObject("WallTemplate");
                wallTemplateGo.transform.SetParent(root.transform, false);
                MeshFilter wallTemplate = wallTemplateGo.AddComponent<MeshFilter>();

                BoardView view = root.AddComponent<BoardView>();
                SerializedObject so = new SerializedObject(view);
                so.FindProperty("container").objectReferenceValue = containerGo.transform;
                so.FindProperty("wallTiles").objectReferenceValue = tileSet;
                so.FindProperty("wallTemplate").objectReferenceValue = wallTemplate;
                // Vòng tường bao ngoài chỉ dựng khi tắt khung mỏng (khung mỏng chỉ dựng tường bên trong lưới).
                so.FindProperty("useSlimFrame").boolValue = false;
                so.ApplyModifiedPropertiesWithoutUndo();

                // Bảng 3×3 có cả 4 ô góc là tường -> 4 ô góc vòng bao ngoài (-1,-1), (-1,3), (3,-1), (3,3) đều có FullMask.
                BoardModel board = new BoardModel(3, 3);
                board.SetWall(new Cell(0, 0), true);
                board.SetWall(new Cell(0, 2), true);
                board.SetWall(new Cell(2, 0), true);
                board.SetWall(new Cell(2, 2), true);

                view.Init(board, new[] { Color.white }, null);

                int activeWalls = 0;
                for (int i = 0; i < containerGo.transform.childCount; i++)
                {
                    if (containerGo.transform.GetChild(i).gameObject.activeSelf)
                    {
                        activeWalls++;
                    }
                }

                // 5×5 = 25 ô kể cả vòng bao ngoài, trừ 5 ô sàn chơi được -> phải có đủ 20 viên tường (không khuyết 4 góc ngoài).
                Assert.AreEqual(20, activeWalls);
            }
            finally
            {
                Object.DestroyImmediate(root);
                Object.DestroyImmediate(dummyMesh);
                Object.DestroyImmediate(tileSet);
            }
        }

        [Test]
        public void PictureView_PictureShadow_AnToanKhiNullVaDatDuoiKhungTranh()
        {
            GameObject root = new GameObject("PictureView_Shadow_Test");
            root.SetActive(false);

            try
            {
                GameplayLayout layout = root.AddComponent<GameplayLayout>();
                layout.Recalculate();

                PictureView view = root.AddComponent<PictureView>();
                PictureModel picture = new PictureModel(2, 2, new[] { 0, 0, 0, 0 });
                Color[] palette = { Color.cyan };

                // Chưa gán pictureShadow vẫn dựng tranh bình thường, không lỗi.
                Assert.DoesNotThrow(() => view.Init(picture, palette, layout));

                GameObject backPlateGo = new GameObject("BackPlate");
                backPlateGo.transform.SetParent(root.transform, false);
                MeshFilter backPlateFilter = backPlateGo.AddComponent<MeshFilter>();

                GameObject shadowGo = new GameObject("PictureShadow");
                shadowGo.transform.SetParent(root.transform, false);

                SerializedObject so = new SerializedObject(view);
                so.FindProperty("backPlateMeshFilter").objectReferenceValue = backPlateFilter;
                so.FindProperty("pictureShadow").objectReferenceValue = shadowGo.transform;
                so.ApplyModifiedPropertiesWithoutUndo();

                // Khung hở đáy (mặc định của scene) cố ý không có bóng.
                view.Init(picture, palette, layout);
                Assert.IsFalse(shadowGo.activeSelf);

                so.Update();
                so.FindProperty("openBottomWall").boolValue = false;
                so.ApplyModifiedPropertiesWithoutUndo();
                view.Init(picture, palette, layout);

                Rect pictureRect = layout.Current.Picture;
                // The tray has its own frame; this shadow belongs to the picture alone.
                Rect panelRect = pictureRect;
                float frameBorder = 0.15f;
                // Khung mỏng: phần mở thu vào nửa innerBorder mỗi bên, rồi cộng bề dày khung.
                float inset = PictureGeometry.DefaultBorder * 0.5f;
                float outerWidth = panelRect.width - (inset * 2f) + (frameBorder * 2f);
                float outerHeight = panelRect.height - (inset * 2f) + (frameBorder * 2f);
                Rect outerFrameRect = new Rect(
                    panelRect.center.x - (outerWidth * 0.5f),
                    panelRect.center.y - (outerHeight * 0.5f),
                    outerWidth,
                    outerHeight);
                Rect expectedShadow = BoardGeometry.ComputeShadowRect(outerFrameRect, 1.18f, 0.35f);

                Assert.IsTrue(shadowGo.activeSelf);
                Assert.Less(shadowGo.transform.localPosition.y, backPlateGo.transform.position.y);
                Assert.AreEqual(expectedShadow.center.x, shadowGo.transform.localPosition.x, Epsilon);
                Assert.AreEqual(expectedShadow.center.y, shadowGo.transform.localPosition.z, Epsilon);
                Assert.AreEqual(expectedShadow.width, shadowGo.transform.localScale.x, Epsilon);
                Assert.AreEqual(expectedShadow.height, shadowGo.transform.localScale.y, Epsilon);
                Assert.AreEqual(1f, shadowGo.transform.localScale.z, Epsilon);
                Assert.Less(Quaternion.Angle(Quaternion.Euler(90f, 0f, 0f), shadowGo.transform.localRotation), 0.01f);

                // Khi xóa tranh (Init null), bóng ẩn.
                view.Init(null, null, null);
                Assert.IsFalse(shadowGo.activeSelf);
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
        }
    }
}
