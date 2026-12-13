using System;
using System.Collections.Generic;
using DG.Tweening;
using SnackyGo.Core.Contracts;
using SnackyGo.Core.Foundation;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;
using UnityEngine.UI;

namespace SnackyGo.Features.Gameplay
{
    /// <summary>
    /// Dải 3 nút booster phía dưới bảng (GDD mục 7.1):
    /// 0 = Chui lỗ (mở màn 1), 1 = Xóa màu (mở màn 7), 2 = +1 lỗ (mở màn 9).
    /// Quản lý quà tặng mở khóa, trạng thái khóa / số lượt / giá coin, banner chọn mục tiêu,
    /// gợi ý mục tiêu hợp lệ, icon bay khi dùng Xóa màu, chế độ tutorial và mua bằng coin khi hết lượt.
    /// </summary>
    public class BoosterBar : MonoBehaviour
    {
        private const float RayDirectionEpsilon = 1e-5f;
        private const float SelectedScalePeak = 1.14f;
        private const float SelectedScalePulseMin = 1.05f;
        private const float SelectedPopDuration = 0.14f;
        private const float SelectedPulseDuration = 0.42f;
        private const float SelectedBrightenBlend = 0.25f;
        private const float FlyIconDuration = 0.3f;
        private const float FlyIconStartScale = 0.9f;
        private const float FlyIconPeakScale = 1.25f;
        private const float FlyIconEndScale = 0.65f;

        /// <summary>Tham chiếu UI của một ô nút booster đặt sẵn trong scene.</summary>
        [Serializable]
        public class Slot
        {
            public Button button;
            public Image icon;
            public GameObject glow;
            public GameObject lockRoot;
            public TextMeshProUGUI lockLabel;
            public GameObject countBadge;
            public TextMeshProUGUI countText;
            [Tooltip("Badge dấu + hiện khi hết lượt (bấm để mở popup mua)")]
            public GameObject addBadge;
        }

        [SerializeField] private Slot[] slots = new Slot[BoosterRules.Count];
        [SerializeField] private ToastView toast;
        [SerializeField] private BoosterBanner banner;
        [Tooltip("Tùy chọn: Image bay từ nút booster tới điểm chạm trên tranh khi kích hoạt Xóa màu (có thể null).")]
        [SerializeField] private Image flyIcon;

        private readonly Vector3[] _slotCornersScratch = new Vector3[4];

        private GameplayController _controller;
        private ISaveService _save;
        private ICoinWallet _coins;
        private BoosterSave _boosterSave;
        private BoosterBuyPopup _buyPopup;

        private BoosterType? _selected;
        private BoosterType? _tutorialTarget;
        private int _selectedSlotIndex = -1;
        private int _selectionStartFrame = -1;
        private Sequence _selectSequence;
        private Sequence _flySequence;
        private Vector3 _selectedBaseScale = Vector3.one;
        private bool _hasSelectedGraphicColor;
        private Graphic _selectedGraphic;
        private Color _selectedBaseColor;
        private UnityAction[] _slotActions;
        private bool _bannerSubscribed;

        /// <summary>Đúng nếu người chơi đang ở chế độ chọn mục tiêu cho một booster.</summary>
        public bool IsSelecting => _selected.HasValue;

        /// <summary>Loại booster đang được chọn (<c>null</c> nếu không ở chế độ chọn).</summary>
        public BoosterType? SelectedBooster => _selected;

        /// <summary>Bộ điều khiển màn chơi đang nối với dải booster (dùng cho <see cref="BoosterTutorial"/>).</summary>
        public GameplayController Controller => _controller;

        /// <summary>Phát ra sau khi một booster được sử dụng thành công.</summary>
        public event Action<BoosterType> BoosterUsed;

        /// <summary>Phát ra khi người chơi bấm nút booster để vào chế độ chọn mục tiêu.</summary>
        public event Action<BoosterType> SelectionEntered;

        /// <summary>Phát ra khi người chơi chủ động hủy chế độ chọn mục tiêu (nút X trên banner hoặc bấm lại nút booster).</summary>
        public event Action<BoosterType> SelectionCancelled;

