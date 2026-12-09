using System;
using System.Collections.Generic;

namespace SnackyGo.Features.Shop
{
    /// <summary>Section "shop" trong save: trạng thái gỡ quảng cáo và danh sách mã gói mua 1 lần đã sở hữu.</summary>
    [Serializable]
    public class ShopSave
    {
        public const string Key = "shop";

        public bool noAds;
        public List<string> purchased = new List<string>();
    }
}
