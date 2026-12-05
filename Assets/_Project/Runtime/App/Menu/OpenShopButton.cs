using GeckoGo.Core.Contracts;
using GeckoGo.Core.Foundation;
using UnityEngine;
using UnityEngine.UI;

namespace GeckoGo.Game
{
    /// <summary>Nút ở Home (No Ads, Gói quà) mở tab Shop: phát <see cref="ShopOpenRequestedEvent"/> như nút "+" coin.</summary>
    public class OpenShopButton : MonoBehaviour
    {
        [SerializeField] private Button button;

        private void Awake()
        {
            if (button != null)
            {
                button.onClick.AddListener(OnClick);
            }
        }

        private void OnDestroy()
        {
            if (button != null)
            {
                button.onClick.RemoveListener(OnClick);
            }
        }

        private static void OnClick()
        {
            EventBus<ShopOpenRequestedEvent>.Raise(default);
        }

        private void OnValidate()
        {
            if (button == null)
            {
                button = GetComponent<Button>();
            }
        }
    }
}