        /// <summary>Khởi tạo dải booster từ <see cref="GameBootstrap"/>, đọc dữ liệu save và gắn sự kiện màn chơi / nút bấm.</summary>
        public void Init(GameplayController controller, ISaveService save, ICoinWallet coins, BoosterBuyPopup buyPopup = null)
        {
            CancelSelection();
            KillFlyIcon();
            Unsubscribe();
            UnbindButtons();

            _controller = controller;
            _save = save;
            _coins = coins;
            _buyPopup = buyPopup;
            _tutorialTarget = null;
            _boosterSave = _save != null ? _save.Get<BoosterSave>(BoosterSave.Key) : new BoosterSave();
            _boosterSave.EnsureArrays();

            BindButtons();

            if (_controller != null)
            {
                _controller.LevelStarted += HandleLevelStarted;
                _controller.LevelEnded += HandleLevelEnded;
                _controller.BoostersChanged += Refresh;
            }

            if (_coins != null)
            {
                _coins.Changed += HandleCoinsChanged;
            }

            if (banner != null)
            {
                banner.CancelClicked += HandleBannerCancelClicked;
                _bannerSubscribed = true;
                banner.HideImmediate();
            }

            if (flyIcon != null)
            {
                flyIcon.raycastTarget = false;
                flyIcon.gameObject.SetActive(false);
            }

            if (_controller != null && _controller.Board != null)
            {
                GrantUnlockGiftsIfNeeded(_controller.CurrentLevelIndex);
            }

            Refresh();
        }

        /// <summary>Cập nhật hiển thị khóa, icon, quầng sáng, số lượt hoặc giá coin cho cả 3 nút booster.</summary>
        public void Refresh()
        {
            if (slots == null)
            {
                return;
            }

            int levelIndex = _controller != null ? _controller.CurrentLevelIndex : 0;
            int count = Mathf.Min(slots.Length, BoosterRules.Count);

            for (int i = 0; i < count; i++)
            {
                Slot slot = slots[i];
                if (slot == null)
                {
                    continue;
                }

                BoosterType type = (BoosterType)i;
                bool unlocked = BoosterRules.IsUnlocked(type, levelIndex);

                if (slot.lockRoot != null)
                {
                    slot.lockRoot.SetActive(!unlocked);
                }

                if (slot.lockLabel != null)
                {
                    slot.lockLabel.gameObject.SetActive(!unlocked);
                }

                if (slot.icon != null)
                {
                    // Tránh tắt cả GameObject nút nếu người dựng scene gán thẳng Image của Button làm icon.
                    if (slot.button != null && slot.icon.gameObject == slot.button.gameObject)
                    {
                        slot.icon.enabled = unlocked;
                    }
                    else
                    {
                        slot.icon.gameObject.SetActive(unlocked);
                    }
                }

                bool showGlow = unlocked
                    && ((_selected.HasValue && _selected.Value == type)
                        || (_tutorialTarget.HasValue && _tutorialTarget.Value == type));
                if (slot.glow != null)
                {
                    slot.glow.SetActive(showGlow);
                }

                if (!unlocked)
                {
                    if (slot.lockLabel != null)
                    {
                        slot.lockLabel.SetText($"Lv {BoosterRules.UnlockLevelIndex(type) + 1}");
                    }

                    if (slot.countBadge != null)
                    {
                        slot.countBadge.SetActive(false);
                    }

                    if (slot.addBadge != null)
                    {
                        slot.addBadge.SetActive(false);
                    }

                    continue;
                }

                int owned = _boosterSave != null ? _boosterSave.GetCount(type) : 0;
                if (slot.countBadge != null)
                {
                    slot.countBadge.SetActive(owned > 0);
                }

                if (slot.addBadge != null)
                {
                    slot.addBadge.SetActive(owned <= 0);
                }

                if (slot.countText != null && owned > 0)
                {
                    slot.countText.SetText("{0}", owned);
                }
            }
        }

        /// <summary>Thoát chế độ chọn booster, tắt gợi ý mục tiêu / banner, trả nút về bình thường và bật lại kéo thả nếu màn đang chơi.</summary>
        public void CancelSelection()
        {
            CancelSelectionInternal(notifyCancelled: false);
        }

        /// <summary>
        /// Bắt đầu hướng dẫn mở khóa booster <paramref name="type"/>: chỉ cho bấm nút này (bỏ qua <see cref="InputGate"/>),
        /// đảm bảo có ít nhất 1 lượt (tặng thêm nếu đang bằng 0) và bật quầng sáng trên nút.
        /// </summary>
        public void BeginTutorial(BoosterType type)
        {
            CancelSelectionInternal(notifyCancelled: false);
            _tutorialTarget = type;

            if (_boosterSave != null && _boosterSave.GetCount(type) <= 0)
            {
                _boosterSave.AddCount(type, 1);
                _save?.MarkDirty();
            }

            Refresh();
        }

        /// <summary>Kết thúc giới hạn nút của tutorial mở khóa booster.</summary>
        public void EndTutorial()
        {
            if (!_tutorialTarget.HasValue)
            {
                return;
            }

            _tutorialTarget = null;
            Refresh();
        }

