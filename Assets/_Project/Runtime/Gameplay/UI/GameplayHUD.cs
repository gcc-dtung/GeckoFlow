using System;
using DG.Tweening;
using GeckoGo.Core.Contracts;
using GeckoGo.Core.Foundation;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace GeckoGo.Features.Gameplay
{
    /// <summary>
    /// Thanh HUD phía trên trong màn chơi (GDD mục 8.1): hiển thị nút chơi lại, khung tên màn ("LEVEL N")
    /// và thanh tiến độ tranh kèm phần trăm. Chỉ cập nhật chuỗi phần trăm và thanh tiến độ khi giá trị làm tròn
    /// thay đổi để tránh cấp phát mỗi frame.
    /// </summary>
    public class GameplayHUD : MonoBehaviour
    {
        private const float ProgressFillTweenDuration = 0.18f;

        private static readonly string[] PercentLabels = BuildPercentLabels();

        [SerializeField] private TextMeshProUGUI levelText;
        [SerializeField] private TextMeshProUGUI progressText;
        [SerializeField] private Image progressFill;
        [SerializeField] private Button levelButton;
        [SerializeField] private Button restartButton;
        [SerializeField] private Button homeButton;

        private GameplayController _controller;
        private IMenuPopups _popups;
        private Tween _progressTween;
        private int _lastPercent = -1;
        private bool _levelBound;
        private bool _restartBound;
        private bool _homeBound;

        /// <summary>Phát ra khi người chơi bấm nút về Home trên HUD (giữ tương thích khi còn gán <c>homeButton</c>).</summary>
        public event Action HomeClicked;

        /// <summary>Phát ra khi người chơi bấm khung "LEVEL N" trên HUD để mở popup Chọn màn.</summary>
        public event Action LevelPillClicked;

        /// <summary>Hàm thuần định dạng chữ màn "LEVEL N" từ chỉ số màn 0-based (font Lilita One không dấu).</summary>
        public static string FormatLevelLabel(int levelIndex)
        {
            int displayNumber = levelIndex >= 0 ? levelIndex + 1 : 1;
            return $"LEVEL {displayNumber}";
        }

        /// <summary>Hàm thuần quy đổi tiến độ tranh 0..1 sang phần trăm làm tròn 0..100.</summary>
        public static int ComputeProgressPercent(float progress)
        {
            return Mathf.Clamp(Mathf.RoundToInt(Mathf.Clamp01(progress) * 100f), 0, 100);
        }

        /// <summary>
        /// Nối HUD với <see cref="GameplayController"/> (giữ API cũ không truyền <see cref="IMenuPopups"/>).
        /// </summary>
        public void Init(GameplayController controller)
        {
            Init(controller, null);
        }

        /// <summary>
        /// Nối HUD với <see cref="GameplayController"/> và <see cref="IMenuPopups"/>,
        /// đăng ký sự kiện đổi màn và đồng bộ ngay hiển thị hiện tại.
        /// </summary>
        public void Init(GameplayController controller, IMenuPopups popups)
        {
            UnsubscribeController();
            KillProgressTween();
            BindButtons();

            _controller = controller;
            _popups = popups;
            _lastPercent = -1;

            if (_controller == null)
            {
                return;
            }

            _controller.LevelStarted += OnLevelStarted;
            RefreshLevelText(_controller.CurrentLevelIndex);
            RefreshProgress(force: true);
        }

        private void Awake()
        {
            BindButtons();
        }

        private void OnEnable()
        {
            if (_controller != null)
            {
                RefreshProgress(force: true);
            }
        }

        private void Update()
        {
            if (_controller == null)
            {
                return;
            }

            RefreshProgress(force: false);
        }

        private void OnDisable()
        {
            KillProgressTween();
        }

        private void OnDestroy()
        {
            KillProgressTween();
            UnsubscribeController();
            UnbindButtons();
        }

        private void OnLevelStarted(int levelIndex)
        {
            RefreshLevelText(levelIndex);
            RefreshProgress(force: true);
        }

        private void OnLevelPillClicked()
        {
            LevelPillClicked?.Invoke();
        }

        private void OnRestartClicked()
        {
            _controller?.Restart();
        }

        private void OnHomeClicked()
        {
            HomeClicked?.Invoke();
            if (_popups != null && _popups.OpenQuitLevel())
            {
                return;
            }

            EventBus<HomeRequestedEvent>.Raise(default);
        }

        private void RefreshLevelText(int levelIndex)
        {
            if (levelText == null)
            {
                return;
            }

            levelText.SetText(FormatLevelLabel(levelIndex));
        }

        private void RefreshProgress(bool force)
        {
            float progress = Mathf.Clamp01(_controller.PictureProgress);
            int percent = ComputeProgressPercent(progress);
            if (!force && percent == _lastPercent)
            {
                return;
            }

            _lastPercent = percent;
            if (progressText != null)
            {
                progressText.SetText(PercentLabels[percent]);
            }

            UpdateProgressFill(progress, immediate: force);
        }

        private void UpdateProgressFill(float targetFill, bool immediate)
        {
            if (progressFill == null)
            {
                return;
            }

            KillProgressTween();
            if (immediate || !Application.isPlaying || !gameObject.activeInHierarchy)
            {
                progressFill.fillAmount = targetFill;
                return;
            }

            Tween tween = null;
            tween = progressFill.DOFillAmount(targetFill, ProgressFillTweenDuration)
                .SetEase(Ease.OutQuad)
                .SetUpdate(true)
                .SetLink(gameObject)
                .OnKill(() =>
                {
                    if (_progressTween == tween)
                    {
                        _progressTween = null;
                    }
                });
            _progressTween = tween;
        }

        private void KillProgressTween()
        {
            _progressTween?.Kill();
            _progressTween = null;
        }

        private void BindButtons()
        {
            if (!_levelBound && levelButton != null)
            {
                levelButton.onClick.AddListener(OnLevelPillClicked);
                _levelBound = true;
            }

            if (!_restartBound && restartButton != null)
            {
                restartButton.onClick.AddListener(OnRestartClicked);
                _restartBound = true;
            }

            if (!_homeBound && homeButton != null)
            {
                homeButton.onClick.AddListener(OnHomeClicked);
                _homeBound = true;
            }
        }

        private void UnbindButtons()
        {
            if (_levelBound && levelButton != null)
            {
                levelButton.onClick.RemoveListener(OnLevelPillClicked);
                _levelBound = false;
            }

            if (_restartBound && restartButton != null)
            {
                restartButton.onClick.RemoveListener(OnRestartClicked);
                _restartBound = false;
            }

            if (_homeBound && homeButton != null)
            {
                homeButton.onClick.RemoveListener(OnHomeClicked);
                _homeBound = false;
            }
        }

        private void UnsubscribeController()
        {
            if (_controller == null)
            {
                return;
            }

            _controller.LevelStarted -= OnLevelStarted;
            _controller = null;
        }

        private static string[] BuildPercentLabels()
        {
            string[] labels = new string[101];
            for (int i = 0; i <= 100; i++)
            {
                labels[i] = i + "%";
            }

            return labels;
        }
    }
}
