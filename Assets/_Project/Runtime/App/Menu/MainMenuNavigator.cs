using System;
using DG.Tweening;
using SnackyGo.Core.Contracts;
using SnackyGo.Shared;
using UnityEngine;
using UnityEngine.Events;

namespace SnackyGo.Game
{
    /// <summary>
    /// Điều hướng Main Menu (MainMenu.prefab): thanh tab dưới (<see cref="MenuTabBar"/>) và vuốt ngang trên panel (<see cref="MenuSwipe"/>).
    /// Mỗi tab là một prefab có script gốc kế thừa <see cref="MenuPanel"/>; navigator xếp / trượt panel,
    /// báo tab đang chọn (<see cref="MenuPanel.SetSelected"/>) và đồng bộ thanh tab.
    /// - Panel xếp ngang theo thứ tự tab, đổi tab thì trượt ngang; xong thì tắt các panel khuất màn hình.
    /// - Vuốt: panel chạy theo ngón tay (không kéo ra ngoài tab đầu / cuối), thả tay thì sang tab kề nếu kéo quá
    ///   <c>swipeThreshold</c> bề rộng hoặc vuốt nhanh hơn <c>swipeVelocity</c>, không thì trượt về.
    /// - <see cref="LayoutInEditor"/>: xếp sẵn trong Editor để scene / prefab đúng vị trí khi chưa chạy.
    /// </summary>
    public class MainMenuNavigator : MonoBehaviour
    {
        // Thứ tự 5 tab (theme Halloween PawShika): Shop | Rank | Home | Teams | Collection
        /// <summary>Thứ tự tab Shop trong thanh tab (CoinHUD, ScreenFlow mở Shop bằng số này).</summary>
        public const int ShopTab = 0;
        public const int RankTab = 1;
        public const int HomeTab = 2;
        public const int TeamsTab = 3;
        public const int CollectionTab = 4;

        [SerializeField] private RectTransform panelRoot;
        [SerializeField] private MenuPanel[] menuPanels;   // cùng thứ tự với tab
        [SerializeField] private MenuTabBar menuTabBar;
        [SerializeField] private int startIndex = HomeTab;

        [Header("Chuyển động")]
        [SerializeField] private float duration = 0.3f;
        [SerializeField] private Ease ease = Ease.OutCubic;

        [Header("Vuốt")]
        [Tooltip("Kéo quá tỉ lệ này của bề rộng panel thì sang tab kề")]
        [SerializeField, Range(0.05f, 0.5f)] private float swipeThreshold = 0.2f;
        [Tooltip("Vuốt nhanh hơn (đơn vị canvas / giây) thì sang tab kề dù kéo ngắn")]
        [SerializeField] private float swipeVelocity = 900f;
        [Tooltip("Thời gian trượt ngắn nhất sau khi thả tay (tỉ lệ duration)")]
        [SerializeField, Range(0.1f, 1f)] private float minReleaseRatio = 0.45f;

        [Header("Events")]
        public UnityEvent<int> onTabChanged = new UnityEvent<int>();

        /// <summary>Phát cùng <see cref="onTabChanged"/> mỗi khi tab đang chọn thay đổi (tham số: chỉ số tab mới).</summary>
        public event Action<int> TabChanged;

        private int _current = -1;
        private Sequence _anim;
        private bool _swiping;
        private float _swipeBase; // vị trí panel đang chọn lúc bắt đầu vuốt (khác 0 nếu đang trượt dở)

        public int Current => _current;
        public int CurrentTab => _current;
        public int TabCount => menuPanels != null ? menuPanels.Length : 0;

        /// <summary>GameBootstrap gọi trước Awake / OnEnable / Start để nối các panel cần dependency trong <c>menuPanels</c>.</summary>
        public void Init(ScreenFlow screens, Func<int> currentLevelNumber, ICoinWallet coins)
        {
            if (menuPanels == null)
            {
                return;
            }

            for (int i = 0; i < menuPanels.Length; i++)
            {
                if (menuPanels[i] is HomePanel home)
                {
                    home.Init(screens, currentLevelNumber, coins);
                }
            }
        }