        /// <summary>Tính khung hình chữ nhật tọa độ pixel màn hình của nút booster <paramref name="type"/> (dùng cho spotlight tutorial).</summary>
        public bool TryGetSlotScreenRect(BoosterType type, out Rect screenRect)
        {
            screenRect = Rect.zero;
            int index = (int)type;
            if (slots == null || index < 0 || index >= slots.Length)
            {
                return false;
            }

            Slot slot = slots[index];
            if (slot == null)
            {
                return false;
            }

            RectTransform rt = slot.button != null
                ? slot.button.transform as RectTransform
                : (slot.icon != null ? slot.icon.rectTransform : null);
            if (rt == null)
            {
                return false;
            }

            Canvas.ForceUpdateCanvases();
            rt.GetWorldCorners(_slotCornersScratch);

            Graphic graphic = slot.button != null && slot.button.targetGraphic != null
                ? slot.button.targetGraphic
                : slot.icon;
            Canvas canvas = graphic != null ? graphic.canvas : null;
            Camera uiCam = canvas != null && canvas.renderMode != RenderMode.ScreenSpaceOverlay
                ? canvas.worldCamera
                : null;

            Vector2 c0 = RectTransformUtility.WorldToScreenPoint(uiCam, _slotCornersScratch[0]);
            float minX = c0.x;
            float maxX = c0.x;
            float minY = c0.y;
            float maxY = c0.y;

            for (int i = 1; i < 4; i++)
            {
                Vector2 p = RectTransformUtility.WorldToScreenPoint(uiCam, _slotCornersScratch[i]);
                if (p.x < minX) minX = p.x;
                if (p.x > maxX) maxX = p.x;
                if (p.y < minY) minY = p.y;
                if (p.y > maxY) maxY = p.y;
            }

            screenRect = Rect.MinMaxRect(minX, minY, maxX, maxY);
            return true;
        }

        private void Update()
        {
            if (!_selected.HasValue)
            {
                return;
            }

            if (_controller == null || !_controller.IsPlaying || InputGate.IsLocked)
            {
                CancelSelectionInternal(notifyCancelled: false);
                return;
            }

            if (Time.frameCount == _selectionStartFrame)
            {
                return;
            }

            if (!TryReadPointerDown(out Vector2 screenPos, out bool isTouch, out int pointerId))
            {
                return;
            }

            // Bỏ qua chạm lên UI (ví dụ nút X trên banner hoặc bấm lại nút booster).
            if (IsPointerOverUI(isTouch, pointerId))
            {
                return;
            }

            Camera cam = _controller.GameplayCamera;
            if (cam == null)
            {
                CancelSelectionInternal(notifyCancelled: false);
                return;
            }

            if (_selected.Value == BoosterType.ClearColor)
            {
                PictureView pictureView = _controller.PictureView;
                PictureModel picture = _controller.Picture;
                if (pictureView == null || picture == null)
                {
                    CancelSelectionInternal(notifyCancelled: false);
                    return;
                }

                // Chạm ngoài tranh: không làm gì (chỉ hủy bằng nút X hoặc bấm lại nút booster).
                if (!TryScreenToPlane(cam, screenPos, PictureGeometry.PixelHeight, out Vector3 pictureWorld)
                    || !PictureGeometry.TryWorldToCell(pictureView.CurrentFit, pictureWorld, out int row, out int col))
                {
                    return;
                }

                TryApplyClearColorAt(row, col, pictureWorld, picture, cam);
                return;
            }

            BoardView boardView = _controller.BoardView;
            BoardModel board = _controller.Board;
            if (boardView == null || board == null)
            {
                CancelSelectionInternal(notifyCancelled: false);
                return;
            }

            // Chạm ngoài bảng: không làm gì (chỉ hủy bằng nút X hoặc bấm lại nút booster).
            if (!boardView.TryScreenToBoard(cam, screenPos, BoardView.GeckoY, out Vector3 boardWorld)
                || !boardView.TryWorldToCell(boardWorld, out Cell cell))
            {
                return;
            }

            TryApplyBoardBoosterAt(cell, board);
        }

        private void OnDisable()
        {
            CancelSelectionInternal(notifyCancelled: false);
            KillFlyIcon();
        }

        private void OnDestroy()
        {
            CancelSelectionInternal(notifyCancelled: false);
            KillFlyIcon();
            Unsubscribe();
            UnbindButtons();
        }

        private void HandleLevelStarted(int levelIndex)
        {
            CancelSelectionInternal(notifyCancelled: false);
            KillFlyIcon();
            GrantUnlockGiftsIfNeeded(levelIndex);
            Refresh();
        }

