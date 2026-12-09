using System;
using System.Collections.Generic;
using UnityEngine;

namespace SnackyGo.Features.Shop
{
    /// <summary>Loại gói sản phẩm trong Shop.</summary>
    public enum ShopProductKind
    {
        Coins,
        NoAds,
        Starter
    }

    /// <summary>Thông tin một gói sản phẩm trong Shop.</summary>
    [Serializable]
    public class ShopProduct
    {
        public string id;
        public string title;
        public string priceText;
        public ShopProductKind kind;
        public int coins;
        public Sprite icon;
        public bool bestValue;

        /// <summary>Đúng nếu gói chỉ được mua một lần (Gỡ quảng cáo hoặc Gói khởi đầu).</summary>
        public bool IsOneTime => kind == ShopProductKind.NoAds || kind == ShopProductKind.Starter;

        /// <summary>Đúng nếu gói kích hoạt cờ gỡ quảng cáo xen kẽ.</summary>
        public bool GrantsNoAds => kind == ShopProductKind.NoAds || kind == ShopProductKind.Starter;
    }

    /// <summary>
    /// Danh sách gói bán trong Shop (<c>Data/Config/ShopDatabase.asset</c>).
    /// Thứ tự trong <see cref="products"/> là thứ tự hiển thị thẻ Shop.
    /// </summary>
    [CreateAssetMenu(menuName = "SnackyGo/Config/Shop Database", fileName = "ShopDatabase")]
    public class ShopDatabase : ScriptableObject
    {
        public List<ShopProduct> products = new List<ShopProduct>();

        /// <summary>Tìm gói theo <paramref name="productId"/>; trả về <c>null</c> nếu không có.</summary>
        public ShopProduct Get(string productId)
        {
            if (products == null || string.IsNullOrEmpty(productId))
            {
                return null;
            }

            for (int i = 0; i < products.Count; i++)
            {
                if (products[i] != null && products[i].id == productId)
                {
                    return products[i];
                }
            }

            return null;
        }

        private void Reset()
        {
            FillDefaults();
        }

        /// <summary>Điền sẵn 5 gói Shop mặc định theo thiết kế.</summary>
        [ContextMenu("Điền gói mặc định")]
        public void FillDefaults()
        {
            products = new List<ShopProduct>
            {
                new ShopProduct
                {
                    id = "coins_s",
                    title = "Gói Coin Nhỏ",
                    priceText = "22.000đ",
                    kind = ShopProductKind.Coins,
                    coins = 500,
                    bestValue = false
                },
                new ShopProduct
                {
                    id = "coins_m",
                    title = "Gói Coin Vừa",
                    priceText = "49.000đ",
                    kind = ShopProductKind.Coins,
                    coins = 1200,
                    bestValue = true
                },
                new ShopProduct
                {
                    id = "coins_l",
                    title = "Gói Coin Lớn",
                    priceText = "99.000đ",
                    kind = ShopProductKind.Coins,
                    coins = 3000,
                    bestValue = false
                },
                new ShopProduct
                {
                    id = "no_ads",
                    title = "Gỡ quảng cáo",
                    priceText = "49.000đ",
                    kind = ShopProductKind.NoAds,
                    coins = 0,
                    bestValue = false
                },
                new ShopProduct
                {
                    id = "starter",
                    title = "Gói khởi đầu",
                    priceText = "59.000đ",
                    kind = ShopProductKind.Starter,
                    coins = 1000,
                    bestValue = false
                }
            };
        }
    }
}