        /// <summary>Làm mới hiển thị của tab Home (vd số màn sau khi thắng hoặc chỉnh cheat).</summary>
        public void RefreshHome()
        {
            if (menuPanels == null)
            {
                return;
            }

            for (int i = 0; i < menuPanels.Length; i++)
            {
                if (menuPanels[i] is HomePanel home)
                {
                    home.Refresh();
                }
            }
        }

        private void Awake()
        {
            if (menuTabBar != null)
            {
                menuTabBar.TabClicked += OnTabClicked;
            }
        }

        private void OnDestroy()
        {
            KillAnim();
            if (menuTabBar != null)
            {
                menuTabBar.TabClicked -= OnTabClicked;
            }
        }

        private void OnTabClicked(int index) => Select(index);

        private void Start()
        {
            if (_current < 0)
            {
                Select(startIndex, false);
            }
        }

        private void OnDisable()
        {
            _swiping = false;
            // Hủy giữa chừng: nhảy tới trạng thái của tab đang chọn
            KillAnim();
            if (_current >= 0)
            {
                LayoutInstant(_current);
            }
        }

        /// <summary>Chuyển sang tab <paramref name="index"/> (API gốc PawShika).</summary>
        public void Select(int index, bool animate = true)
        {
            int clamped = ClampTabIndex(index, TabCount);
            if (clamped < 0)
            {
                return;
            }

            if (clamped == _current && _anim == null && !_swiping && IsSettled(clamped))
            {
                return;
            }

            _swiping = false;
            Go(clamped, animate && _current >= 0 && isActiveAndEnabled ? duration : 0f);
        }

        /// <summary>Chuyển sang tab <paramref name="index"/> (tương đương <see cref="Select"/>).</summary>
        public void ShowTab(int index, bool animate = true) => Select(index, animate);

        /// <summary>Chuyển ngay về tab mặc định (Home).</summary>
        public void ShowHome() => Select(startIndex, false);

        // ---------- Vuốt (MenuSwipe gọi) ----------

        /// <summary>Bắt đầu vuốt: dừng hiệu ứng đang chạy tại chỗ, bật panel 2 bên.</summary>
        public bool BeginSwipe()
        {
            if (_current < 0 || TabCount == 0)
            {
                return false;
            }

            KillAnim();
            _swiping = true;
            RectTransform currentRect = PanelRect(_current);
            _swipeBase = currentRect != null ? currentRect.anchoredPosition.x : 0f;
            SetPanelsActive(_current - 1, _current + 1);
            return true;
        }

        /// <summary>Ngón tay đã kéo <paramref name="deltaX"/> (đơn vị canvas) từ lúc bắt đầu vuốt.</summary>
        public void Swipe(float deltaX)
        {
            if (!_swiping)
            {
                return;
            }

            float width = PanelWidth();
            float offset = ClampSwipeOffset(_swipeBase + deltaX, _current, TabCount, width);
            SetPanelOffset(offset);
        }

        /// <summary>Thả tay với vận tốc <paramref name="velocityX"/> (đơn vị canvas / giây, dương = sang phải).</summary>
        public void EndSwipe(float velocityX)
        {
            if (!_swiping)
            {
                return;
            }

            _swiping = false;

            float width = PanelWidth();
            RectTransform currentRect = PanelRect(_current);
            float offset = currentRect != null ? currentRect.anchoredPosition.x : 0f;
            int target = ResolveSwipeTarget(_current, TabCount, offset, velocityX, width, swipeThreshold, swipeVelocity);
            float releaseDuration = ComputeReleaseDuration(duration, offset, _current, target, width, minReleaseRatio);
            Go(target, releaseDuration);
        }

        // ---------- Hàm tính toán thuần (có EditMode test) ----------