        private void HandleLevelEnded(GameOutcome outcome)
        {
            if (_buyPopup != null && _buyPopup.IsOpen)
            {
                _buyPopup.Close();
            }

            CancelSelectionInternal(notifyCancelled: false);
            KillFlyIcon();
        }

        private void HandleCoinsChanged(int newCoins)
        {
            Refresh();
        }

        private void HandleBannerCancelClicked()
        {
            CancelSelectionInternal(notifyCancelled: true);
        }

        private void OnSlotClicked(int index)
        {
            if (index < 0 || index >= BoosterRules.Count)
            {
                return;
            }

            BoosterType type = (BoosterType)index;
            bool isTutorialSlot = _tutorialTarget.HasValue && _tutorialTarget.Value == type;

            // Trong lúc tutorial đang chỉ vào 1 booster: mọi nút khác bấm không làm gì.
            if (_tutorialTarget.HasValue && !isTutorialSlot)
            {
                return;
            }

            if (_controller == null || !_controller.IsPlaying)
            {
                return;
            }

            if (InputGate.IsLocked && !isTutorialSlot)
            {
                return;
            }

            int levelIndex = _controller.CurrentLevelIndex;

            if (!BoosterRules.IsUnlocked(type, levelIndex))
            {
                ShowToast($"Unlocks at Level {BoosterRules.UnlockLevelIndex(type) + 1}");
                AudioManager.Play(SoundId.MoveBlocked);
                AudioManager.Vibrate(HapticType.Warning);
                return;
            }

            if (_selected.HasValue && _selected.Value == type)
            {
                CancelSelectionInternal(notifyCancelled: true);
                return;
            }

            // Khay đã đủ lỗ: chặn trước để không mở popup mua booster không dùng được.
            if (type == BoosterType.TraySlot && _controller.Tray != null && _controller.Tray.UnlockedCount >= TrayModel.MaxSlots)
            {
                ShowToast(TraySlotFullMessage);
                AudioManager.Play(SoundId.MoveBlocked);
                AudioManager.Vibrate(HapticType.Warning);
                return;
            }

            int owned = _boosterSave != null ? _boosterSave.GetCount(type) : 0;
            if (owned <= 0)
            {
                if (_buyPopup != null)
                {
                    _buyPopup.Show(type, GetSlotIconSprite(index), () =>
                    {
                        Refresh();
                        if (_controller != null && _controller.IsPlaying)
                        {
                            UseOrSelect(type, index);
                        }
                    });
                    return;
                }

                int price = BoosterRules.CoinPrice(type);
                if (_coins == null || _coins.Coins < price)
                {
                    ShowToast("Not enough coins");
                    AudioManager.Play(SoundId.MoveBlocked);
                    AudioManager.Vibrate(HapticType.Warning);
                    return;
                }
            }

            UseOrSelect(type, index);
        }

        private void UseOrSelect(BoosterType type, int slotIndex)
        {
            if (type == BoosterType.TraySlot)
            {
                TryApplyTraySlot();
                return;
            }

            EnterSelection(type, slotIndex);
        }

        // +1 lỗ không cần chọn mục tiêu: bấm là mở thêm 1 ô khay.
        private void TryApplyTraySlot()
        {
            const BoosterType type = BoosterType.TraySlot;
            int owned = _boosterSave != null ? _boosterSave.GetCount(type) : 0;
            int price = BoosterRules.CoinPrice(type);
            if (owned <= 0 && (_coins == null || _coins.Coins < price))
            {
                ShowToast("Not enough coins");
                AudioManager.Play(SoundId.MoveBlocked);
                AudioManager.Vibrate(HapticType.Warning);
                return;
            }

            if (!_controller.TryUseTraySlot(out string failMessage))
            {
                if (!string.IsNullOrEmpty(failMessage))
                {
                    ShowToast(failMessage);
                }

                AudioManager.Play(SoundId.MoveBlocked);
                AudioManager.Vibrate(HapticType.Warning);
                return;
            }

            ConsumeBooster(type, owned, price);
            AudioManager.Vibrate(HapticType.Medium);
            Refresh();
            BoosterUsed?.Invoke(type);
        }

        private void EnterSelection(BoosterType type, int slotIndex)
        {
            ClearTargetHighlights();
            ClearSelectionVisual();

            _selected = type;
            _selectedSlotIndex = slotIndex;
            _selectionStartFrame = Time.frameCount;

            if (_controller.Drag != null)
            {
                _controller.Drag.Enabled = false;
            }

            PlaySelectionVisual(slotIndex);
            ApplyTargetHighlights(type);

            Sprite iconSprite = GetSlotIconSprite(slotIndex);
            banner?.Show(iconSprite, BannerTextFor(type));

            AudioManager.Vibrate(HapticType.Selection);
            SelectionEntered?.Invoke(type);
        }

