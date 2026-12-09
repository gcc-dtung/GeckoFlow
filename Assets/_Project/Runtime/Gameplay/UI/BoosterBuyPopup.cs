using System;
using SnackyGo.Core.Contracts;
using SnackyGo.Core.Foundation;
using SnackyGo.Shared;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace SnackyGo.Features.Gameplay
{
    /// <summary>
    /// Popup mua +1 lượt booster khi người chơi bấm nút booster lúc số lượt bằng 0:
    /// nhận lượt qua xem quảng cáo (<see cref="IAdsService"/>, placement <c>"booster"</c>)
    /// hoặc trả coin theo <see cref="BoosterRules.CoinPrice"/> (<see cref="ICoinWallet.TrySpend"/>).
    /// </summary>
    public class BoosterBuyPopup : PopupView
    {
        public const string AdsPlacement = "booster";
        private const string NotEnoughCoinMessage = "Không đủ coin";

        [SerializeField] private Button adsButton;
        [SerializeField] private Button coinButton;
        [SerializeField] private Button closeButton;
        [SerializeField] private TMP_Text titleText;
        [SerializeField] private TMP_Text messageText;
        [SerializeField] private TMP_Text coinCostText;
        [SerializeField] private TMP_Text balanceText;
        [SerializeField] private Image icon;
        [SerializeField] private ToastView toast;

        private ICoinWallet _coins;
        private IAdsService _ads;
        private ISaveService _save;
        private BoosterType _type;
        private Sprite _iconSprite;
        private Action _onBought;
        private bool _coinsSubscribed;

        /// <summary>GameBootstrap gọi trước Awake / OnEnable / Start.</summary>
        public void Init(ICoinWallet coins, IAdsService ads, ISaveService save)
        {
            UnsubscribeCoins();
            _coins = coins;
            _ads = ads;
            _save = save;
            if (IsOpen)
            {
                SubscribeCoins();
                Refresh();
            }
        }

        protected override void Awake()
        {
            base.Awake();
            if (adsButton != null)
            {
                adsButton.onClick.AddListener(OnAds);
            }

            if (coinButton != null)
            {
                coinButton.onClick.AddListener(OnCoin);
            }

            if (closeButton != null)
            {
                closeButton.onClick.AddListener(OnClose);
            }
        }

        private void OnDestroy()
        {
            UnsubscribeCoins();

            if (adsButton != null)
            {
                adsButton.onClick.RemoveListener(OnAds);
            }

            if (coinButton != null)
            {
                coinButton.onClick.RemoveListener(OnCoin);
            }

            if (closeButton != null)
            {
                closeButton.onClick.RemoveListener(OnClose);
            }
        }

        /// <summary>Mở popup mua +1 lượt cho booster <paramref name="type"/> và gọi <paramref name="onBought"/> sau khi nhận lượt thành công.</summary>
        public void Show(BoosterType type, Sprite iconSprite, Action onBought)
        {
            _type = type;
            _iconSprite = iconSprite;
            _onBought = onBought;
            Open();
        }

        protected override void OnOpened()
        {
            if (titleText != null)
            {
                titleText.SetText(TitleFor(_type));
            }

            if (messageText != null)
            {
                messageText.SetText(MessageFor(_type));
            }

            if (icon != null)
            {
                icon.sprite = _iconSprite;
                icon.enabled = _iconSprite != null;
            }

            int price = BoosterRules.CoinPrice(_type);
            if (coinCostText != null)
            {
                coinCostText.SetText("{0}", price);
            }

            SubscribeCoins();
            Refresh();
        }

        protected override void OnClosed()
        {
            UnsubscribeCoins();
            _onBought = null;
            _iconSprite = null;
        }

        private void Refresh()
        {
            int balance = _coins != null ? _coins.Coins : 0;
            if (balanceText != null)
            {
                balanceText.SetText("{0}", balance);
            }

            SetButtons(true);
        }

        private void HandleCoinsChanged(int newCoins)
        {
            if (balanceText != null)
            {
                balanceText.SetText("{0}", newCoins);
            }
        }

        private void OnAds()
        {
            if (!IsOpen || _ads == null || _ads.IsShowing)
            {
                return;
            }

            SetButtons(false);
            _ads.Show(AdsPlacement, ok =>
            {
                if (this == null || !isActiveAndEnabled || !IsOpen)
                {
                    return;
                }

                if (ok)
                {
                    GrantAndClose();
                }
                else
                {
                    Refresh();
                }
            });
        }

        private void OnCoin()
        {
            if (!IsOpen)
            {
                return;
            }

            int price = BoosterRules.CoinPrice(_type);
            if (_coins == null || !_coins.TrySpend(price))
            {
                ShowToast(NotEnoughCoinMessage);
                AudioManager.Play(SoundId.MoveBlocked);
                AudioManager.Vibrate(HapticType.Warning);
                Refresh();
                return;
            }

            GrantAndClose();
        }

        private void OnClose()
        {
            if (!IsOpen)
            {
                return;
            }

            _onBought = null;
            Close();
        }

        private void GrantAndClose()
        {
            if (_save != null)
            {
                _save.Get<BoosterSave>(BoosterSave.Key).AddCount(_type, 1);
                _save.MarkDirty();
            }

            Action onBought = _onBought;
            _onBought = null;
            Close();
            onBought?.Invoke();
        }

        private void SetButtons(bool interactable)
        {
            if (adsButton != null)
            {
                adsButton.interactable = interactable && _ads != null;
            }

            // Nút coin luôn bấm được (trừ lúc khóa khi đang xem quảng cáo) để hiện toast khi không đủ coin.
            if (coinButton != null)
            {
                coinButton.interactable = interactable;
            }

            if (closeButton != null)
            {
                closeButton.interactable = interactable;
            }
        }

        private void ShowToast(string message)
        {
            if (toast != null && !string.IsNullOrEmpty(message))
            {
                toast.Show(message);
            }
        }

        private void SubscribeCoins()
        {
            if (_coinsSubscribed || _coins == null)
            {
                return;
            }

            _coins.Changed += HandleCoinsChanged;
            _coinsSubscribed = true;
        }

        private void UnsubscribeCoins()
        {
            if (!_coinsSubscribed)
            {
                return;
            }

            if (_coins != null)
            {
                _coins.Changed -= HandleCoinsChanged;
            }

            _coinsSubscribed = false;
        }

        private static string TitleFor(BoosterType type)
        {
            switch (type)
            {
                case BoosterType.Pull:
                    return "CHUI LỖ";
                case BoosterType.ClearColor:
                    return "XÓA MÀU";
                case BoosterType.Hammer:
                    return "BÚA";
                default:
                    return string.Empty;
            }
        }

        private static string MessageFor(BoosterType type)
        {
            switch (type)
            {
                case BoosterType.Pull:
                    return "Chọn 1 con rắn: nó chui thẳng vào lỗ cùng màu, không cần đường đi.";
                case BoosterType.ClearColor:
                    return "Chạm 1 màu trên tranh: hoàn thành ngay màu đó!";
                case BoosterType.Hammer:
                    return "Chọn 1 vật cản: phá ngay băng, đá hoặc ổ khóa.";
                default:
                    return string.Empty;
            }
        }
    }
}
