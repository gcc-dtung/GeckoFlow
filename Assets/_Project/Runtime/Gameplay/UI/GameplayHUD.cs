using System;
using DG.Tweening;
using SnackyGo.Core.Contracts;
using SnackyGo.Core.Foundation;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace SnackyGo.Features.Gameplay
{
    /// <summary>
    /// Thanh HUD phía trên trong màn chơi (GDD mục 8.1): hiển thị nút chơi lại, khung tên màn ("LEVEL N")
    /// và thanh tiến độ tranh kèm phần trăm. Chỉ cập nhật chuỗi phần trăm và thanh tiến độ khi giá trị làm tròn
    /// thay đổi để tránh cấp phát mỗi frame.
    /// </summary>
    public class GameplayHUD : MonoBehaviour
    {
        private const float ProgressFillTweenDuration = 0.25f;
        private const float ProgressTextPunchScale = 0.18f;
        private const float ProgressMilestonePunchScale = 0.35f;
        private const float ProgressTextPunchDuration = 0.25f;
        private const int ProgressTextPunchVibrato = 6;
        private const float ProgressTextPunchElasticity = 0.6f;
        private const int ProgressMilestoneStep = 25;
        private const int MaxPhaseDots = 3;

        private static readonly string[] PercentLabels = BuildPercentLabels();

        [SerializeField] private TextMeshProUGUI levelText;
        [SerializeField] private TextMeshProUGUI progressText;
        [SerializeField] private Image progressFill;
        [SerializeField] private Button levelButton;
        [SerializeField] private Button restartButton;
        [SerializeField] private Button homeButton;
        [SerializeField] private Button speedButton;
        [SerializeField] private Image speedButtonImage;
        [SerializeField] private Sprite speedOffSprite;
        [SerializeField] private Sprite speedOnSprite;
        [SerializeField] private TextMeshProUGUI speedLabel;
        [Header("Chỉ báo phase (bỏ trống thì không hiện)")]
        [SerializeField] private RectTransform phaseDots;
        [Tooltip("Chấm mẫu, con của phaseDots, tắt sẵn.")]
        [SerializeField] private Image phaseDotTemplate;
        [SerializeField] private Color phaseDotDoneColor = Color.white;
        [SerializeField] private Color phaseDotCurrentColor = new Color(1f, 0.78f, 0.25f, 1f);
        [SerializeField] private Color phaseDotPendingColor = new Color(1f, 1f, 1f, 0.35f);

        private GameplayController _controller;
        private IMenuPopups _popups;
        private Tween _progressTween;
        private Tween _progressTextPunchTween;
        private Tween _speedPunchTween;
        private Tween _phasePunchTween;
        private readonly Image[] _phaseDotImages = new Image[MaxPhaseDots];
        private int _lastPercent = -1;
        private bool _levelBound;
        private float _lastLevelPillTapTime = float.NegativeInfinity;
        private bool _restartBound;
        private bool _homeBound;
        private bool _speedBound;

        /// <summary>Phát ra khi người chơi bấm nút về Home trên HUD (giữ tương thích khi còn gán <c>homeButton</c>).</summary>
        public event Action HomeClicked;

        /// <summary>Khoảng tối đa giữa 2 lần chạm khung "Level N" để tính là chạm đúp (giây, không tính time scale).</summary>
        public const float LevelPillDoubleTapSeconds = 0.4f;

        /// <summary>Phát ra khi người chơi chạm đúp khung "LEVEL N" trên HUD để mở popup Chọn màn (chạm 1 lần không mở, tránh bấm nhầm).</summary>
        public event Action LevelPillClicked;

        /// <summary>Hàm thuần định dạng chữ màn "Level N" từ chỉ số màn 0-based.</summary>
        public static string FormatLevelLabel(int levelIndex)
        {
            int displayNumber = levelIndex >= 0 ? levelIndex + 1 : 1;
            return $"Level {displayNumber}";
        }

        /// <summary>Hàm thuần quy đổi tiến độ tranh 0..1 sang phần trăm làm tròn 0..100.</summary>
        public static int ComputeProgressPercent(float progress)
        {
            return Mathf.Clamp(Mathf.RoundToInt(Mathf.Clamp01(progress) * 100f), 0, 100);
        }

        /// <summary>Hàm thuần chọn màu chấm phase: chấm trước phase hiện tại = xong, đúng phase = hiện tại, sau = chưa tới.</summary>
        public static Color PhaseDotColor(int dotIndex, int phaseIndex, Color done, Color current, Color pending)
        {
            if (dotIndex < phaseIndex)
            {
                return done;
            }

            return dotIndex == phaseIndex ? current : pending;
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
            KillProgressTweens(resetScale: true);
            BindButtons();

            _controller = controller;
            _popups = popups;
            _lastPercent = -1;

            if (_controller == null)
            {
                return;
            }

            _controller.LevelStarted += OnLevelStarted;
            _controller.PhaseStarted += OnPhaseStarted;
            _controller.Speed2xChanged += OnSpeed2xChanged;
            RefreshLevelText(_controller.CurrentLevelIndex);
            RefreshProgress(force: true);
            RefreshSpeedButton(_controller.IsSpeed2x, animate: false);
            RefreshPhaseDots(punch: false);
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
            KillProgressTweens(resetScale: true);
            _speedPunchTween?.Kill();
            _speedPunchTween = null;
            KillPhasePunch(resetScale: true);
        }

        private void OnDestroy()
        {
            KillProgressTweens(resetScale: false);
            _speedPunchTween?.Kill();
            _speedPunchTween = null;
            KillPhasePunch(resetScale: false);
            UnsubscribeController();
            UnbindButtons();
        }

        private void OnLevelStarted(int levelIndex)
        {
            RefreshLevelText(levelIndex);
            RefreshProgress(force: true);
            if (_controller != null)
            {
                RefreshSpeedButton(_controller.IsSpeed2x, animate: false);
            }

            RefreshPhaseDots(punch: false);
        }

        private void OnPhaseStarted(int phase1Based, int total)
        {
            RefreshPhaseDots(punch: true);
        }

        /// <summary>Hiện / ẩn hàng chấm theo số phase của màn và tô màu theo phase hiện tại; chấm hiện tại nảy nhẹ khi <paramref name="punch"/>.</summary>
        private void RefreshPhaseDots(bool punch)
        {
            if (phaseDots == null || phaseDotTemplate == null || _controller == null)
            {
                return;
            }

            int count = Mathf.Clamp(_controller.PhaseCount, 1, MaxPhaseDots);
            phaseDots.gameObject.SetActive(count > 1);
            KillPhasePunch(resetScale: true);
            if (count <= 1)
            {
                return;
            }

            int current = _controller.PhaseIndex;
            for (int i = 0; i < MaxPhaseDots; i++)
            {
                if (_phaseDotImages[i] == null)
                {
                    _phaseDotImages[i] = Instantiate(phaseDotTemplate, phaseDots);
                }

                Image dot = _phaseDotImages[i];
                dot.gameObject.SetActive(i < count);
                dot.color = PhaseDotColor(i, current, phaseDotDoneColor, phaseDotCurrentColor, phaseDotPendingColor);
            }

            if (punch && Application.isPlaying && gameObject.activeInHierarchy && current < count)
            {
                _phasePunchTween = _phaseDotImages[current].transform
                    .DOPunchScale(Vector3.one * 0.4f, 0.35f, 5, 0.6f)
                    .SetUpdate(true)
                    .SetLink(gameObject);
            }
        }

        private void KillPhasePunch(bool resetScale)
        {
            _phasePunchTween?.Kill();
            _phasePunchTween = null;
            if (resetScale)
            {
                for (int i = 0; i < MaxPhaseDots; i++)
                {
                    if (_phaseDotImages[i] != null)
                    {
                        _phaseDotImages[i].transform.localScale = Vector3.one;
                    }
                }
            }
        }

        private void OnSpeedButtonClicked()
        {
            if (_controller == null)
            {
                return;
            }

            _controller.ToggleSpeed2x();
        }

        private void OnSpeed2xChanged(bool is2x)
        {
            RefreshSpeedButton(is2x, animate: true);
        }

        private void RefreshSpeedButton(bool is2x, bool animate)
        {
            if (speedButtonImage != null)
            {
                Sprite target = is2x ? speedOnSprite : speedOffSprite;
                if (target != null)
                {
                    speedButtonImage.sprite = target;
                }
                else
                {
                    speedButtonImage.color = is2x
                        ? new Color32(0x3E, 0xE0, 0x5C, 0xFF)
                        : new Color32(0x72, 0x78, 0xB2, 0xFF);
                }
            }

            if (speedLabel != null)
            {
                speedLabel.SetText("2x");
            }

            if (animate && speedButton != null && Application.isPlaying && gameObject.activeInHierarchy)
            {
                _speedPunchTween?.Kill();
                speedButton.transform.localScale = Vector3.one;
                _speedPunchTween = speedButton.transform.DOPunchScale(Vector3.one * 0.12f, 0.2f, 4, 0.5f)
                    .SetUpdate(true)
                    .SetLink(gameObject);
            }
        }

        private void OnLevelPillClicked()
        {
            float now = Time.unscaledTime;
            if (now - _lastLevelPillTapTime > LevelPillDoubleTapSeconds)
            {
                _lastLevelPillTapTime = now;
                return;
            }

            _lastLevelPillTapTime = float.NegativeInfinity;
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

            int prevPercent = _lastPercent;
            _lastPercent = percent;
            if (progressText != null)
            {
                progressText.SetText(PercentLabels[percent]);
            }

            bool increased = !force && prevPercent >= 0 && percent > prevPercent;
            UpdateProgressFill(progress, immediate: !increased);

            if (increased)
            {
                // Mốc 25 / 50 / 75 / 100%: nảy progressText to hơn (ProgressBar có pivot góc dưới-trái và kéo ngang sát nút Cài đặt).
                bool crossedMilestone = (percent / ProgressMilestoneStep) > (prevPercent / ProgressMilestoneStep);
                PlayProgressTextPunch(crossedMilestone);
            }
            else
            {
                KillProgressTextPunchTween(resetScale: true);
            }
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

        private void PlayProgressTextPunch(bool milestone)
        {
            KillProgressTextPunchTween(resetScale: true);
            if (progressText == null || !Application.isPlaying || !gameObject.activeInHierarchy)
            {
                return;
            }

            float punchScale = milestone ? ProgressMilestonePunchScale : ProgressTextPunchScale;
            Tween tween = null;
            tween = progressText.transform
                .DOPunchScale(
                    Vector3.one * punchScale,
                    ProgressTextPunchDuration,
                    ProgressTextPunchVibrato,
                    ProgressTextPunchElasticity)
                .SetUpdate(true)
                .SetLink(gameObject)
                .OnKill(() =>
                {
                    if (_progressTextPunchTween == tween)
                    {
                        if (progressText != null)
                        {
                            progressText.transform.localScale = Vector3.one;
                        }

                        _progressTextPunchTween = null;
                    }
                });
            _progressTextPunchTween = tween;
        }

        private void KillProgressTweens(bool resetScale)
        {
            KillProgressTween();
            KillProgressTextPunchTween(resetScale);
        }

        private void KillProgressTween()
        {
            Tween tween = _progressTween;
            _progressTween = null;
            tween?.Kill();
        }

        private void KillProgressTextPunchTween(bool resetScale)
        {
            Tween tween = _progressTextPunchTween;
            _progressTextPunchTween = null;
            tween?.Kill();
            if (resetScale && progressText != null)
            {
                progressText.transform.localScale = Vector3.one;
            }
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

            if (!_speedBound && speedButton != null)
            {
                speedButton.onClick.AddListener(OnSpeedButtonClicked);
                _speedBound = true;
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

            if (_speedBound && speedButton != null)
            {
                speedButton.onClick.RemoveListener(OnSpeedButtonClicked);
                _speedBound = false;
            }
        }

        private void UnsubscribeController()
        {
            if (_controller == null)
            {
                return;
            }

            _controller.LevelStarted -= OnLevelStarted;
            _controller.PhaseStarted -= OnPhaseStarted;
            _controller.Speed2xChanged -= OnSpeed2xChanged;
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