        private void CancelSelectionInternal(bool notifyCancelled)
        {
            BoosterType? prev = _selected;

            ClearTargetHighlights();
            ClearSelectionVisual();
            banner?.Hide();

            if (!prev.HasValue)
            {
                return;
            }

            _selected = null;
            _selectedSlotIndex = -1;
            _selectionStartFrame = -1;

            if (_controller != null && _controller.IsPlaying && !_controller.IsPhaseTransition && _controller.Drag != null)
            {
                _controller.Drag.Enabled = true;
            }

            Refresh();

            if (notifyCancelled)
            {
                SelectionCancelled?.Invoke(prev.Value);
            }
        }

        private void TryApplyClearColorAt(int row, int col, Vector3 worldPoint, PictureModel picture, Camera cam)
        {
            if (!_selected.HasValue || _controller == null)
            {
                return;
            }

            int targetColor = picture.ColorAt(row, col);
            if (targetColor == PictureModel.Empty)
            {
                ShowToast("Tap a coloured pixel");
                AudioManager.Play(SoundId.MoveBlocked);
                AudioManager.Vibrate(HapticType.Warning);
                return;
            }

            BoosterType type = BoosterType.ClearColor;
            int owned = _boosterSave != null ? _boosterSave.GetCount(type) : 0;
            int price = BoosterRules.CoinPrice(type);
            if (owned <= 0 && (_coins == null || _coins.Coins < price))
            {
                ShowToast("Not enough coins");
                AudioManager.Play(SoundId.MoveBlocked);
                AudioManager.Vibrate(HapticType.Warning);
                CancelSelectionInternal(notifyCancelled: false);
                return;
            }

            int slotIndex = _selectedSlotIndex;
            float flyDelay = CanPlayFlyIcon(slotIndex) ? FlyIconDuration : 0f;

            if (!_controller.TryUseClearColor(targetColor, new Cell(row, col), out string failMessage, flyDelay))
            {
                if (!string.IsNullOrEmpty(failMessage))
                {
                    ShowToast(failMessage);
                }

                AudioManager.Play(SoundId.MoveBlocked);
                AudioManager.Vibrate(HapticType.Warning);
                return;
            }

            ConsumeBooster(type, owned, price);
            AudioManager.Vibrate(HapticType.Light);
            PlayFlyIcon(slotIndex, worldPoint, cam);
            CancelSelectionInternal(notifyCancelled: false);
            Refresh();
            BoosterUsed?.Invoke(type);
        }

        private void TryApplyBoardBoosterAt(Cell cell, BoardModel board)
        {
            if (!_selected.HasValue || _controller == null)
            {
                return;
            }

            BoosterType type = _selected.Value;
            int owned = _boosterSave != null ? _boosterSave.GetCount(type) : 0;
            int price = BoosterRules.CoinPrice(type);
            if (owned <= 0 && (_coins == null || _coins.Coins < price))
            {
                ShowToast("Not enough coins");
                AudioManager.Play(SoundId.MoveBlocked);
                AudioManager.Vibrate(HapticType.Warning);
                CancelSelectionInternal(notifyCancelled: false);
                return;
            }

            bool ok;
            string failMessage;

            switch (type)
            {
                case BoosterType.Pull:
                {
                    int geckoId = board.GeckoIdAt(cell);
                    Gecko gecko = geckoId >= 0 && geckoId < board.Geckos.Count ? board.Geckos[geckoId] : null;
                    ok = _controller.TryUsePull(gecko, out failMessage);
                    break;
                }

                default:
                    ok = false;
                    failMessage = null;
                    break;
            }

            if (!ok)
            {
                if (!string.IsNullOrEmpty(failMessage))
                {
                    ShowToast(failMessage);
                }

                AudioManager.Play(SoundId.MoveBlocked);
                AudioManager.Vibrate(HapticType.Warning);
                return;
            }

            ConsumeBooster(type, owned, price);
            AudioManager.Vibrate(HapticType.Medium);
            CancelSelectionInternal(notifyCancelled: false);
            Refresh();
            BoosterUsed?.Invoke(type);
        }

        private void ConsumeBooster(BoosterType type, int owned, int price)
        {
            if (owned > 0)
            {
                _boosterSave.AddCount(type, -1);
                _save?.MarkDirty();
            }
            else if (_coins != null)
            {
                _coins.TrySpend(price);
            }
        }

