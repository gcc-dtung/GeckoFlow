using SnackyGo.Core.Contracts;
using SnackyGo.Core.Foundation;
using SnackyGo.Shared;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace SnackyGo.Features.Lives
{
    /// <summary>
    /// Popup nạp tim (bố cục như popup Khay đầy): xem quảng cáo +1 tim, trả coin nạp đầy, đồng hồ tới lượt hồi kế tiếp.
    /// Cũng là <see cref="ILivesGate"/>: hết tim mà bấm chơi thì mở popup này thay vì vào màn.
    /// </summary>
    public class LivesRefillPopup : PopupView, ILivesGate
    {
        public const string AdsPlacement = "lives";
        private const string FullMessage = "Lives are full!";
        private const string NextLifeFormat = "Next life in {0}";

        [SerializeField] private Button adsButton;
        [SerializeField] private Button coinButton;
        [SerializeField] private Button closeButton;
        [SerializeField] private TMP_Text countText;
        [SerializeField] private TMP_Text messageText;
        [SerializeField] private TMP_Text coinCostText;
        [SerializeField] private TMP_Text balanceText;

        private LivesService _lives;
        private ICoinWallet _coins;
        private IAdsService _ads;
        private int _coinCost;
        private float _tick;

        public override bool CloseOnLevelLoad => false;

        /// <summary>GameBootstrap gọi trước Awake / OnEnable / Start.</summary>
        public void Init(LivesService lives, ICoinWallet coins, IAdsService ads, int coinCost)
        {
            _lives = lives;
            _coins = coins;
            _ads = ads;
            _coinCost = Mathf.Max(0, coinCost);
        }

        /// <inheritdoc />
        public bool TryPlay()
        {
            if (_lives == null || _lives.CanPlay)
            {
                return true;
            }

            Open();
            return false;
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
                closeButton.onClick.AddListener(Close);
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
                closeButton.onClick.RemoveListener(Close);
            }
        }

        protected override void OnOpened()
        {
            if (coinCostText != null)
            {
                coinCostText.SetText("{0}", _coinCost);
            }

            Refresh();
        }

        private void Update()
        {
            if (!IsOpen)
            {
                return;
            }

            _tick += Time.unscaledDeltaTime;
            if (_tick >= 1f)
            {
                _tick = 0f;
                Refresh();
            }
        }

        private void Refresh()
        {
            if (_lives == null)
            {
                return;
            }

            bool full = _lives.IsFull;
            if (countText != null)
            {
                countText.SetText("{0}", _lives.Current);
            }

            if (messageText != null)
            {
                messageText.SetText(full ? FullMessage : string.Format(NextLifeFormat, LivesService.FormatTime(_lives.SecondsToNext)));
            }

            if (balanceText != null)
            {
                balanceText.SetText("{0}", _coins != null ? _coins.Coins : 0);
            }

            bool adsBusy = _ads != null && _ads.IsShowing;
            if (adsButton != null)
            {
                adsButton.interactable = !full && !adsBusy;
            }

            if (coinButton != null)
            {
                coinButton.interactable = !full && !adsBusy;
            }
        }

        private void OnAds()
        {
            if (!IsOpen || _ads == null || _ads.IsShowing || _lives == null)
            {
                return;
            }

            Refresh();
            _ads.Show(AdsPlacement, ok =>
            {
                if (this == null || !IsOpen)
                {
                    return;
                }

                if (ok)
                {
                    _lives.Add(1);
                    AudioManager.Play(SoundId.Reward);
                }

                Refresh();
            });
        }

        private void OnCoin()
        {
            if (!IsOpen || _lives == null || _lives.IsFull)
            {
                return;
            }

            if (_coins == null || !_coins.TrySpend(_coinCost))
            {
                Debug.Log($"[LivesRefillPopup] Không đủ coin: {(_coins != null ? _coins.Coins : 0)}/{_coinCost}", this);
                return;
            }

            _lives.RefillFull();
            AudioManager.Play(SoundId.Reward);
            Close();
        }
    }
}
