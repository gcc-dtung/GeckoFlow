using System;
using DG.Tweening;
using UnityEngine;

namespace SnackyGo.Game
{
    /// <summary>
    /// Thanh tab dưới của Main Menu (MenuTabBar.prefab): Shop | Rank | Home | Teams | Collection.
    /// - Tab đang chọn rộng <c>selectedWidth</c>, nền tab chọn (<c>selectedBackground</c>) trượt theo; các tab còn lại chia đều phần còn lại.
    /// - Tab và nền neo bottom center (anchor + pivot (0.5, 0)); <c>anchoredPosition.x</c> là tâm tab so với giữa thanh.
    /// - Vạch ngăn chỉ hiện giữa 2 tab đều không được chọn.
    /// Bấm tab -> <see cref="TabClicked"/>; <see cref="MainMenuNavigator"/> quyết định chuyển và gọi <see cref="Layout"/> / <see cref="Animate"/>.
    /// </summary>
    public class MenuTabBar : MonoBehaviour
    {
        [SerializeField] private RectTransform bar;
        [SerializeField] private MenuTabButton[] tabs;
        [SerializeField] private RectTransform selectedBackground;
        [SerializeField] private float selectedWidth = 408f;

        /// <summary>Người chơi bấm tab (chỉ số theo thứ tự tabs).</summary>
        public event Action<int> TabClicked;

        public int Count => tabs != null ? tabs.Length : 0;

        private void Awake()
        {
            if (tabs == null)
            {
                return;
            }

            for (int i = 0; i < tabs.Length; i++)
            {
                int index = i;
                if (tabs[i] != null && tabs[i].Button != null)
                {
                    tabs[i].Button.onClick.AddListener(() => TabClicked?.Invoke(index));
                }
            }
        }

        /// <summary>
        /// Đổi tab chọn từ <paramref name="previous"/> sang <paramref name="selected"/>: icon tab, vạch ngăn (có hiệu ứng <paramref name="duration"/>).
        /// Vị trí / bề rộng tab do <see cref="Layout"/> (ngay) hoặc <see cref="Animate"/> (trong sequence của điều hướng).
        /// </summary>
        public void SetSelected(int selected, int previous, float duration)
        {
            if (tabs == null)
            {
                return;
            }

            for (int i = 0; i < tabs.Length; i++)
            {
                if (tabs[i] == null)
                {
                    continue;
                }

                if (i == selected || i == previous || duration <= 0f)
                {
                    tabs[i].SetSelected(i == selected, duration);
                }

                // Vạch ngăn đổi ngay từ lúc bắt đầu trượt: vạch mới hiện dần, vạch cũ mờ nhanh trước khi nền tab chọn lướt tới
                tabs[i].SetDividerVisible(DividerVisible(i, selected), duration);
            }
        }

        /// <summary>Xếp tab + nền tab chọn ngay về trạng thái tab <paramref name="selected"/>.</summary>
        public void Layout(int selected)
        {
            if (tabs == null || tabs.Length == 0)
            {
                return;
            }

            for (int i = 0; i < tabs.Length; i++)
            {
                if (tabs[i] == null)
                {
                    continue;
                }

                TabSlot(i, selected, out float x, out float w);
                RectTransform rt = tabs[i].Rect;
                rt.anchoredPosition = new Vector2(x, rt.anchoredPosition.y);
                rt.sizeDelta = new Vector2(w, rt.sizeDelta.y);
                tabs[i].SetDividerVisible(DividerVisible(i, selected));
            }

            if (selectedBackground != null)
            {
                TabSlot(selected, selected, out float bx, out float bw);
                selectedBackground.anchoredPosition = new Vector2(bx, selectedBackground.anchoredPosition.y);
                selectedBackground.sizeDelta = new Vector2(bw, selectedBackground.sizeDelta.y);
            }
        }

        /// <summary>Thêm vào <paramref name="seq"/> tween tab + nền tab chọn trượt tới trạng thái tab <paramref name="selected"/>.</summary>
        public void Animate(Sequence seq, int selected, float duration, Ease ease)
        {
            if (tabs == null || tabs.Length == 0 || seq == null)
            {
                return;
            }

            for (int i = 0; i < tabs.Length; i++)
            {
                if (tabs[i] == null)
                {
                    continue;
                }

                TabSlot(i, selected, out float x, out float w);
                seq.Join(tabs[i].Rect.DOAnchorPosX(x, duration).SetEase(ease));
                seq.Join(tabs[i].Rect.DOSizeDelta(new Vector2(w, tabs[i].Rect.sizeDelta.y), duration).SetEase(ease));
            }

            if (selectedBackground != null)
            {
                TabSlot(selected, selected, out float bx, out _);
                seq.Join(selectedBackground.DOAnchorPosX(bx, duration).SetEase(ease));
            }
        }

        /// <summary>
        /// Tính tọa độ X tâm (so với giữa thanh, neo bottom center) và độ rộng của <paramref name="tabIndex"/>
        /// khi <paramref name="selectedIndex"/> đang chọn (hàm thuần cho EditMode test).
        /// </summary>
        public static void ComputeTabSlot(
            int tabIndex,
            int selectedIndex,
            int tabCount,
            float totalWidth,
            float selectedTabWidth,
            out float x,
            out float width)
        {
            if (tabCount <= 0 || totalWidth <= 0f)
            {
                x = 0f;
                width = 0f;
                return;
            }

            int clampedTab = Mathf.Clamp(tabIndex, 0, tabCount - 1);
            int clampedSelected = Mathf.Clamp(selectedIndex, 0, tabCount - 1);
            float sel = Mathf.Clamp(selectedTabWidth, 0f, totalWidth);
            float other = tabCount > 1 ? (totalWidth - sel) / (tabCount - 1) : totalWidth;

            float left = 0f;
            for (int i = 0; i < clampedTab; i++)
            {
                left += i == clampedSelected ? sel : other;
            }

            width = clampedTab == clampedSelected ? sel : other;
            x = left + (width * 0.5f) - (totalWidth * 0.5f);
        }

        /// <summary>Vạch ở mép phải tab <paramref name="tab"/>: chỉ hiện khi tab đó và tab bên phải đều không được chọn.</summary>
        private bool DividerVisible(int tab, int selected)
        {
            return tabs != null && tab < tabs.Length - 1 && tab != selected && tab + 1 != selected;
        }

        private void TabSlot(int tab, int selected, out float x, out float width)
        {
            float total = TotalWidth();
            ComputeTabSlot(tab, selected, tabs.Length, total, selectedWidth, out x, out width);
        }

        private float TotalWidth()
        {
            RectTransform rt = bar != null ? bar : (RectTransform)transform;
            float w = rt != null ? rt.rect.width : 0f;
            return w > 1f ? w : 1080f;
        }

#if UNITY_EDITOR
        /// <summary>Editor (<see cref="MainMenuNavigator.LayoutInEditor"/>): xếp tab về trạng thái tab <paramref name="selected"/>, kèm icon tab.</summary>
        public void EditorLayout(int selected)
        {
            if (tabs == null)
            {
                return;
            }

            for (int i = 0; i < tabs.Length; i++)
            {
                if (tabs[i] != null)
                {
                    tabs[i].SetSelected(i == selected, 0f);
                }
            }

            Layout(selected);
        }
#endif
    }
}