        private void ApplyTargetHighlights(BoosterType type)
        {
            if (_controller == null || _controller.Board == null || _controller.BoardView == null)
            {
                return;
            }

            // Xóa màu chạm trực tiếp lên tranh nên không bật viền rắn.
            if (type == BoosterType.ClearColor)
            {
                return;
            }

            BoardModel board = _controller.Board;
            BoardView boardView = _controller.BoardView;
            IReadOnlyList<Gecko> geckos = board.Geckos;

            if (type == BoosterType.Pull)
            {
                for (int i = 0; i < geckos.Count; i++)
                {
                    Gecko g = geckos[i];
                    if (g == null || g.IsGone || g.Cells.Count == 0)
                    {
                        continue;
                    }

                    GeckoView gv = boardView.GetGeckoView(g.Id);
                    if (gv == null || gv.IsExiting)
                    {
                        continue;
                    }

                    if (BoosterRules.TryFindPullTarget(board, g, out _, out _, out _))
                    {
                        gv.SetSelectOutline(true);
                    }
                }
            }
        }

        private void ClearTargetHighlights()
        {
            if (_controller == null || _controller.Board == null || _controller.BoardView == null)
            {
                return;
            }

            BoardView boardView = _controller.BoardView;
            IReadOnlyList<Gecko> geckos = _controller.Board.Geckos;
            for (int i = 0; i < geckos.Count; i++)
            {
                Gecko g = geckos[i];
                if (g == null)
                {
                    continue;
                }

                boardView.GetGeckoView(g.Id)?.SetSelectOutline(false);
            }
        }

        private bool CanPlayFlyIcon(int slotIndex)
        {
            if (flyIcon == null || !gameObject.activeInHierarchy)
            {
                return false;
            }

            if (slots == null || slotIndex < 0 || slotIndex >= slots.Length)
            {
                return false;
            }

            Slot slot = slots[slotIndex];
            return slot != null && (slot.icon != null || slot.button != null);
        }

        private void PlayFlyIcon(int slotIndex, Vector3 targetWorld, Camera cam)
        {
            KillFlyIcon();

            if (cam == null || !CanPlayFlyIcon(slotIndex))
            {
                return;
            }

            Slot slot = slots[slotIndex];
            RectTransform flyRt = flyIcon.rectTransform;
            RectTransform parentRect = flyRt.parent as RectTransform;
            if (parentRect == null)
            {
                return;
            }

            Graphic canvasSource = flyIcon.canvas != null
                ? (Graphic)flyIcon
                : (slot.icon != null ? slot.icon : slot.button != null ? slot.button.targetGraphic : null);
            Canvas rootCanvas = canvasSource != null && canvasSource.canvas != null
                ? canvasSource.canvas.rootCanvas
                : null;
            Camera uiCam = rootCanvas != null && rootCanvas.renderMode != RenderMode.ScreenSpaceOverlay
                ? rootCanvas.worldCamera
                : null;

            RectTransform startRt = slot.icon != null
                ? slot.icon.rectTransform
                : slot.button.transform as RectTransform;
            if (startRt == null)
            {
                return;
            }

            Vector2 startScreen = RectTransformUtility.WorldToScreenPoint(uiCam, startRt.TransformPoint(startRt.rect.center));
            Vector3 endScreen3 = cam.WorldToScreenPoint(targetWorld);
            Vector2 endScreen = new Vector2(endScreen3.x, endScreen3.y);

            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(parentRect, startScreen, uiCam, out Vector2 startLocal)
                || !RectTransformUtility.ScreenPointToLocalPointInRectangle(parentRect, endScreen, uiCam, out Vector2 endLocal))
            {
                return;
            }

            flyIcon.sprite = GetSlotIconSprite(slotIndex);
            flyIcon.raycastTarget = false;
            Color c = flyIcon.color;
            c.a = 1f;
            flyIcon.color = c;
            flyRt.anchoredPosition = startLocal;
            flyRt.localScale = Vector3.one * FlyIconStartScale;
            flyIcon.gameObject.SetActive(true);

            Sequence seq = DOTween.Sequence().SetUpdate(true).SetLink(gameObject);
            seq.Join(flyRt.DOAnchorPos(endLocal, FlyIconDuration).SetEase(Ease.InOutQuad));
            seq.Insert(0f, flyRt.DOScale(FlyIconPeakScale, FlyIconDuration * 0.55f).SetEase(Ease.OutQuad));
            seq.Insert(FlyIconDuration * 0.55f, flyRt.DOScale(FlyIconEndScale, FlyIconDuration * 0.45f).SetEase(Ease.InQuad));
            seq.Insert(FlyIconDuration * 0.7f, flyIcon.DOFade(0f, FlyIconDuration * 0.3f));
            seq.OnKill(() =>
            {
                if (_flySequence == seq)
                {
                    _flySequence = null;
                }

                if (flyIcon != null)
                {
                    flyIcon.gameObject.SetActive(false);
                }
            });

            _flySequence = seq;
        }

