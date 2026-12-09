using DG.Tweening;
using SnackyGo.Core.Contracts;
using UnityEngine;

namespace SnackyGo.Features.Gameplay
{
    /// <summary>Loại popup hiển thị khi màn chơi kết thúc thua.</summary>
    public enum DefeatPopupKind
    {
        None,
        TrayFull,
        Lose,
        TimeUp
    }

    /// <summary>
    /// Gốc UI màn chơi: nối <see cref="GameplayHUD"/>, <see cref="ToastView"/> và các popup kết quả
    /// (<see cref="WinPopup"/>, <see cref="TrayFullPopup"/>, <see cref="LosePopup"/>) với <see cref="GameplayController"/>.
    /// </summary>
    public class GameplayUI : MonoBehaviour
    {
        private const float ResultPopupDelaySeconds = 0.4f;
        private static readonly string[] PraiseWords = { "Nice!", "Great!", "Wow!", "Amazing!" };

        [SerializeField] private GameplayHUD hud;
        [SerializeField] private ToastView toast;
        [SerializeField] private PraisePopView praisePop;
        [SerializeField] private WinPopup winPopup;
        [SerializeField] private TrayFullPopup trayFullPopup;
        [SerializeField] private LosePopup losePopup;

        private GameplayController _controller;
        private Tween _popupDelayTween;

        /// <summary>Thanh HUD phía trên màn chơi (App nối sự kiện bấm viên thuốc "Màn N").</summary>
        public GameplayHUD Hud => hud;

        /// <summary>
        /// Hàm thuần chọn loại popup thua cần mở theo kết quả <paramref name="outcome"/> và khả năng mở thêm ô khay
        /// (<paramref name="canContinue"/>): khay đầy còn ô khóa → <see cref="DefeatPopupKind.TrayFull"/>;
        /// khay đầy hết ô khóa hoặc hết đường đi → <see cref="DefeatPopupKind.Lose"/>.
        /// </summary>
        public static DefeatPopupKind ResolveDefeatPopup(GameOutcome outcome, bool canContinue)
        {
            switch (outcome)
            {
                case GameOutcome.TrayFull:
                    return canContinue ? DefeatPopupKind.TrayFull : DefeatPopupKind.Lose;
                case GameOutcome.NoMoves:
                    return DefeatPopupKind.Lose;
                case GameOutcome.TimeUp:
                    return DefeatPopupKind.TimeUp;
                default:
                    return DefeatPopupKind.None;
            }
        }

        /// <summary>
        /// Trả về câu toast tiếng Việt tương ứng với lý do bị chặn <paramref name="reason"/>,
        /// hoặc <c>null</c> nếu lý do đó không hiển thị toast.
        /// </summary>
        public static string MessageFor(StepBlock reason)
        {
            switch (reason)
            {
                case StepBlock.TrayFull:
                    return "Khay đầy!";
                case StepBlock.HoleClosed:
                    return "Lỗ đang đóng";
                case StepBlock.HoleFrozen:
                    return "Lỗ đang bị băng";
                case StepBlock.HoleWrongColor:
                    return "Sai màu lỗ";
                case StepBlock.GeckoCannotExit:
                    return "Tắc kè chưa vào lỗ được";
                case StepBlock.GeckoCannotMove:
                    return "Tắc kè đang bị khóa";
                case StepBlock.GeckoFrozen:
                    return "Tắc kè đang bị băng";
                case StepBlock.GeckoLocked:
                    return "Cần đủ chìa để mở khóa";
                case StepBlock.GeckoHidden:
                    return "Tắc kè chưa lộ màu";
                case StepBlock.ColorFloor:
                    return "Sàn này chỉ cho tắc kè cùng màu";
                case StepBlock.Mechanic:
                    return "Bị chặn";
                default:
                    return null;
            }
        }

        /// <summary>Khởi tạo UI màn chơi (giữ API cũ không truyền <see cref="IMenuPopups"/>).</summary>
        public void Init(GameplayController controller)
        {
            Init(controller, null);
        }

