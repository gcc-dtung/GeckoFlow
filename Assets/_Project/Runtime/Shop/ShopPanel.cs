using System.Collections.Generic;
using SnackyGo.Shared;
using UnityEngine;

namespace SnackyGo.Features.Shop
{
    /// <summary>
    /// Tab Shop của Main Menu (ShopPanel.prefab): sinh danh sách thẻ gói từ <see cref="ShopDatabase"/>
    /// và cập nhật lại khi trạng thái sở hữu trong <see cref="ShopService"/> thay đổi hoặc khi mở tab.
    /// </summary>
    public class ShopPanel : MenuPanel
    {
        [Header("View con")]
        [Tooltip("Khu Bundles: thẻ Starter / No Ads")]
        [SerializeField] private RectTransform content;
        [Tooltip("Thẻ gói xu (lưới Coins)")]
        [SerializeField] private ShopCardView cardTemplate;
        [Tooltip("Lưới Coins; trống thì gói xu cũng vào content")]
        [SerializeField] private RectTransform coinContent;
        [Tooltip("Thẻ lớn gói Starter; trống thì dùng cardTemplate")]
        [SerializeField] private ShopCardView starterTemplate;
        [Tooltip("Thẻ gói No Ads; trống thì dùng cardTemplate")]
        [SerializeField] private ShopCardView noAdsTemplate;

        private readonly List<ShopCardView> _cards = new List<ShopCardView>();
        private ShopService _shop;
        private ShopDatabase _database;
        private bool _cardsBuilt;

        /// <summary>GameBootstrap gọi trước Awake / OnEnable / Start để gắn service, dữ liệu gói và sinh thẻ.</summary>
        public void Init(ShopService shop, ShopDatabase database)
        {
            if (_shop != null)
            {
                _shop.StateChanged -= RefreshCards;
            }

            _shop = shop;
            _database = database;

            if (_shop != null)
            {
                _shop.StateChanged += RefreshCards;
            }

            if (!_cardsBuilt)
            {
                BuildCards();
            }
            else
            {
                RefreshCards();
            }
        }

        /// <summary>Làm mới hiển thị của toàn bộ thẻ gói trong Shop.</summary>
        public void RefreshCards()
        {
            for (int i = 0; i < _cards.Count; i++)
            {
                if (_cards[i] != null)
                {
                    _cards[i].Refresh();
                }
            }
        }

        protected override void OnShown()
        {
            RefreshCards();
        }

        private void OnDestroy()
        {
            if (_shop != null)
            {
                _shop.StateChanged -= RefreshCards;
                _shop = null;
            }
        }

        private void BuildCards()
        {
            if (content == null || cardTemplate == null)
            {
                Debug.LogError("[ShopPanel] Thiếu tham chiếu content hoặc cardTemplate trong prefab", this);
                return;
            }

            cardTemplate.gameObject.SetActive(false);
            if (starterTemplate != null) starterTemplate.gameObject.SetActive(false);
            if (noAdsTemplate != null) noAdsTemplate.gameObject.SetActive(false);

            if (_database == null || _database.products == null)
            {
                Debug.LogWarning("[ShopPanel] Thiếu ShopDatabase trong GameConfig (config.shop)", this);
                return;
            }

            _cardsBuilt = true;
            for (int i = 0; i < _database.products.Count; i++)
            {
                ShopProduct product = _database.products[i];
                if (product == null)
                {
                    continue;
                }

                ShopCardView template = TemplateFor(product.kind);
                RectTransform parent = product.kind == ShopProductKind.Coins && coinContent != null ? coinContent : content;
                ShopCardView card = Instantiate(template, parent);
                card.gameObject.SetActive(true);
                card.Bind(product, _shop);
                _cards.Add(card);
            }
        }

        private ShopCardView TemplateFor(ShopProductKind kind)
        {
            if (kind == ShopProductKind.Starter && starterTemplate != null) return starterTemplate;
            if (kind == ShopProductKind.NoAds && noAdsTemplate != null) return noAdsTemplate;
            return cardTemplate;
        }

#if UNITY_EDITOR
        protected override void OnValidate()
        {
            base.OnValidate();
            if (cardTemplate == null)
            {
                cardTemplate = GetComponentInChildren<ShopCardView>(true);
            }

            if (content == null && cardTemplate != null && cardTemplate.transform.parent is RectTransform parentRect && parentRect != transform)
            {
                content = parentRect;
            }
        }
#endif
    }
}