        private void KillFlyIcon()
        {
            if (_flySequence != null)
            {
                Sequence prev = _flySequence;
                _flySequence = null;
                if (prev.IsActive())
                {
                    prev.Kill(false);
                }
            }

            if (flyIcon != null)
            {
                flyIcon.gameObject.SetActive(false);
            }
        }

        private void GrantUnlockGiftsIfNeeded(int levelIndex)
        {
            if (_boosterSave == null)
            {
                return;
            }

            bool dirty = false;
            for (int i = 0; i < BoosterRules.Count; i++)
            {
                BoosterType type = (BoosterType)i;
                if (BoosterRules.IsUnlocked(type, levelIndex) && !_boosterSave.IsGifted(type))
                {
                    _boosterSave.AddCount(type, BoosterRules.UnlockGift);
                    _boosterSave.MarkGifted(type);
                    dirty = true;
                }
            }

            if (dirty)
            {
                _save?.MarkDirty();
            }
        }

        private void PlaySelectionVisual(int slotIndex)
        {
            if (slots == null || slotIndex < 0 || slotIndex >= slots.Length)
            {
                return;
            }

            Slot slot = slots[slotIndex];
            if (slot == null || slot.button == null)
            {
                return;
            }

            if (slot.glow != null)
            {
                slot.glow.SetActive(true);
            }

            // Nhịp chọn chạy trên icon, không trên nút: ButtonPress cũng scale transform của nút và lấy scale lúc nhấn làm gốc,
            // dùng chung transform thì bấm đúng lúc nút đang co là nút bị nhỏ luôn.
            Transform btnTransform = PulseTarget(slot);
            _selectedBaseScale = btnTransform.localScale;
            if (_selectedBaseScale.sqrMagnitude < 1e-4f)
            {
                _selectedBaseScale = Vector3.one;
            }

            Graphic graphic = slot.button.targetGraphic != null ? slot.button.targetGraphic : slot.icon;
            if (graphic != null)
            {
                _selectedGraphic = graphic;
                _selectedBaseColor = graphic.color;
                _hasSelectedGraphicColor = true;
                graphic.color = Color.Lerp(_selectedBaseColor, Color.white, SelectedBrightenBlend);
            }

            Sequence seq = DOTween.Sequence().SetUpdate(true).SetLink(gameObject);
            seq.Append(btnTransform.DOScale(_selectedBaseScale * SelectedScalePeak, SelectedPopDuration).SetEase(Ease.OutBack));
            seq.Append(btnTransform.DOScale(_selectedBaseScale * SelectedScalePulseMin, SelectedPulseDuration)
                .SetEase(Ease.InOutSine));
            // DOTween không cho vòng lặp vô hạn bên trong Sequence: lặp cả Sequence (nảy lên rồi co lại).
            seq.SetLoops(-1, LoopType.Yoyo);
            seq.OnKill(() =>
            {
                if (_selectSequence == seq)
                {
                    _selectSequence = null;
                }

                if (btnTransform != null)
                {
                    btnTransform.localScale = _selectedBaseScale;
                }
            });

            _selectSequence = seq;
        }

        private static Transform PulseTarget(Slot slot)
        {
            if (slot.icon != null && (slot.button == null || slot.icon.gameObject != slot.button.gameObject))
            {
                return slot.icon.transform;
            }

            return slot.button != null ? slot.button.transform : null;
        }

        private void ClearSelectionVisual()
        {
            if (_selectSequence != null)
            {
                Sequence prev = _selectSequence;
                _selectSequence = null;
                if (prev.IsActive())
                {
                    prev.Kill();
                }
            }

            if (_selectedSlotIndex >= 0 && slots != null && _selectedSlotIndex < slots.Length)
            {
                Slot slot = slots[_selectedSlotIndex];
                if (slot != null)
                {
                    Transform pulse = PulseTarget(slot);
                    if (pulse != null)
                    {
                        pulse.localScale = _selectedBaseScale;
                    }

                    if (slot.glow != null
                        && (!_tutorialTarget.HasValue || (int)_tutorialTarget.Value != _selectedSlotIndex))
                    {
                        slot.glow.SetActive(false);
                    }
                }
            }

            if (_hasSelectedGraphicColor && _selectedGraphic != null)
            {
                _selectedGraphic.color = _selectedBaseColor;
            }

            _hasSelectedGraphicColor = false;
            _selectedGraphic = null;
        }

        private Sprite GetSlotIconSprite(int slotIndex)
        {
            if (slots == null || slotIndex < 0 || slotIndex >= slots.Length)
            {
                return null;
            }

            Slot slot = slots[slotIndex];
            return slot != null && slot.icon != null ? slot.icon.sprite : null;
        }

