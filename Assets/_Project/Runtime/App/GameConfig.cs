using UnityEngine;
using GeckoGo.Core.Foundation;

namespace GeckoGo.Game
{
    /// <summary>
    /// File cấu hình gốc (Data/Config/GameConfig): mở 1 file là thấy mọi config của game.
    /// GameBootstrap giữ tham chiếu và truyền config con cho từng component qua Init.
    /// Thêm feature có config riêng: thêm 1 field trỏ tới ScriptableObject của feature đó (đặt ở Data/Config).
    /// </summary>
    [CreateAssetMenu(menuName = "GeckoGo/Config/Game Config", fileName = "GameConfig")]
    public class GameConfig : ScriptableObject
    {
        [Header("Âm thanh")]
        public AudioDatabase audio;

        [Header("Quảng cáo / IAP giả lập (chưa có SDK)")]
        [Tooltip("Giây chờ của quảng cáo có thưởng giả lập (luôn thành công)")]
        public float adsSimulatedDuration = 0.5f;
    }
}
