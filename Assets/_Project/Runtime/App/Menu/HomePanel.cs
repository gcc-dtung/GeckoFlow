using System;
using SnackyGo.Core.Contracts;
using SnackyGo.Features.Economy;
using SnackyGo.Shared;
using UnityEngine;

namespace SnackyGo.Game
{
    /// <summary>
    /// Tab Home của Main Menu (HomePanel.prefab): nút PLAY và thanh coin.
    /// Ghép nhiều feature nên nằm ở Game. <see cref="MainMenuNavigator"/> gọi <see cref="Init"/> của tab,
    /// tab nối tiếp dependency cho view con (<see cref="PlayButtonView"/>, <see cref="CoinHUD"/>).
    /// </summary>
    public class HomePanel : MenuPanel
    {
        [Header("View con (Editor tự điền)")]
        [SerializeField] private PlayButtonView play;
        [SerializeField] private CoinHUD coins;

        /// <summary>MainMenuNavigator / GameBootstrap gọi trước Awake / OnEnable / Start.</summary>
        public void Init(ScreenFlow screens, Func<int> currentLevelNumber, ICoinWallet coinWallet)
        {
            if (play != null)
            {
                play.Init(screens, currentLevelNumber);
            }

            if (coins != null)
            {
                coins.Init(coinWallet);
            }
        }

        /// <summary>Làm mới hiển thị của nút PLAY trên tab Home.</summary>
        public void Refresh()
        {
            if (play != null)
            {
                play.Refresh();
            }
        }

        protected override void OnShown()
        {
            Refresh();
        }

#if UNITY_EDITOR
        protected override void OnValidate()
        {
            base.OnValidate();
            if (play == null)
            {
                play = GetComponentInChildren<PlayButtonView>(true);
            }

            if (coins == null)
            {
                coins = GetComponentInChildren<CoinHUD>(true);
            }
        }
#endif
    }
}