        private void ShowToast(string message)
        {
            if (toast != null && !string.IsNullOrEmpty(message))
            {
                toast.Show(message);
            }
        }

        internal const string TraySlotFullMessage = "Max holes";

        private static string BannerTextFor(BoosterType type)
        {
            switch (type)
            {
                case BoosterType.Pull:
                    return "Tap a snake to send it home";
                case BoosterType.ClearColor:
                    return "Tap a colour on the picture";
                default:
                    return string.Empty;
            }
        }

        private void BindButtons()
        {
            if (slots == null)
            {
                return;
            }

            if (_slotActions == null || _slotActions.Length != slots.Length)
            {
                _slotActions = new UnityAction[slots.Length];
            }

            int count = Mathf.Min(slots.Length, BoosterRules.Count);
            for (int i = 0; i < count; i++)
            {
                Slot slot = slots[i];
                if (slot == null || slot.button == null)
                {
                    continue;
                }

                int slotIndex = i;
                UnityAction action = () => OnSlotClicked(slotIndex);
                _slotActions[i] = action;
                slot.button.onClick.AddListener(action);
            }
        }

        private void UnbindButtons()
        {
            if (slots == null || _slotActions == null)
            {
                return;
            }

            int count = Mathf.Min(slots.Length, _slotActions.Length);
            for (int i = 0; i < count; i++)
            {
                if (slots[i] != null && slots[i].button != null && _slotActions[i] != null)
                {
                    slots[i].button.onClick.RemoveListener(_slotActions[i]);
                }

                _slotActions[i] = null;
            }
        }

        private void Unsubscribe()
        {
            if (_controller != null)
            {
                _controller.LevelStarted -= HandleLevelStarted;
                _controller.LevelEnded -= HandleLevelEnded;
                _controller.BoostersChanged -= Refresh;
                _controller = null;
            }

            if (_coins != null)
            {
                _coins.Changed -= HandleCoinsChanged;
                _coins = null;
            }

            if (_bannerSubscribed && banner != null)
            {
                banner.CancelClicked -= HandleBannerCancelClicked;
            }

            _bannerSubscribed = false;
        }

        private static bool TryReadPointerDown(out Vector2 screenPos, out bool isTouch, out int pointerId)
        {
            Touchscreen touchscreen = Touchscreen.current;
            if (touchscreen != null)
            {
                TouchControl touch = touchscreen.primaryTouch;
                if (touch.press.wasPressedThisFrame)
                {
                    screenPos = touch.position.ReadValue();
                    isTouch = true;
                    pointerId = touch.touchId.ReadValue();
                    return true;
                }
            }

            Mouse mouse = Mouse.current;
            if (mouse != null && mouse.leftButton.wasPressedThisFrame)
            {
                screenPos = mouse.position.ReadValue();
                isTouch = false;
                pointerId = -1;
                return true;
            }

            Pointer pointer = Pointer.current;
            if (pointer != null && pointer.press.wasPressedThisFrame)
            {
                screenPos = pointer.position.ReadValue();
                isTouch = false;
                pointerId = -1;
                return true;
            }

            screenPos = default;
            isTouch = false;
            pointerId = -1;
            return false;
        }

        private static bool IsPointerOverUI(bool isTouch, int pointerId)
        {
            EventSystem eventSystem = EventSystem.current;
            if (eventSystem == null)
            {
                return false;
            }

            if (isTouch)
            {
                return eventSystem.IsPointerOverGameObject(pointerId) || eventSystem.IsPointerOverGameObject();
            }

            return eventSystem.IsPointerOverGameObject();
        }

        private static bool TryScreenToPlane(Camera cam, Vector2 screenPos, float planeY, out Vector3 worldPoint)
        {
            Ray ray = cam.ScreenPointToRay(screenPos);
            if (Mathf.Abs(ray.direction.y) < RayDirectionEpsilon)
            {
                worldPoint = default;
                return false;
            }

            float t = (planeY - ray.origin.y) / ray.direction.y;
            if (t < 0f)
            {
                worldPoint = default;
                return false;
            }

            worldPoint = ray.origin + (ray.direction * t);
            worldPoint.y = planeY;
            return true;
        }

#if UNITY_EDITOR
        private void OnValidate()
        {
            if (slots == null || slots.Length != BoosterRules.Count)
            {
                Slot[] resized = new Slot[BoosterRules.Count];
                if (slots != null)
                {
                    int copyLen = Mathf.Min(slots.Length, resized.Length);
                    for (int i = 0; i < copyLen; i++)
                    {
                        resized[i] = slots[i];
                    }
                }

                slots = resized;
            }
        }
#endif
    }
}
