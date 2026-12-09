using System.Globalization;
using DG.Tweening;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace SnackyGo.Features.Shop
{
    /// <summary>
    /// Thẻ hiển thị một gói trong Shop: icon, tên, mô tả phần thưởng, nút giá, nhãn "Lời nhất" khi <c>bestValue</c>,
    /// tự ẩn khi gói mua 1 lần đã được sở hữu.
    /// </summary>
    public class ShopCardView : MonoBehaviour
    {
        private const string BestValueCopy = "Lời nhất";
        private const float PurchasePunchDuration = 0.35f;
        private const int PurchasePunchVibrato = 8;
        private const float PurchasePunchElasticity = 0.7f;
        private static readonly Vector3 PurchasePunchScale = new Vector3(0.08f, 0.08f, 0f);
        private static readonly CultureInfo ViCulture = new CultureInfo("vi-VN");

        [SerializeField] private Image iconImage;
        [SerializeField] private TMP_Text titleText;
        [SerializeField] private TMP_Text descriptionText;
        [SerializeField] private Button buyButton;
        [SerializeField] private TMP_Text priceText;
        [SerializeField] private GameObject bestValueBadge;
        [SerializeField] private TMP_Text bestValueText;

        private ShopProduct _product;
        private ShopService _shop;
        private Tween _purchasePunchTween;
        private Vector3 _baseScale = Vector3.one;
        private bool _baseScaleCaptured;
        private bool _buttonBound;

        public ShopProduct Product => _product;

        /// <summary>Gắn dữ liệu gói và service cho thẻ; tự làm mới hiển thị ngay.</summary>
        public void Bind(ShopProduct product, ShopService shop)
        {
            _product = product;
            _shop = shop;
            BindButton();
            Refresh();
        }

        private void Awake()
        {
            CaptureBaseScale();
            BindButton();
        }

        private void OnDisable()
        {
            KillPurchasePunchTween(resetScale: true);
        }

        private void OnDestroy()
        {
            KillPurchasePunchTween(resetScale: false);
            UnbindButton();
        }

        /// <summary>Cập nhật nội dung và ẩn thẻ nếu là gói mua 1 lần đã sở hữu.</summary>
        public void Refresh()
        {
            if (_product == null)
            {
                gameObject.SetActive(false);
                return;
            }

            bool owned = _product.IsOneTime
                && _shop != null
                && (_shop.IsOwned(_product.id) || (_product.kind == ShopProductKind.NoAds && _shop.NoAds));

            gameObject.SetActive(!owned);
            if (owned)
            {
                return;
            }

            if (iconImage != null && _product.icon != null)
            {
                iconImage.sprite = _product.icon;
            }

            if (titleText != null)
            {
                titleText.SetText(_product.title ?? string.Empty);
            }

            if (descriptionText != null)
            {
                descriptionText.SetText(FormatDescription(_product));
            }

            if (priceText != null)
            {
                priceText.SetText(_product.priceText ?? string.Empty);
            }

            if (bestValueBadge != null)
            {
                bestValueBadge.SetActive(_product.bestValue);
            }

            if (bestValueText != null && _product.bestValue)
            {
                bestValueText.SetText(BestValueCopy);
            }
        }

        private void OnBuyClicked()
        {
            if (_product == null || _shop == null)
            {
                return;
            }

            _shop.Buy(_product, OnBuyCompleted);
        }

        private void OnBuyCompleted(bool success)
        {
            if (!success || this == null || !isActiveAndEnabled || !gameObject.activeInHierarchy)
            {
                return;
            }

            // Gói 1 lần đã sở hữu sẽ tự ẩn ngay khi làm mới, bỏ qua hiệu ứng nảy.
            if (_product != null && _product.IsOneTime && _shop != null
                && (_shop.IsOwned(_product.id) || (_product.kind == ShopProductKind.NoAds && _shop.NoAds)))
            {
                return;
            }

            PlayPurchasePunch();
        }

        private void PlayPurchasePunch()
        {
            if (!Application.isPlaying)
            {
                return;
            }

            CaptureBaseScale();
            KillPurchasePunchTween(resetScale: true);

            Tween tween = null;
            tween = transform
                .DOPunchScale(PurchasePunchScale, PurchasePunchDuration, PurchasePunchVibrato, PurchasePunchElasticity)
                .SetUpdate(true)
                .SetLink(gameObject)
                .OnKill(() =>
                {
                    if (_purchasePunchTween == tween)
                    {
                        if (transform != null && _baseScaleCaptured)
                        {
                            transform.localScale = _baseScale;
                        }

                        _purchasePunchTween = null;
                    }
                });
            _purchasePunchTween = tween;
        }

        private void CaptureBaseScale()
        {
            if (_baseScaleCaptured)
            {
                return;
            }

            _baseScale = transform.localScale;
            _baseScaleCaptured = true;
        }

        private void KillPurchasePunchTween(bool resetScale)
        {
            Tween tween = _purchasePunchTween;
            _purchasePunchTween = null;
            tween?.Kill();
            if (resetScale && _baseScaleCaptured)
            {
                transform.localScale = _baseScale;
            }
        }

        private void BindButton()
        {
            if (_buttonBound || buyButton == null)
            {
                return;
            }

            buyButton.onClick.AddListener(OnBuyClicked);
            _buttonBound = true;
        }

        private void UnbindButton()
        {
            if (!_buttonBound || buyButton == null)
            {
                return;
            }

            buyButton.onClick.RemoveListener(OnBuyClicked);
            _buttonBound = false;
        }

        private static string FormatDescription(ShopProduct product)
        {
            string formattedCoins = product.coins > 0 ? product.coins.ToString("N0", ViCulture) : string.Empty;
            switch (product.kind)
            {
                case ShopProductKind.Coins:
                    return $"+{formattedCoins} coin";
                case ShopProductKind.NoAds:
                    return "Tắt quảng cáo xen kẽ";
                case ShopProductKind.Starter:
                    return product.coins > 0
                        ? $"+{formattedCoins} coin + Gỡ quảng cáo"
                        : "Gỡ quảng cáo xen kẽ";
                default:
                    return string.Empty;
            }
        }
    }
}
