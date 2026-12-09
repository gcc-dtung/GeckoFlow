using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine.SceneManagement;

namespace SnackyGo.Features.Gameplay
{
    /// <summary>
    /// Menu vào Play với màn thử chỉ có 1 con rắn (bảng 7 × 7 trống, 1 lỗ hồng ở góc dưới phải: không có lỗ thì màn báo thua ngay)
    /// để thử cảm giác kéo. Dùng cơ chế <see cref="PlayTestLevel"/> như nút Play của Level Editor; không lưu file màn.
    /// </summary>
    public static class OneSnakeTestLevel
    {
        private const string MainScenePath = "Assets/_Project/Scenes/Main.unity";

        [MenuItem("Tools/SnackyGo/Gameplay/Play Test: 1 Snake", priority = 120)]
        public static void Play()
        {
            if (EditorApplication.isPlaying)
            {
                EditorApplication.isPlaying = false;
            }

            Scene active = SceneManager.GetActiveScene();
            if (active.path != MainScenePath)
            {
                if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                {
                    return;
                }

                EditorSceneManager.OpenScene(MainScenePath, OpenSceneMode.Single);
            }

            PlayTestLevel.Set(Build().ToJson());
            EditorApplication.isPlaying = true;
        }

        /// <summary>Rắn 5 ô hình chữ L ở giữa bảng, đầu ở (3, 1); lỗ cùng màu ở (6, 6).</summary>
        public static LevelData Build()
        {
            var gecko = new GeckoData();
            int[,] cells = { { 3, 1 }, { 3, 2 }, { 3, 3 }, { 4, 3 }, { 5, 3 } };
            for (int i = 0; i < cells.GetLength(0); i++)
            {
                gecko.cells.Add(new CellData { r = cells[i, 0], c = cells[i, 1] });
            }

            gecko.segs.Add(new SegmentData { color = "P", value = 35, len = cells.GetLength(0) });

            var level = new LevelData
            {
                id = "test_one_snake",
                pictureId = "cb_001",
                board = new BoardData { rows = 7, cols = 7 },
            };
            level.board.geckos.Add(gecko);

            // Cần 1 lỗ cùng màu rắn tới được, không thì GameRules báo NoMoves (thua) ngay khi vào màn.
            var hole = new HoleData { r = 6, c = 6 };
            hole.colors.Add("P");
            level.board.holes.Add(hole);
            return level;
        }
    }
}
