using System;
using DG.Tweening;
using SnackyGo.Core.Contracts;
using SnackyGo.Core.Foundation;
using UnityEngine;

namespace SnackyGo.Features.Gameplay
{
    /// <summary>
    /// Điều phối chạy lần lượt các <see cref="ILevelIntro"/> (MechanicIntro Order 10 → LevelTutorial Order 20)
    /// mỗi khi <see cref="GameplayController.LevelStarted"/> phát ra.
    /// Khóa input bằng <see cref="InputGate"/> trong khi intro đang chờ / chạy; hủy toàn bộ và mở khóa khi nạp màn khác,
    /// kết thúc màn hoặc quay về Main Menu (<see cref="ScreenChangedEvent"/>).
    /// </summary>
    public class LevelIntroSequencer : MonoBehaviour
    {
        private GameplayController _gameplay;
        private LevelIntroRunner _runner;
        private Tween _delayTween;
        private bool _subscribed;
        private bool _handledInitialLevel;

        /// <summary>Đúng nếu đang có intro chạy hoặc chờ chạy.</summary>
        public bool IsRunning => _runner != null && _runner.IsRunning;

        /// <summary>GameBootstrap gọi trước Awake / OnEnable / Start để gắn GameplayController và danh sách intro.</summary>
        public void Init(GameplayController gameplay, ILevelIntro[] introList)
        {
            Unsubscribe();
            CancelAll();

            _gameplay = gameplay;
            _handledInitialLevel = false;

            if (_runner == null)
            {
                _runner = new LevelIntroRunner(
                    introList,
                    SetInputLocked,
                    ScheduleDelay,
                    CancelDelay,
                    IsIntroAlive);
            }
            else
            {
                _runner.SetIntros(introList);
            }

            if (isActiveAndEnabled)
            {
                Subscribe();
            }
        }

        /// <summary>Hủy toàn bộ intro đang chạy / đang chờ và mở khóa <see cref="InputGate"/>.</summary>
        public void CancelAll()
        {
            _runner?.Cancel();
            CancelDelay();
            InputGate.Unlock(this);
        }

        private void OnEnable()
        {
            Subscribe();
        }

        private void Start()
        {
            // Trường hợp Play-test được GameplayController.Init nạp sẵn trước khi Sequencer kịp đăng ký sự kiện.
            if (!_handledInitialLevel
                && _gameplay != null
                && _gameplay.CurrentLevelData != null
                && _gameplay.IsPlaying)
            {
                HandleLevelStarted(_gameplay.CurrentLevelIndex);
            }
        }

        private void OnDisable()
        {
            Unsubscribe();
            CancelAll();
        }

        private void OnDestroy()
        {
            Unsubscribe();
            CancelAll();
        }

        private void Subscribe()
        {
            if (_subscribed || _gameplay == null)
            {
                return;
            }

            _gameplay.LevelStarted += HandleLevelStarted;
            _gameplay.LevelEnded += HandleLevelEnded;
            EventBus<ScreenChangedEvent>.Subscribe(HandleScreenChanged);
            _subscribed = true;
        }

        private void Unsubscribe()
        {
            if (!_subscribed)
            {
                return;
            }

            if (_gameplay != null)
            {
                _gameplay.LevelStarted -= HandleLevelStarted;
                _gameplay.LevelEnded -= HandleLevelEnded;
            }

            EventBus<ScreenChangedEvent>.Unsubscribe(HandleScreenChanged);
            _subscribed = false;
        }

        private void HandleLevelStarted(int levelIndex)
        {
            _handledInitialLevel = true;
            if (_runner == null || _gameplay == null)
            {
                return;
            }

            LevelIntroContext context = new LevelIntroContext(
                _gameplay.CurrentLevelData,
                _gameplay.Board,
                levelIndex,
                _gameplay.IsPlayTest);

            _runner.Begin(context);
        }

        private void HandleLevelEnded(GameOutcome outcome)
        {
            CancelAll();
        }

        private void HandleScreenChanged(ScreenChangedEvent evt)
        {
            if (evt.IsMenu)
            {
                CancelAll();
            }
        }

        private void SetInputLocked(bool locked)
        {
            InputGate.Set(this, locked);
        }

        private void ScheduleDelay(float delay, Action onReady)
        {
            CancelDelay();

            Tween tween = null;
            tween = DOVirtual.DelayedCall(delay, () => onReady?.Invoke(), ignoreTimeScale: true)
                .SetLink(gameObject)
                .OnKill(() =>
                {
                    if (_delayTween == tween)
                    {
                        _delayTween = null;
                    }
                });

            _delayTween = tween;
        }

        private void CancelDelay()
        {
            _delayTween?.Kill();
            _delayTween = null;
        }

        private static bool IsIntroAlive(ILevelIntro intro)
        {
            if (intro == null)
            {
                return false;
            }

            return !(intro is UnityEngine.Object unityObj) || unityObj != null;
        }
    }
}
