using UnityEngine;
using UnityEngine.UI;

namespace SnackyGo.Features.Gameplay
{
    /// <summary>
    /// Dáng màn chơi (T-082): nền cam ca rô, tranh và bảng nằm trong khung kem, ô khay là hố cam.
    /// Theme tối đã bỏ hẳn (T-110): Init áp dáng sáng 1 lần lên các object UI / camera trong scene;
    /// tranh, bảng, khay tự dựng dáng sáng.
    /// </summary>
    public class GameplayTheme : MonoBehaviour
    {
        [Header("Nền")]
        [SerializeField] private Image background;
        [SerializeField] private Sprite lightBackground;
        [SerializeField] private Color lightBackgroundColor = Color.white;
        [Tooltip("Object của theme tối cũ (vd. BackgroundGradient): luôn tắt.")]
        [SerializeField] private GameObject[] darkOnly;
        [Tooltip("Object chỉ có ở theme sáng (vd. dải vải caro dưới booster): luôn bật.")]
        [SerializeField] private GameObject[] lightOnly;
        [SerializeField] private Camera gameplayCamera;
        [SerializeField] private Color lightCameraColor = new Color(0.96f, 0.72f, 0.46f, 1f);

        [Tooltip("Image đổi sprite / màu sang dáng sáng (vd. nền booster thành vải caro, nút booster thành đĩa kem).")]
        [SerializeField] private SpriteSwap[] lightSwaps;

        [System.Serializable]
        private struct SpriteSwap
        {
            public Image image;
            public Sprite lightSprite;
            public Color lightColor;
        }

        /// <summary>GameBootstrap gọi sau khi gameplay Init.</summary>
        public void Init()
        {
            if (background != null)
            {
                if (lightBackground != null)
                {
                    background.sprite = lightBackground;
                }

                background.color = lightBackgroundColor;
            }

            SetAllActive(darkOnly, false);
            SetAllActive(lightOnly, true);
            if (lightSwaps != null)
            {
                for (int i = 0; i < lightSwaps.Length; i++)
                {
                    Image img = lightSwaps[i].image;
                    if (img == null) continue;
                    if (lightSwaps[i].lightSprite != null) img.sprite = lightSwaps[i].lightSprite;
                    img.color = lightSwaps[i].lightColor;
                }
            }

            if (gameplayCamera != null)
            {
                gameplayCamera.backgroundColor = lightCameraColor;
            }
        }

        private static void SetAllActive(GameObject[] objects, bool active)
        {
            if (objects == null)
            {
                return;
            }

            for (int i = 0; i < objects.Length; i++)
            {
                if (objects[i] != null) objects[i].SetActive(active);
            }
        }
    }
}