        /// <summary>Kẹp chỉ số tab vào <c>0..tabCount-1</c>; trả về <c>-1</c> nếu không có tab nào.</summary>
        public static int ClampTabIndex(int index, int tabCount)
        {
            if (tabCount <= 0)
            {
                return -1;
            }

            return Mathf.Clamp(index, 0, tabCount - 1);
        }

        /// <summary>Tọa độ X đích của <paramref name="panelIndex"/> khi <paramref name="selectedIndex"/> đang ở giữa màn.</summary>
        public static float ComputePanelX(int panelIndex, int selectedIndex, float panelWidth)
        {
            return (panelIndex - selectedIndex) * panelWidth;
        }

        /// <summary>Chặn kéo vượt ra ngoài tab đầu / cuối và giới hạn tối đa 1 bề rộng panel mỗi lượt vuốt.</summary>
        public static float ClampSwipeOffset(float offset, int currentIndex, int tabCount, float panelWidth)
        {
            if (tabCount <= 1)
            {
                return 0f;
            }

            // Không còn tab phía đó: không cho kéo ra ngoài (kéo dương = lộ tab bên trái)
            if (currentIndex <= 0)
            {
                offset = Mathf.Min(offset, 0f);
            }

            if (currentIndex >= tabCount - 1)
            {
                offset = Mathf.Max(offset, 0f);
            }

            // Tối đa 1 tab mỗi lần vuốt: chỉ 2 panel kề bên được bật
            float maxOffset = Mathf.Max(0f, panelWidth);
            return Mathf.Clamp(offset, -maxOffset, maxOffset);
        }

        /// <summary>Xác định tab đích khi thả tay dựa trên độ lệch và vận tốc vuốt.</summary>
        public static int ResolveSwipeTarget(
            int currentIndex,
            int tabCount,
            float offset,
            float velocityX,
            float panelWidth,
            float threshold,
            float velocityThreshold)
        {
            if (tabCount <= 0)
            {
                return -1;
            }

            int target = currentIndex;
            float distanceThreshold = Mathf.Max(0f, panelWidth) * Mathf.Clamp01(threshold);

            // Kéo sang trái (offset âm) = xem tab bên phải
            if (offset < -distanceThreshold || velocityX < -velocityThreshold)
            {
                target = currentIndex + 1;
            }
            else if (offset > distanceThreshold || velocityX > velocityThreshold)
            {
                target = currentIndex - 1;
            }

            return ClampTabIndex(target, tabCount);
        }

        /// <summary>Tính thời gian trượt nốt quãng đường còn lại sau khi thả tay.</summary>
        public static float ComputeReleaseDuration(
            float baseDuration,
            float offset,
            int currentIndex,
            int targetIndex,
            float panelWidth,
            float minRatio)
        {
            if (baseDuration <= 0f)
            {
                return 0f;
            }

            float safeWidth = Mathf.Max(1f, panelWidth);
            float remaining = Mathf.Abs(offset + ((targetIndex - currentIndex) * safeWidth));
            float ratio = Mathf.Clamp(remaining / safeWidth, Mathf.Clamp01(minRatio), 1f);
            return baseDuration * ratio;
        }

        // ---------- Chuyển tab ----------

        private void Go(int index, float d)
        {
            int previous = _current;
            _current = index;
            KillAnim();

            if (menuTabBar != null)
            {
                menuTabBar.SetSelected(index, previous, d);
            }

            if (d <= 0f)
            {
                LayoutInstant(index);
            }
            else
            {
                SetPanelsActive(VisibleFrom(index), VisibleTo(index)); // các panel đang hiện / sẽ lướt qua
                Sequence seq = DOTween.Sequence().SetUpdate(true).SetLink(gameObject);
                float width = PanelWidth();
                for (int i = 0; i < TabCount; i++)
                {
                    RectTransform rt = PanelRect(i);
                    if (rt != null)
                    {
                        seq.Join(rt.DOAnchorPosX(ComputePanelX(i, index, width), d).SetEase(ease));
                    }
                }

                if (menuTabBar != null)
                {
                    menuTabBar.Animate(seq, index, d, ease);
                }

                seq.OnComplete(() => SetPanelsActive(index, index));
                seq.OnKill(() =>
                {
                    if (_anim == seq)
                    {
                        _anim = null;
                    }
                });
                _anim = seq;
            }

            for (int i = 0; i < TabCount; i++)
            {
                if (menuPanels[i] != null)
                {
                    menuPanels[i].SetSelected(i == index);
                }
            }

            if (previous != index)
            {
                onTabChanged?.Invoke(index);
                TabChanged?.Invoke(index);
            }
        }