        /// <summary>
        /// Khởi tạo UI màn chơi, truyền <paramref name="popups"/> cho <see cref="GameplayHUD"/> và đăng ký lắng nghe
        /// các sự kiện của <paramref name="controller"/>.
        /// </summary>
        public void Init(GameplayController controller, IMenuPopups popups)
        {
            UnsubscribeController();
            KillPopupDelay();

            _controller = controller;

            if (hud != null)
            {
                hud.Init(_controller, popups);
            }

            CloseResultPopupsImmediate();

            if (_controller == null)
            {
                return;
            }

            _controller.LevelStarted += OnLevelStarted;
            _controller.LevelEnded += OnLevelEnded;
            _controller.MoveBlocked += OnMoveBlocked;
            _controller.Praised += OnPraised;
        }

        /// <summary>Hủy độ trễ mở popup và đóng ngay mọi popup kết quả (App gọi khi quay về Main Menu).</summary>
        public void ClosePopupsImmediate()
        {
            KillPopupDelay();
            CloseResultPopupsImmediate();
        }

        private void OnDisable()
        {
            KillPopupDelay();
        }

        private void OnDestroy()
        {
            KillPopupDelay();
            UnsubscribeController();
        }

        private void OnLevelStarted(int levelIndex)
        {
            KillPopupDelay();
            CloseResultPopupsImmediate();
        }

        private void OnLevelEnded(GameOutcome outcome)
        {
            if (outcome == GameOutcome.None)
            {
                return;
            }

            KillPopupDelay();

            Tween delay = null;
            delay = DOVirtual.DelayedCall(ResultPopupDelaySeconds, () => OpenResultPopup(outcome), ignoreTimeScale: true)
                .SetLink(gameObject)
                .OnKill(() =>
                {
                    if (_popupDelayTween == delay)
                    {
                        _popupDelayTween = null;
                    }
                });

            _popupDelayTween = delay;
        }

        private void OnMoveBlocked(StepBlock reason)
        {
            // Chủ dự án (2026-11-29): bỏ toast chữ khi kéo bị chặn; tắc kè vẫn rung (DragController).
            // Phản hồi riêng cho từng lý do chặn làm sau – KH-006 trong .docs/KeHoach.md. MessageFor giữ lại để dùng khi đó.
        }

        private void OnPraised(int tier, Vector2? holeScreenPos)
        {
            if (praisePop != null)
            {
                if (holeScreenPos.HasValue)
                {
                    praisePop.ShowTierAt(tier, holeScreenPos.Value);
                }
                else
                {
                    praisePop.ShowTier(tier);
                }
                return;
            }

            if (toast == null || PraiseWords.Length == 0)
            {
                return;
            }

            int clamped = Mathf.Clamp(tier, 0, PraiseWords.Length - 1);
            toast.Show(PraiseWords[clamped]);
        }

        private void OpenResultPopup(GameOutcome outcome)
        {
            if (_controller == null)
            {
                return;
            }

            if (outcome == GameOutcome.Won)
            {
                if (winPopup != null)
                {
                    winPopup.Show(_controller, _controller.LastWinStars);
                }

                return;
            }

            DefeatPopupKind defeat = ResolveDefeatPopup(outcome, _controller.HasLockedTraySlot);
            switch (defeat)
            {
                case DefeatPopupKind.TrayFull:
                    if (trayFullPopup != null)
                    {
                        trayFullPopup.Show(_controller, canContinue: true);
                    }
                    else if (losePopup != null)
                    {
                        losePopup.Show(_controller);
                    }
                    break;
                case DefeatPopupKind.TimeUp:
                    if (trayFullPopup != null)
                    {
                        trayFullPopup.ShowTimeUp(_controller);
                    }
                    else if (losePopup != null)
                    {
                        losePopup.Show(_controller);
                    }
                    break;
                case DefeatPopupKind.Lose:
                    if (losePopup != null)
                    {
                        losePopup.Show(_controller);
                    }
                    break;
            }
        }

        private void CloseResultPopupsImmediate()
        {
            if (winPopup != null)
            {
                winPopup.CloseImmediate();
            }

            if (trayFullPopup != null)
            {
                trayFullPopup.CloseImmediate();
            }

            if (losePopup != null)
            {
                losePopup.CloseImmediate();
            }
        }

        private void KillPopupDelay()
        {
            _popupDelayTween?.Kill();
            _popupDelayTween = null;
        }

        private void UnsubscribeController()
        {
            if (_controller == null)
            {
                return;
            }

            _controller.LevelStarted -= OnLevelStarted;
            _controller.LevelEnded -= OnLevelEnded;
            _controller.MoveBlocked -= OnMoveBlocked;
            _controller.Praised -= OnPraised;
            _controller = null;
        }
    }
}
