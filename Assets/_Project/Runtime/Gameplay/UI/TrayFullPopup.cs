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
    /// Popup thua do khay đầy (giao diện PawShika <c>MoreTimePopup</c>):
    /// hồi sinh bằng +1 ô khay (<see cref="GameplayController.ContinueAfterTrayFull"/>) qua xem quảng cáo
    /// (<see cref="IAdsService"/>, placement <c>"tray_slot"</c>) hoặc trả coin (<see cref="ICoinWallet.TrySpend"/>).
    /// Nếu không còn ô khóa để mở (<c>canContinue == false</c>) hoặc bấm X đóng thì chuyển sang <see cref="LosePopup"/>.
    /// Cũng dùng cho thua do hết giờ (<see cref="ShowTimeUp"/>): đổi chữ sang "+30s" và hồi sinh bằng
    /// <see cref="GameplayController.ContinueAfterTimeUp"/>.
    /// </summary>
    public class TrayFullPopup : PopupView
    {
        public const int DefaultCoinCost = 100;
        public const string AdsPlacement = "tray_slot";
        private const string SlotBonusLabel = "+1";
        private const string TrayFullTitle = "TRAY FULL!";
        private const string TrayFullMessage = "Unlock 1 more slot?";
        private const string TimeUpTitle = "TIME UP!";
        private const string TimeUpMessage = "Add 30 more seconds?";

        [SerializeField] private Button adsButton;
        [SerializeField] private Button coinButton;
        [SerializeField] private Button closeButton;
        [SerializeField] private TMP_Text coinCostText;
        [SerializeField] private TMP_Text balanceText;
        [SerializeField] private TMP_Text adsLabel;
        [SerializeField] private TMP_Text coinLabel;
        [SerializeField] private TMP_Text titleText;
        [SerializeField] private TMP_Text messageText;

        private ICoinWallet _coins;
        private IAdsService _ads;
        private LosePopup _losePopup;
        private int _coinCost = DefaultCoinCost;
        private GameplayController _controller;
        private bool _timeUp;

        /// <summary>Phát ra ngay khi người chơi hồi sinh thành công (+1 ô khay) bằng quảng cáo hoặc coin.</summary>
        public event Action ContinueUsed;

        /// <summary>GameBootstrap gọi trước Awake / OnEnable / Start.</summary>
        public void Init(ICoinWallet coins, IAdsService ads, LosePopup losePopup, int coinCost = DefaultCoinCost)
        {
            _coins = coins;
            _ads = ads;
            _losePopup = losePopup;
            _coinCost = Mathf.Max(0, coinCost);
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

        /// <summary>Mở popup khay đầy theo trạng thái còn ô khóa trên <paramref name="controller"/>.</summary>
        public void Show(GameplayController controller)
        {
            Show(controller, controller != null && controller.HasLockedTraySlot);
        }

        /// <summary>
        /// Mở popup hồi sinh +1 ô khay; nếu <paramref name="canContinue"/> là <c>false</c> (không còn ô khóa)
        /// thì mở thẳng <see cref="LosePopup"/> thay vì popup này.
        /// </summary>
        public void Show(GameplayController controller, bool canContinue)
        {
            _timeUp = false;
            if (!canContinue)
            {
                _controller = null;
                if (_losePopup != null)
                {
                    _losePopup.Show(controller);
                }

                return;
            }

            _controller = controller;
            Open();
        }

        /// <summary>Mở popup hồi sinh khi hết giờ: +<see cref="GameplayController.ReviveTimeSeconds"/> giây bằng quảng cáo hoặc coin.</summary>
        public void ShowTimeUp(GameplayController controller)
        {
            _timeUp = true;
            _controller = controller;
            Open();
        }

        protected override void OnOpened()
        {
            string bonus = _timeUp ? "+" + GameplayController.ReviveTimeSeconds + "s" : SlotBonusLabel;
            if (titleText != null)
            {
                titleText.SetText(_timeUp ? TimeUpTitle : TrayFullTitle);
            }

            if (messageText != null)
            {
                messageText.SetText(_timeUp ? TimeUpMessage : TrayFullMessage);
            }

            if (coinCostText != null)
            {
                coinCostText.SetText("{0}", _coinCost);
            }

            if (adsLabel != null)
            {
                adsLabel.SetText(bonus);
            }

            if (coinLabel != null)
            {
                coinLabel.SetText(bonus);
            }

            Refresh();
        }

        protected override void OnClosed()
        {
            _controller = null;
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
                    Revive();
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

            if (_coins == null || !_coins.TrySpend(_coinCost))
            {
                int balance = _coins != null ? _coins.Coins : 0;
                Debug.Log($"[TrayFullPopup] Không đủ coin: {balance}/{_coinCost}", this);
                Refresh();
                return;
            }

            Revive();
        }

        private void OnClose()
        {
            if (!IsOpen)
            {
                return;
            }

            GameplayController controller = _controller;
            _controller = null;
            Close();
            if (_losePopup != null)
            {
                _losePopup.Show(controller);
            }
        }

        private void Revive()
        {
            GameplayController controller = _controller;
            _controller = null;
            Close();
            ContinueUsed?.Invoke();
            if (controller == null)
            {
                return;
            }

            if (_timeUp)
            {
                controller.ContinueAfterTimeUp();
            }
            else
            {
                controller.ContinueAfterTrayFull();
            }
        }

        private void SetButtons(bool interactable)
        {
            if (adsButton != null)
            {
                adsButton.interactable = interactable && _ads != null;
            }

            if (coinButton != null)
            {
                int balance = _coins != null ? _coins.Coins : 0;
                coinButton.interactable = interactable && _coins != null && balance >= _coinCost;
            }

            if (closeButton != null)
            {
                closeButton.interactable = interactable;
            }
        }
    }
}
