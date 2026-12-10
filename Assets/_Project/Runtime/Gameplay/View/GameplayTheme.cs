using UnityEngine;
using UnityEngine.UI;
using SnackyGo.Core.Contracts;
using SnackyGo.Core.Foundation;

namespace SnackyGo.Features.Gameplay
{
    /// <summary>
    /// Theme màn chơi sáng / tối (T-082). Tối = bố cục tím gốc; sáng = nền cam ca rô, tranh và bảng nằm trong khung kem,
    /// ô khay là hố cam. Đọc SettingsSave.lightTheme lúc Init, nghe ThemeChangedEvent để đổi ngay trong ván.
    /// </summary>
    public class GameplayTheme : MonoBehaviour
    {
        [Header("Nền")]
        [SerializeField] private Image background;
        [SerializeField] private Sprite lightBackground;
        [SerializeField] private Color lightBackgroundColor = Color.white;
        [Tooltip("Object chỉ hiện ở theme tối (vd. BackgroundGradient).")]
        [SerializeField] private GameObject[] darkOnly;
        [Tooltip("Object chỉ hiện ở theme sáng (vd. dải vải caro dưới booster).")]
        [SerializeField] private GameObject[] lightOnly;
        [SerializeField] private Camera gameplayCamera;
        [SerializeField] private Color lightCameraColor = new Color(0.96f, 0.72f, 0.46f, 1f);

        [Tooltip("Image đổi sprite / màu ở theme sáng (vd. nền booster thành vải caro, nút booster thành đĩa kem).")]
        [SerializeField] private SpriteSwap[] lightSwaps;

        [Header("Màn chơi")]
        [SerializeField] private PictureView picture;
        [SerializeField] private BoardView board;
        [SerializeField] private TrayView tray;

        [System.Serializable]
        private struct SpriteSwap
        {
            public Image image;
            public Sprite lightSprite;
            public Color lightColor;
        }

        private bool _darkCaptured;
        private Sprite[] _darkSwapSprites;
        private Color[] _darkSwapColors;
        private Sprite _darkBackground;
        private Color _darkBackgroundColor;
        private Color _darkCameraColor;

        /// <summary>Theme sáng đang bật.</summary>
        public bool IsLight { get; private set; }

        /// <summary>GameBootstrap gọi sau khi gameplay Init.</summary>
        public void Init(ISaveService save)
        {
            SettingsSave settings = save.Get<SettingsSave>(SettingsSave.Key);
            ColorBlastPalette.HoleOutColors = settings.vividColors;
            Apply(settings.lightTheme);
        }

        private void OnEnable()
        {
            EventBus<ThemeChangedEvent>.Subscribe(OnThemeChanged);
            AudioManager.SettingsChanged += OnSettingsChanged;
        }

        private void OnDisable()
        {
            EventBus<ThemeChangedEvent>.Unsubscribe(OnThemeChanged);
            AudioManager.SettingsChanged -= OnSettingsChanged;
        }

        // Công tắc "Màu đậm" trong popup cài đặt: áp từ lần nạp màn tới (như đổi theme), nút Chơi lại để thấy ngay.
        private void OnSettingsChanged()
        {
            ColorBlastPalette.HoleOutColors = AudioManager.VividColorsOn;
        }

        private void OnThemeChanged(ThemeChangedEvent evt)
        {
            Apply(evt.Light);
        }

        /// <summary>Áp theme cho nền, camera, tranh, bảng, khay.</summary>
        public void Apply(bool light)
        {
            CaptureDarkIfNeeded();
            IsLight = light;
            // Bảng màu dịu áp từ màn kế tiếp (lúc nạp màn), không đổi giữa ván.
            ColorBlastPalette.PendingLight = light;

            if (background != null)
            {
                background.sprite = light && lightBackground != null ? lightBackground : _darkBackground;
                background.color = light ? lightBackgroundColor : _darkBackgroundColor;
            }

            if (darkOnly != null)
            {
                for (int i = 0; i < darkOnly.Length; i++)
                {
                    if (darkOnly[i] != null)
                    {
                        darkOnly[i].SetActive(!light);
                    }
                }
            }

            if (lightOnly != null)
            {
                for (int i = 0; i < lightOnly.Length; i++)
                {
                    if (lightOnly[i] != null) lightOnly[i].SetActive(light);
                }
            }

            if (lightSwaps != null)
            {
                for (int i = 0; i < lightSwaps.Length; i++)
                {
                    Image img = lightSwaps[i].image;
                    if (img == null) continue;
                    img.sprite = light && lightSwaps[i].lightSprite != null ? lightSwaps[i].lightSprite : _darkSwapSprites[i];
                    img.color = light ? lightSwaps[i].lightColor : _darkSwapColors[i];
                }
            }

            if (gameplayCamera != null)
            {
                gameplayCamera.backgroundColor = light ? lightCameraColor : _darkCameraColor;
            }

            if (picture != null) picture.SetLightTheme(light);
            if (board != null) board.SetLightTheme(light);
            if (tray != null) tray.SetLightTheme(light);
        }

        // Lấy nền / màu camera của theme tối từ scene lần đầu để trả lại khi về tối.
        private void CaptureDarkIfNeeded()
        {
            if (_darkCaptured)
            {
                return;
            }

            _darkCaptured = true;
            if (background != null)
            {
                _darkBackground = background.sprite;
                _darkBackgroundColor = background.color;
            }

            int n = lightSwaps != null ? lightSwaps.Length : 0;
            _darkSwapSprites = new Sprite[n];
            _darkSwapColors = new Color[n];
            for (int i = 0; i < n; i++)
            {
                if (lightSwaps[i].image == null) continue;
                _darkSwapSprites[i] = lightSwaps[i].image.sprite;
                _darkSwapColors[i] = lightSwaps[i].image.color;
            }

            if (gameplayCamera != null)
            {
                _darkCameraColor = gameplayCamera.backgroundColor;
            }
        }
    }
}
