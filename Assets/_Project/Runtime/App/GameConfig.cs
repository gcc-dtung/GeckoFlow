using UnityEngine;
using SnackyGo.Core.Foundation;
using SnackyGo.Features.Gameplay;
using SnackyGo.Features.Shop;
using SnackyGo.Features.Teams;

namespace SnackyGo.Game
{
    /// <summary>
    /// File cấu hình gốc (Data/Config/GameConfig): mở 1 file là thấy mọi config của game.
    /// GameBootstrap giữ tham chiếu và truyền config con cho từng component qua Init.
    /// Thêm feature có config riêng: thêm 1 field trỏ tới ScriptableObject của feature đó (đặt ở Data/Config).
    /// </summary>
    [CreateAssetMenu(menuName = "SnackyGo/Config/Game Config", fileName = "GameConfig")]
    public class GameConfig : ScriptableObject
    {
        [Header("Âm thanh")]
        public AudioDatabase audio;

        [Header("Gameplay")]
        public LevelDatabase levels;
        public MechanicInfoDatabase mechanicInfos;

        [Header("Economy")]
        [Tooltip("Số coin tặng ban đầu cho người chơi mới")]
        public int startCoins = 100;
        [Tooltip("Số coin thưởng khi thắng màn thường (GDD 7.3)")]
        public int winCoins = 20;
        [Tooltip("Số coin thưởng khi thắng màn khó (GDD 7.3)")]
        public int winCoinsHard = 40;
        [Tooltip("Giá coin để mở thêm 1 ô khay khi khay đầy (TrayFullPopup)")]
        public int traySlotCoinCost = 100;

        [Header("Tim")]
        [Tooltip("Số tim tối đa")]
        [Min(1)] public int maxLives = 5;
        [Tooltip("Hồi 1 tim sau bao nhiêu giây")]
        [Min(1)] public int lifeRefillSeconds = 1800;
        [Tooltip("Giá coin nạp đầy tim (LivesRefillPopup)")]
        [Min(0)] public int livesRefillCoinCost = 300;

        [Header("Shop")]
        public ShopDatabase shop;

        [Header("Đội (giả lập offline)")]
        public TeamsDatabase teams;

        [Header("Quảng cáo / IAP giả lập (chưa có SDK)")]
        [Tooltip("Giây chờ của quảng cáo có thưởng giả lập (luôn thành công)")]
        public float adsSimulatedDuration = 0.5f;
        [Tooltip("Chỉ để test: bật để FakeIAPService giả lập mua thành công; tắt khi tích hợp SDK thật")]
        public bool iapSimulateSuccess = true;
    }
}
