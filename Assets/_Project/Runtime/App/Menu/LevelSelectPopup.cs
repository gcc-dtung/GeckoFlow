using System;
using System.Collections.Generic;
using SnackyGo.Core.Foundation;
using SnackyGo.Features.Gameplay;
using SnackyGo.Shared;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace SnackyGo.Game
{
    /// <summary>
    /// Popup Chọn màn (GDD mục 8.3): hiển thị lưới 4 cột cuộn dọc các màn chơi (số màn, 0–3 sao, icon cơ chế mới,
    /// dấu màn khó và trạng thái khóa) bằng template ẩn + pool. Mở trong ván thì tạm dừng, đóng không chọn màn thì chơi tiếp;
    /// bấm màn đã mở sẽ đóng popup, lưu màn đã chọn vào tiến trình và vào chơi ngay.
    /// </summary>
    public class LevelSelectPopup : PopupView
    {
        private const string TitleCopy = "Chọn màn";

        [SerializeField] private TMP_Text titleText;
        [SerializeField] private Image totalStarsIcon;
        [SerializeField] private TMP_Text totalStarsText;
        [SerializeField] private Button closeButton;
        [SerializeField] private Button dimCloseButton;
        [SerializeField] private ScrollRect scrollRect;
        [SerializeField] private RectTransform gridContent;
        [SerializeField] private LevelSelectCellView cellTemplate;
        [Tooltip("Cho phép chọn chơi thử bất kỳ màn nào trong LevelDatabase (tắt khi build phát hành).")]
        [SerializeField] private bool allowSelectAnyLevel = true;

        private readonly List<LevelSelectCellView> _pool = new List<LevelSelectCellView>();
        private readonly List<LevelData> _levelDataCache = new List<LevelData>();

        private LevelDatabase _levels;
        private MechanicInfoDatabase _mechanicInfos;
        private GameplayController _gameplay;
        private ScreenFlow _screenFlow;
        private Action<int> _onCellSelectedAction;
        private bool _pausedGame;
        private bool _buttonsBound;

        /// <summary>GameBootstrap gọi trước Awake / OnEnable / Start để cung cấp database màn, cơ chế, gameplay và luồng màn hình.</summary>
        public void Init(
            LevelDatabase levels,
            MechanicInfoDatabase mechanicInfos,
            GameplayController gameplay,
            ScreenFlow screenFlow)
        {
            _levels = levels;
            _mechanicInfos = mechanicInfos;
            _gameplay = gameplay;
            _screenFlow = screenFlow;

            if (cellTemplate != null)
            {
                cellTemplate.gameObject.SetActive(false);
            }
        }

        /// <summary>Mở popup Chọn màn và đồng bộ lại lưới ô màn theo tiến trình mới nhất.</summary>
        public void Show()
        {
            EnsureHeaderSprites();
            if (titleText != null)
            {
                titleText.SetText(TitleCopy);
            }

            if (IsOpen)
            {
                RefreshGrid();
                return;
            }

            Open();
        }

        protected override void Awake()
        {
            base.Awake();
            _onCellSelectedAction = HandleCellSelected;
            EnsureHeaderSprites();
            BindButtons();

            if (cellTemplate != null)
            {
                cellTemplate.gameObject.SetActive(false);
            }
        }

        private void OnDestroy()
        {
            UnbindButtons();
        }

        protected override void OnOpened()
        {
            if (!_pausedGame && _gameplay != null && _gameplay.IsPlaying)
            {
                _pausedGame = true;
                _gameplay.Pause();
            }

            RefreshGrid();
            if (scrollRect != null)
            {
                scrollRect.verticalNormalizedPosition = 1f;
            }
        }

        protected override void OnClosed()
        {
            _pausedGame = false;
        }

        private void RefreshGrid()
        {
            if (cellTemplate != null)
            {
                cellTemplate.gameObject.SetActive(false);
            }

            int levelCount = _levels != null ? _levels.LevelCount : 0;
            int highestCompleted = _gameplay != null ? _gameplay.HighestCompletedLevel : -1;
            int currentLevel = _gameplay != null
                ? (_screenFlow != null && !_screenFlow.IsMenu ? _gameplay.CurrentLevelIndex : _gameplay.SavedLevelIndex)
                : 0;
            int totalStars = _gameplay != null ? _gameplay.TotalStars : 0;

            if (totalStarsText != null)
            {
                totalStarsText.SetText($"{totalStars}/{levelCount * StarRules.MaxStars}");
            }

            if (cellTemplate == null || gridContent == null)
            {
                DeactivateUnusedCells(0);
                return;
            }

            if (_onCellSelectedAction == null)
            {
                _onCellSelectedAction = HandleCellSelected;
            }

            _levelDataCache.Clear();
            for (int i = 0; i < levelCount; i++)
            {
                _levelDataCache.Add(TryGetLevelData(i));
            }

            bool[] newMechanicFlags = LevelSelectRules.ComputeNewMechanicFlags(_levelDataCache);

            for (int i = 0; i < levelCount; i++)
            {
                LevelSelectCellView cell = GetOrCreateCell(i);
                cell.name = $"LevelCell_{i + 1}";
                cell.gameObject.SetActive(true);

                bool unlocked = allowSelectAnyLevel || LevelSelectRules.IsUnlocked(i, highestCompleted);
                bool isCurrent = unlocked && i == currentLevel;
                int earnedStars = _gameplay != null ? _gameplay.GetLevelStars(i) : 0;

                LevelData levelData = _levelDataCache[i];
                bool isHard = levelData != null && levelData.hard;
                MechanicInfo introMechanic = ResolvePrimaryIntroMechanic(levelData);
                bool hasNewMechanic = i < newMechanicFlags.Length && newMechanicFlags[i];

                cell.Bind(i, unlocked, isCurrent, earnedStars, isHard, introMechanic, _onCellSelectedAction, hasNewMechanic);
            }

            DeactivateUnusedCells(levelCount);
        }

        private LevelSelectCellView GetOrCreateCell(int index)
        {
            if (index < _pool.Count && _pool[index] != null)
            {
                return _pool[index];
            }

            LevelSelectCellView created = Instantiate(cellTemplate, gridContent);
            if (index < _pool.Count)
            {
                _pool[index] = created;
            }
            else
            {
                _pool.Add(created);
            }

            return created;
        }

        private void DeactivateUnusedCells(int activeCount)
        {
            for (int i = activeCount; i < _pool.Count; i++)
            {
                if (_pool[i] != null)
                {
                    _pool[i].gameObject.SetActive(false);
                }
            }
        }

        private LevelData TryGetLevelData(int index)
        {
            if (_levels == null || index < 0 || index >= _levels.LevelCount)
            {
                return null;
            }

            try
            {
                return _levels.GetLevel(index);
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[LevelSelectPopup] Không thể đọc dữ liệu màn #{index}: {ex.Message}", this);
                return null;
            }
        }

        private MechanicInfo ResolvePrimaryIntroMechanic(LevelData level)
        {
            if (level == null || level.introMechanics == null || level.introMechanics.Count == 0)
            {
                return null;
            }

            for (int i = 0; i < level.introMechanics.Count; i++)
            {
                string id = level.introMechanics[i];
                if (string.IsNullOrWhiteSpace(id))
                {
                    continue;
                }

                if (_mechanicInfos != null)
                {
                    MechanicInfo found = _mechanicInfos.Get(id);
                    if (found != null)
                    {
                        return found;
                    }
                }

                return MechanicInfoDatabase.GetFallback(id);
            }

            return null;
        }

        private void HandleCellSelected(int levelIndex)
        {
            if (!IsOpen)
            {
                return;
            }

            int highestCompleted = _gameplay != null ? _gameplay.HighestCompletedLevel : -1;
            if (!allowSelectAnyLevel && !LevelSelectRules.IsUnlocked(levelIndex, highestCompleted))
            {
                return;
            }

            // Đang chuyển sang màn mới nên không gọi Resume cho ván cũ khi đóng popup.
            _pausedGame = false;
            Close();

            if (_gameplay != null)
            {
                _gameplay.SetSavedLevel(levelIndex);
            }

            if (_screenFlow != null)
            {
                if (_screenFlow.IsMenu)
                {
                    _screenFlow.Play();
                }
                else
                {
                    _screenFlow.EnterGame();
                }
            }
            else
            {
                _gameplay?.LoadSavedLevel();
            }
        }

        private void HandleCloseClicked()
        {
            if (!IsOpen)
            {
                return;
            }

            bool shouldResume = _pausedGame;
            _pausedGame = false;
            Close();

            if (shouldResume && _gameplay != null && (_screenFlow == null || !_screenFlow.IsMenu))
            {
                _gameplay.Resume();
            }
        }

        private void EnsureHeaderSprites()
        {
            if (totalStarsIcon != null && totalStarsIcon.sprite == null)
            {
                totalStarsIcon.sprite = ProceduralSprites.Star;
            }
        }

        private void BindButtons()
        {
            if (_buttonsBound)
            {
                return;
            }

            if (closeButton != null)
            {
                closeButton.onClick.AddListener(HandleCloseClicked);
            }

            if (dimCloseButton != null)
            {
                dimCloseButton.onClick.AddListener(HandleCloseClicked);
            }

            _buttonsBound = true;
        }

        private void UnbindButtons()
        {
            if (!_buttonsBound)
            {
                return;
            }

            if (closeButton != null)
            {
                closeButton.onClick.RemoveListener(HandleCloseClicked);
            }

            if (dimCloseButton != null)
            {
                dimCloseButton.onClick.RemoveListener(HandleCloseClicked);
            }

            _buttonsBound = false;
        }
    }
}
