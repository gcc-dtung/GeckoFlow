using UnityEngine;
using UnityEngine.UI;
using SnackyGo.Core.Contracts;
using SnackyGo.Core.Foundation;

namespace SnackyGo.Shared
{
    /// <summary>Nút đổi theme màn chơi sáng / tối: lưu vào SettingsSave rồi phát ThemeChangedEvent (GameplayTheme nghe).</summary>
    [RequireComponent(typeof(Button))]
    public class ThemeToggleButton : MonoBehaviour
    {
        [SerializeField] private Button button;
        [SerializeField] private Image icon;
        [Tooltip("Icon hiện khi đang theme tối (bấm để sang sáng).")]
        [SerializeField] private Sprite lightIcon;
        [Tooltip("Icon hiện khi đang theme sáng (bấm để về tối).")]
        [SerializeField] private Sprite darkIcon;

        private ISaveService _save;
        private SettingsSave _settings;

        /// <summary>GameBootstrap gọi trước Awake / OnEnable / Start.</summary>
        public void Init(ISaveService save)
        {
            _save = save;
            _settings = save.Get<SettingsSave>(SettingsSave.Key);
            RefreshIcon();
        }

        private void Awake()
        {
            button.onClick.AddListener(OnClick);
        }

        private void OnClick()
        {
            if (_settings == null)
            {
                return;
            }

            _settings.lightTheme = !_settings.lightTheme;
            _save.MarkDirty();
            RefreshIcon();
            EventBus<ThemeChangedEvent>.Raise(new ThemeChangedEvent(_settings.lightTheme));
        }

        private void RefreshIcon()
        {
            if (icon == null || _settings == null)
            {
                return;
            }

            Sprite next = _settings.lightTheme ? darkIcon : lightIcon;
            if (next != null)
            {
                icon.sprite = next;
            }
        }

#if UNITY_EDITOR
        // Editor tự điền tham chiếu (guide 8.3: lúc chạy không GetComponent)
        private void OnValidate()
        {
            if (button == null) button = GetComponent<Button>();
        }
#endif
    }
}