        /// <summary>Xếp tab / panel về trạng thái tab mặc định ngay trong Editor (không tắt panel nào).</summary>
        [ContextMenu("Layout In Editor")]
        public void LayoutInEditor()
        {
            int index = ClampTabIndex(startIndex, TabCount);
            if (index < 0)
            {
                return;
            }

#if UNITY_EDITOR
            if (menuTabBar != null)
            {
                menuTabBar.EditorLayout(index);
            }
#endif
            SetPanelOffset(0f, index);
        }

        private void LayoutInstant(int index)
        {
            SetPanelOffset(0f, index);
            if (menuTabBar != null)
            {
                menuTabBar.Layout(index);
            }

            SetPanelsActive(index, index);
        }

        /// <summary>Đặt panel <paramref name="selected"/> lệch <paramref name="offset"/> khỏi giữa, các panel khác xếp liền kề.</summary>
        private void SetPanelOffset(float offset, int selected = -1)
        {
            if (selected < 0)
            {
                selected = _current;
            }

            float width = PanelWidth();
            for (int i = 0; i < TabCount; i++)
            {
                RectTransform rt = PanelRect(i);
                if (rt == null)
                {
                    continue;
                }

                Vector2 p = rt.anchoredPosition;
                p.x = ComputePanelX(i, selected, width) + offset;
                rt.anchoredPosition = p;
            }
        }

        private bool IsSettled(int index)
        {
            RectTransform rt = index < TabCount ? PanelRect(index) : null;
            return rt == null || Mathf.Approximately(rt.anchoredPosition.x, 0f);
        }

        private RectTransform PanelRect(int i)
        {
            return menuPanels != null && i >= 0 && i < menuPanels.Length && menuPanels[i] != null
                ? menuPanels[i].Rect
                : null;
        }

        private float PanelWidth()
        {
            RectTransform root = panelRoot != null ? panelRoot : (RectTransform)transform;
            float w = root != null ? root.rect.width : 0f;
            return w > 1f ? w : 1080f;
        }

        // Panel đang lọt vào màn hình (kể cả đang trượt dở / đang kéo) và panel đích: giữ bật trong lúc trượt
        private int VisibleFrom(int target)
        {
            int from = target;
            for (int i = 0; i < TabCount; i++)
            {
                RectTransform rt = PanelRect(i);
                if (rt != null && rt.gameObject.activeSelf && IsOnScreen(rt))
                {
                    from = Mathf.Min(from, i);
                }
            }

            return from;
        }

        private int VisibleTo(int target)
        {
            int to = target;
            for (int i = 0; i < TabCount; i++)
            {
                RectTransform rt = PanelRect(i);
                if (rt != null && rt.gameObject.activeSelf && IsOnScreen(rt))
                {
                    to = Mathf.Max(to, i);
                }
            }

            return to;
        }

        private bool IsOnScreen(RectTransform rt) => Mathf.Abs(rt.anchoredPosition.x) < PanelWidth() - 0.5f;

        private void SetPanelsActive(int from, int to)
        {
            for (int i = 0; i < TabCount; i++)
            {
                RectTransform rt = PanelRect(i);
                if (rt != null)
                {
                    rt.gameObject.SetActive(i >= from && i <= to);
                }
            }
        }

        private void KillAnim()
        {
            _anim?.Kill();
            _anim = null;
        }

#if UNITY_EDITOR
        private void OnValidate()
        {
            if (menuTabBar == null)
            {
                menuTabBar = GetComponentInChildren<MenuTabBar>(true);
            }
        }
#endif
    }
}
