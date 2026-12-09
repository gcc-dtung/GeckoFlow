using DG.Tweening;
using SnackyGo.Core.Contracts;
using SnackyGo.Core.Foundation;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace SnackyGo.Features.Economy
{
    /// <summary>Số coin trên thanh trên của Menu; đổi số thì icon nảy. Bấm (nút "+") -> phát <see cref="ShopOpenRequestedEvent"/>.</summary>
    public class CoinHUD : MonoBehaviour
    {
        [SerializeField] private TMP_Text amountText;
        [SerializeField] private RectTransform icon;
        [SerializeField] private Button button;

        private ICoinWallet _coins;
        private Tween _punch;
        private bool _subscribed;
        private bool _buttonBound;

        /// <summary>GameBootstrap hoặc panel cha gọi để nối ví coin trước OnEnable.</summary>
        public void Init(ICoinWallet coins)
        {
            UnsubscribeWallet();
            _coins = coins;

            if (isActiveAndEnabled)
            {
                SubscribeWallet();
                Refresh();
            }
        }

        private void Awake()
        {
            BindButton();
        }

        private void OnEnable()
        {
            BindButton();
            SubscribeWallet();
            Refresh();
        }

        private void OnDisable()
        {
            UnsubscribeWallet();
            KillPunch();
        }

        private void OnDestroy()
        {
            UnbindButton();
            UnsubscribeWallet();
            KillPunch();
        }

        private void OnClick()
        {
            EventBus<ShopOpenRequestedEvent>.Raise(default);
        }

        private void OnChanged(int coins)
        {
            Refresh();
            if (icon == null || !isActiveAndEnabled)
            {
                return;
            }

            KillPunch();
            icon.localScale = Vector3.one;

            Tween punch = null;
            punch = icon.DOPunchScale(Vector3.one * 0.2f, 0.3f, 6, 0.6f)
                .SetUpdate(true)
                .SetLink(gameObject)
                .OnKill(() =>
                {
                    if (icon != null)
                    {
                        icon.localScale = Vector3.one;
                    }

                    if (_punch == punch)
                    {
                        _punch = null;
                    }
                });
            _punch = punch;
        }

        private void Refresh()
        {
            if (amountText != null)
            {
                amountText.SetText("{0}", _coins != null ? _coins.Coins : 0);
            }
        }

        private void SubscribeWallet()
        {
            if (_subscribed || _coins == null)
            {
                return;
            }

            _coins.Changed += OnChanged;
            _subscribed = true;
        }

        private void UnsubscribeWallet()
        {
            if (!_subscribed || _coins == null)
            {
                return;
            }

            _coins.Changed -= OnChanged;
            _subscribed = false;
        }

        private void BindButton()
        {
            if (_buttonBound || button == null)
            {
                return;
            }

            button.onClick.AddListener(OnClick);
            _buttonBound = true;
        }

        private void UnbindButton()
        {
            if (!_buttonBound || button == null)
            {
                return;
            }

            button.onClick.RemoveListener(OnClick);
            _buttonBound = false;
        }

        private void KillPunch()
        {
            _punch?.Kill();
            _punch = null;
            if (icon != null)
            {
                icon.localScale = Vector3.one;
            }
        }

#if UNITY_EDITOR
        private void OnValidate()
        {
            if (button == null)
            {
                button = GetComponent<Button>();
            }
        }
#endif
    }
}
