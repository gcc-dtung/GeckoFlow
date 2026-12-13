using System;
using System.Collections.Generic;
using DG.Tweening;
using SnackyGo.Core.Contracts;
using SnackyGo.Core.Foundation;
using SnackyGo.Shared;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace SnackyGo.Features.Gameplay
{
    /// <summary>
    /// Popup thắng màn theo giao diện PawShika:
    /// ảnh tiêu đề theo số sao (0..3: Well done / Nice / Great / Perfect), 3 sao đập xuống theo <see cref="StarRules"/>,
    /// huy hiệu + tia sáng xoay + glow, confetti (<see cref="UIConfetti"/>), hàng thưởng "+N", nút Next và nút Double (x2 quảng cáo).
    /// Coin thắng gốc đã được <c>WinCoinReward</c> cộng qua <see cref="LevelCompletedEvent"/>; nút x2 xem quảng cáo sẽ cộng thêm
    /// đúng một lần số coin thắng màn đó vào <see cref="ICoinWallet"/>.
    /// </summary>
    public class WinPopup : PopupView
    {
        public const string DoubleAdsPlacement = "win_x2";

        [Header("Thành phần")]
        [Tooltip("Ảnh tiêu đề theo số sao: 0 = Well done, 1 = Nice, 2 = Great, 3 = Perfect")]
        [SerializeField] private Image[] titleImages = new Image[4];
        [Tooltip("Sao vàng 1..3 (sao xám bóng bên dưới là ảnh tĩnh)")]
        [SerializeField] private Image[] stars = new Image[StarRules.MaxStars];
        [SerializeField] private RectTransform medallion;
        [Tooltip("Ảnh tranh vừa ráp xong trong huy chương (có thể trống)")]
        [SerializeField] private RawImage pictureImage;
        [SerializeField] private RectTransform rays;
        [SerializeField] private RectTransform glow;
        [SerializeField] private RectTransform coinPill;
        [SerializeField] private RectTransform coinIcon;      // đích coin bay tới
        [SerializeField] private TMP_Text coinText;
        [SerializeField] private Button nextButton;
        [SerializeField] private Button doubleButton;
        [Tooltip("Hàng \"đống coin + số\" dưới huy hiệu: coin nhận được (nảy khi x2), coin bay đi từ đây")]
        [SerializeField] private RectTransform rewardRow;
        [SerializeField] private TMP_Text rewardText;
        [SerializeField] private UIConfetti confetti;
        [SerializeField] private RectTransform flyLayer;
        [SerializeField] private Sprite coinSprite;
        [Tooltip("Coin bay mẫu (con tắt sẵn của flyLayer, Editor dựng)")]
        [SerializeField] private Image coinTemplate;
        [Tooltip("Giây / 1 vòng lật của coin bay (xoay quanh trục Y)")]
        [SerializeField] private float coinSpinPeriod = 0.45f;

        [Header("Thưởng")]
        [SerializeField] private int maxFlyingCoins = 12;
        [Tooltip("Thắng màn tới số này: Next sang màn kế; lớn hơn: về Main Menu (0 = luôn sang màn kế)")]
        [SerializeField] private int menuAfterLevel = 0;

        [Header("x2 nổ / Next vào giữa")]
        [SerializeField] private float doublePopScale = 1.3f;
        [SerializeField] private float doublePopDuration = 0.16f;
        [SerializeField] private float nextSlideDuration = 0.35f;
        [Tooltip("Số coin bay từ nút x2 vào hàng \"+N\"")]
        [SerializeField] private int doubleBurstCoins = 6;

        [Header("Nhịp")]
        [SerializeField] private float raysSpeed = 30f; // độ / giây
        [SerializeField] private float titleDelay = 0.05f;

        [Header("Sao đập xuống")]
        [SerializeField] private float starsDelay = 0.45f;
        [SerializeField] private float starSlamScale = 2.6f;
        [SerializeField] private float starSlamDuration = 0.18f;
        [SerializeField] private float starSlamPunch = 0.25f;
        [SerializeField] private float starSlamInterval = 0.18f;

        private readonly List<Image> _coinPool = new List<Image>();
        private readonly List<Tween> _coinSpins = new List<Tween>();
        private readonly Tween[] _starPunches = new Tween[StarRules.MaxStars];

        private ICoinWallet _coins;
        private IAdsService _ads;
        private IScreenNavigator _screens;
        private int _winCoins = 20;
        private int _winCoinsHard = 40;

        private GameplayController _controller;
        private int _earnedStars;
        private int _baseReward;
        private bool _claimed;
        private bool _doubled;
        private bool _ready; // cho phép bấm: intro xong, không chờ quảng cáo / không đang diễn x2
        private int _shownCoins;
        private int _shownReward;
        private Vector2 _nextPos;
        private bool _hasNextPos;

        private Sequence _intro;
        private Sequence _claim;
        private Sequence _double;
        private Tween _raysSpin;
        private Texture2D _pictureTex;
        private Tween _rewardPunch;
        private Tween _coinPillPunch;

        /// <summary>Hàm thuần ánh xạ số sao (0..3) sang chỉ số ảnh tiêu đề trong <c>titleImages</c>.</summary>
        public static int TitleIndexForStars(int earnedStars)
        {
            return Mathf.Clamp(earnedStars, 0, StarRules.MaxStars);
        }

        /// <summary>Hàm thuần tính số coin thưởng thắng màn (Play-test không thưởng coin).</summary>
        public static int ComputeWinReward(bool isPlayTest, bool isHard, int normalCoins, int hardCoins)
        {
            if (isPlayTest)
            {
                return 0;
            }

            int reward = isHard ? hardCoins : normalCoins;
            return reward > 0 ? reward : 0;
        }

        /// <summary>GameBootstrap gọi trước Awake / OnEnable / Start.</summary>
        public void Init(ICoinWallet coins, IAdsService ads, IScreenNavigator screens, int winCoins, int winCoinsHard)
        {
            _coins = coins;
            _ads = ads;
            _screens = screens;
            _winCoins = Mathf.Max(0, winCoins);
            _winCoinsHard = Mathf.Max(0, winCoinsHard);
        }

        protected override void Awake()
        {
            base.Awake();
            if (nextButton != null)
            {
                _nextPos = ((RectTransform)nextButton.transform).anchoredPosition;
                _hasNextPos = true;
                nextButton.onClick.AddListener(OnNext);
            }

            if (doubleButton != null)
            {
                doubleButton.onClick.AddListener(OnDouble);
            }
        }

        protected override void OnDisable()
        {
            KillAllTweens();
            if (confetti != null)
            {
                confetti.StopRain();
            }

            DeactivateCoinPool();
            base.OnDisable();
        }

        private void OnDestroy()
        {
            KillAllTweens();
            PopupPicture.Set(pictureImage, ref _pictureTex, null, 1f);
            if (nextButton != null)
            {
                nextButton.onClick.RemoveListener(OnNext);
            }

            if (doubleButton != null)
            {
                doubleButton.onClick.RemoveListener(OnDouble);
            }
        }

        /// <summary>Mở popup thắng màn (lấy số sao từ <paramref name="controller"/>).</summary>
        public void Show(GameplayController controller)
        {
            Show(controller, controller != null ? controller.LastWinStars : StarRules.MaxStars);
        }

        /// <summary>Mở popup thắng màn với số sao đạt được <paramref name="earnedStars"/> (0..3).</summary>
        public void Show(GameplayController controller, int earnedStars)
        {
            _controller = controller;
            _earnedStars = Mathf.Clamp(earnedStars, 0, StarRules.MaxStars);
            bool isPlayTest = controller != null && controller.IsPlayTest;
            bool isHard = controller != null && controller.CurrentLevelHard;
            _baseReward = ComputeWinReward(isPlayTest, isHard, _winCoins, _winCoinsHard);
            PopupPicture.Set(pictureImage, ref _pictureTex, controller != null ? controller.CurrentPictureData : null, 1f);
            Open();
        }

        protected override void OnOpened()
        {
            _claimed = false;
            _doubled = false;

            // WinCoinReward đã cộng _baseReward ngay khi LevelCompletedEvent phát ra -> hiển thị số trước cộng để coin bay vào đếm lên.
            int currentBalance = _coins != null ? _coins.Coins : 0;
            _shownCoins = Mathf.Max(0, currentBalance - _baseReward);
            SetCoinText(_shownCoins);
            SetRewardText(_baseReward, pop: false);
            PlayIntro();
        }

        protected override void OnClosed()
        {
            KillAllTweens();
            if (confetti != null)
            {
                confetti.StopRain();
            }

            DeactivateCoinPool();
            _controller = null;
        }

        // ---------- Mở màn ----------

        private void PlayIntro()
        {
            KillAllTweens();
            DeactivateCoinPool();

            Image title = ShowTitle(TitleIndexForStars(_earnedStars));
            SetScale(title != null ? title.rectTransform : null, 0f);
            if (stars != null)
            {
                for (int i = 0; i < stars.Length; i++)
                {
                    if (stars[i] != null)
                    {
                        stars[i].gameObject.SetActive(false);
                        stars[i].rectTransform.localScale = Vector3.one;
                    }
                }
            }

            SetScale(medallion, 0f);
            SetScale(glow, 0f);
            SetScale(rays, 0f);

            bool hasReward = _baseReward > 0;
            bool canDouble = hasReward && _ads != null && _coins != null && doubleButton != null;
            if (rewardRow != null)
            {
                rewardRow.gameObject.SetActive(hasReward);
                SetScale(rewardRow, 0f);
            }

            if (nextButton != null)
            {
                RectTransform nextRect = (RectTransform)nextButton.transform;
                SetScale(nextRect, 0f);
                if (_hasNextPos)
                {
                    nextRect.anchoredPosition = canDouble ? _nextPos : new Vector2(0f, _nextPos.y);
                }
            }

            if (doubleButton != null)
            {
                doubleButton.gameObject.SetActive(canDouble);
                SetScale((RectTransform)doubleButton.transform, 0f);
            }

            _ready = false;

            if (rays != null && raysSpeed > 0f)
            {
                rays.localRotation = Quaternion.identity;
                Tween spin = null;
                spin = rays.DOLocalRotate(new Vector3(0f, 0f, -360f), 360f / raysSpeed, RotateMode.FastBeyond360)
                    .SetEase(Ease.Linear)
                    .SetLoops(-1)
                    .SetUpdate(true)
                    .SetLink(gameObject)
                    .OnKill(() =>
                    {
                        if (_raysSpin == spin)
                        {
                            _raysSpin = null;
                        }
                    });
                _raysSpin = spin;
            }

            Sequence seq = DOTween.Sequence().SetUpdate(true).SetLink(gameObject);
            if (title != null)
            {
                seq.Insert(titleDelay, Pop(title.rectTransform, 0.4f, 1.8f));
            }

            seq.Insert(0.15f, Pop(medallion, 0.45f, 1.6f));
            seq.Insert(0.15f, Pop(glow, 0.6f, 1f));
            seq.Insert(0.2f, Pop(rays, 0.5f, 1.2f));
            seq.InsertCallback(0.2f, () =>
            {
                if (confetti == null)
                {
                    return;
                }

                confetti.Burst();
                confetti.StartRain();
            });

            float buttonsAt = titleDelay + 0.2f;
            if (hasReward)
            {
                seq.Insert(buttonsAt, Pop(rewardRow, 0.3f, 2f));
            }

            if (nextButton != null)
            {
                seq.Insert(buttonsAt, Pop((RectTransform)nextButton.transform, 0.3f, 2f));
            }

            if (canDouble)
            {
                seq.Insert(buttonsAt + 0.1f, Pop((RectTransform)doubleButton.transform, 0.3f, 2f));
            }

            int starCount = stars != null ? Mathf.Min(_earnedStars, stars.Length) : 0;
            float slamFrom = Mathf.Max(starsDelay, buttonsAt + 0.45f);
            for (int i = 0; i < starCount; i++)
            {
                InsertStarSlam(seq, i, slamFrom + (i * starSlamInterval));
            }

            float readyAt = Mathf.Max(buttonsAt + 0.45f, slamFrom + (starCount * starSlamInterval) + starSlamDuration);
            seq.InsertCallback(readyAt + 0.1f, () => _ready = true);
            seq.OnKill(() =>
            {
                if (_intro == seq)
                {
                    _intro = null;
                }
            });
            _intro = seq;
        }

        /// <summary>Bật đúng 1 ảnh tiêu đề theo <paramref name="titleIndex"/>, trả về ảnh đó (null nếu chưa gán).</summary>
        private Image ShowTitle(int titleIndex)
        {
            if (titleImages == null)
            {
                return null;
            }

            Image shown = null;
            for (int i = 0; i < titleImages.Length; i++)
            {
                if (titleImages[i] == null)
                {
                    continue;
                }

                bool on = i == titleIndex;
                titleImages[i].gameObject.SetActive(on);
                if (on)
                {
                    shown = titleImages[i];
                }
            }

            return shown;
        }

        /// <summary>Sao thứ i: hiện to + mờ -> thu về 1 + rõ dần -> chạm thì nảy, phát âm cao dần, rung nhẹ.</summary>
        private void InsertStarSlam(Sequence seq, int index, float at)
        {
            Image star = stars[index];
            if (star == null)
            {
                return;
            }

            RectTransform rt = star.rectTransform;
            seq.InsertCallback(at, () =>
            {
                star.gameObject.SetActive(true);
                rt.localScale = Vector3.one * starSlamScale;
                star.color = new Color(1f, 1f, 1f, 0f);
            });
            seq.Insert(at, rt.DOScale(1f, starSlamDuration).SetEase(Ease.InQuad));
            seq.Insert(at, star.DOFade(1f, starSlamDuration * 0.6f));
            seq.InsertCallback(at + starSlamDuration, () =>
            {
                PunchStar(index, rt);
                AudioManager.PlayPitched(SoundId.StarEarn, 1f + (0.12f * index));
                AudioManager.Vibrate(HapticType.Light);
            });
        }

        private void PunchStar(int index, RectTransform rt)
        {
            if (rt == null || index < 0 || index >= _starPunches.Length)
            {
                return;
            }

            _starPunches[index]?.Kill();
            rt.localScale = Vector3.one;
            Tween punch = null;
            punch = rt.DOPunchScale(Vector3.one * starSlamPunch, 0.25f, 6, 0.6f)
                .SetUpdate(true)
                .SetLink(rt.gameObject)
                .OnKill(() =>
                {
                    if (rt != null)
                    {
                        rt.localScale = Vector3.one;
                    }

                    if (_starPunches[index] == punch)
                    {
                        _starPunches[index] = null;
                    }
                });
            _starPunches[index] = punch;
        }

        // ---------- Nhận thưởng & x2 ----------

        private void SetRewardText(int amount, bool pop, float punch = 0.25f)
        {
            _shownReward = amount;
            if (rewardText != null)
            {
                rewardText.SetText("+{0}", amount);
            }

            if (!pop || rewardRow == null)
            {
                return;
            }

            _rewardPunch?.Kill();
            rewardRow.localScale = Vector3.one;
            Tween tween = null;
            tween = rewardRow.DOPunchScale(Vector3.one * punch, 0.3f, 6, 0.6f)
                .SetUpdate(true)
                .SetLink(rewardRow.gameObject)
                .OnKill(() =>
                {
                    if (rewardRow != null)
                    {
                        rewardRow.localScale = Vector3.one;
                    }

                    if (_rewardPunch == tween)
                    {
                        _rewardPunch = null;
                    }
                });
            _rewardPunch = tween;
        }

        private void OnNext()
        {
            if (_ready)
            {
                Claim();
            }
        }

        private void OnDouble()
        {
            if (!_ready || _claimed || _doubled || _baseReward <= 0 || _ads == null || _ads.IsShowing)
            {
                return;
            }

            _ready = false; // chờ quảng cáo: Next cũng chưa nhận
            _ads.Show(DoubleAdsPlacement, ok =>
            {
                if (this == null || !isActiveAndEnabled || !IsOpen)
                {
                    return;
                }

                if (ok)
                {
                    PopDouble();
                }
                else
                {
                    _ready = true;
                }
            });
        }

        /// <summary>
        /// Xem xong quảng cáo x2: cộng thêm đúng một lần <c>_baseReward</c> vào ví, nút x2 nảy to rồi nổ ra coin bay vào hàng "+N"
        /// (số nhân đôi), nút x2 biến mất và nút Next trượt vào giữa.
        /// </summary>
        private void PopDouble()
        {
            _doubled = true;
            _coins?.Add(_baseReward);
            AudioManager.Play(SoundId.Reward);

            int doubled = _baseReward * 2;
            RectTransform rt = doubleButton != null ? (RectTransform)doubleButton.transform : null;

            _double?.Kill();
            Sequence seq = DOTween.Sequence().SetUpdate(true).SetLink(gameObject);

            if (rt != null)
            {
                seq.Insert(0f, rt.DOScale(doublePopScale, doublePopDuration).SetEase(Ease.OutQuad));
                seq.Insert(doublePopDuration, rt.DOScale(0f, 0.12f).SetEase(Ease.InBack));
                seq.InsertCallback(doublePopDuration, () => AudioManager.Vibrate(HapticType.Light));
                seq.InsertCallback(doublePopDuration + 0.12f, () =>
                {
                    if (doubleButton != null)
                    {
                        doubleButton.gameObject.SetActive(false);
                    }
                });
            }

            Vector3 startPos = rt != null ? rt.position : transform.position;
            Vector3 targetPos = rewardRow != null ? rewardRow.position : startPos;
            int from = _shownReward;
            int count = Mathf.Max(1, doubleBurstCoins);
            float last = InsertCoinFlight(seq, startPos, targetPos, count, doublePopDuration, i =>
            {
                bool final = i == count - 1;
                SetRewardText(from + Mathf.RoundToInt((doubled - from) * (i + 1f) / count), pop: true, final ? 0.45f : 0.15f);
                AudioManager.Play(SoundId.Coin);
                AudioManager.Vibrate(HapticType.Coin);
            });
            seq.InsertCallback(last, () => SetRewardText(doubled, pop: false));

            float slideAt = doublePopDuration + 0.05f;
            if (nextButton != null)
            {
                RectTransform nextRect = (RectTransform)nextButton.transform;
                seq.Insert(slideAt, nextRect.DOAnchorPosX(0f, nextSlideDuration).SetEase(Ease.OutBack));
            }

            seq.InsertCallback(Mathf.Max(last, slideAt + nextSlideDuration), () => _ready = true);
            seq.OnKill(() =>
            {
                if (_double == seq)
                {
                    _double = null;
                }
            });
            _double = seq;
        }

        private void Claim()
        {
            if (_claimed)
            {
                return;
            }

            _claimed = true;
            _ready = false;
            _intro?.Complete();
            _double?.Complete();
            AudioManager.Play(SoundId.Reward);

            int from = _shownCoins;
            int displayReward = _doubled ? _baseReward * 2 : _baseReward;
            int to = _coins != null ? _coins.Coins : from + displayReward;

            _claim?.Kill();
            Sequence seq = DOTween.Sequence().SetUpdate(true).SetLink(gameObject);
            if (medallion != null)
            {
                seq.Insert(0f, medallion.DOScale(0f, 0.3f).SetEase(Ease.InBack));
            }

            if (glow != null)
            {
                seq.Insert(0f, glow.DOScale(0f, 0.3f).SetEase(Ease.InQuad));
            }

            if (rays != null)
            {
                seq.Insert(0f, rays.DOScale(0f, 0.3f).SetEase(Ease.InQuad));
            }

            if (rewardRow != null && rewardRow.gameObject.activeSelf)
            {
                seq.Insert(0.1f, rewardRow.DOScale(0f, 0.3f).SetEase(Ease.InBack));
            }

            if (displayReward > 0)
            {
                Vector3 start = rewardRow != null
                    ? rewardRow.position
                    : medallion != null ? medallion.position : transform.position;
                Vector3 target = coinIcon != null ? coinIcon.position : start;
                int count = Mathf.Clamp(displayReward, 1, Mathf.Max(1, maxFlyingCoins));
                float last = InsertCoinFlight(seq, start, target, count, 0f, i =>
                {
                    SetCoinText(from + Mathf.RoundToInt((to - from) * (i + 1f) / count));
                    AudioManager.Play(SoundId.Coin);
                    AudioManager.Vibrate(HapticType.Coin);
                    PunchCoinPill();
                });
                seq.InsertCallback(last, () => SetCoinText(to));
                seq.AppendInterval(0.35f);
            }
            else
            {
                seq.AppendInterval(0.2f);
            }

            seq.OnComplete(FinishClaim);
            seq.OnKill(() =>
            {
                if (_claim == seq)
                {
                    _claim = null;
                }
            });
            _claim = seq;
        }

        private void FinishClaim()
        {
            GameplayController controller = _controller;
            int completedLevelNumber = controller != null ? controller.CurrentLevelIndex + 1 : 0;
            bool isPlayTest = controller != null && controller.IsPlayTest;
            _controller = null;

            Close();

            if (controller == null)
            {
                return;
            }

            // Tiến trình đã được GameplayController cộng sang màn kế khi thắng; về Menu thì nút PLAY tự nạp màn kế.
            if (!isPlayTest && menuAfterLevel > 0 && completedLevelNumber > menuAfterLevel && _screens != null)
            {
                _screens.ShowMenu();
                return;
            }

            controller.NextLevel();
        }

        private void PunchCoinPill()
        {
            if (coinPill == null)
            {
                return;
            }

            _coinPillPunch?.Kill();
            coinPill.localScale = Vector3.one;
            Tween punch = null;
            punch = coinPill.DOPunchScale(Vector3.one * 0.12f, 0.2f, 6, 0.6f)
                .SetUpdate(true)
                .SetLink(coinPill.gameObject)
                .OnKill(() =>
                {
                    if (coinPill != null)
                    {
                        coinPill.localScale = Vector3.one;
                    }

                    if (_coinPillPunch == punch)
                    {
                        _coinPillPunch = null;
                    }
                });
            _coinPillPunch = punch;
        }

        /// <summary>Thêm vào <paramref name="seq"/>: <paramref name="count"/> đồng coin bung từ start rồi bay tới target.</summary>
        private float InsertCoinFlight(Sequence seq, Vector3 start, Vector3 target, int count, float delay, Action<int> onArrive)
        {
            float last = delay;
            for (int i = 0; i < count; i++)
            {
                Image coin = GetCoin();
                if (coin == null)
                {
                    break;
                }

                RectTransform rt = coin.rectTransform;
                rt.position = start;
                rt.localScale = Vector3.zero;
                Spin(rt);
                Vector2 burst = UnityEngine.Random.insideUnitCircle * 170f;
                int index = i;
                float t0 = delay + 0.12f + (i * 0.04f);

                seq.Insert(t0, rt.DOScale(1f, 0.18f).SetEase(Ease.OutBack));
                seq.Insert(t0, rt.DOMove(start + (Vector3)(burst * transform.lossyScale.x), 0.28f).SetEase(Ease.OutCubic));
                float t1 = t0 + 0.3f + (i * 0.02f);
                seq.Insert(t1, rt.DOMove(target, 0.42f).SetEase(Ease.InCubic));
                seq.Insert(t1 + 0.25f, rt.DOScale(0.6f, 0.17f));
                seq.InsertCallback(t1 + 0.42f, () =>
                {
                    if (coin != null)
                    {
                        coin.gameObject.SetActive(false);
                    }

                    onArrive?.Invoke(index);
                });
                last = Mathf.Max(last, t1 + 0.42f);
            }

            return last;
        }

        /// <summary>Coin lật liên tục quanh trục Y, lệch pha ngẫu nhiên; tự dừng khi coin bị tắt.</summary>
        private void Spin(RectTransform coin)
        {
            if (coinSpinPeriod <= 0f || coin == null)
            {
                return;
            }

            coin.localRotation = Quaternion.Euler(0f, UnityEngine.Random.Range(0f, 180f), 0f);
            Tween spin = null;
            spin = coin.DOLocalRotate(new Vector3(0f, 360f, 0f), coinSpinPeriod, RotateMode.LocalAxisAdd)
                .SetEase(Ease.Linear)
                .SetLoops(-1)
                .SetUpdate(true)
                .SetLink(coin.gameObject, LinkBehaviour.KillOnDisable)
                .OnKill(() => _coinSpins.Remove(spin));
            _coinSpins.Add(spin);
        }

        private Image GetCoin()
        {
            for (int i = 0; i < _coinPool.Count; i++)
            {
                Image existing = _coinPool[i];
                if (existing != null && !existing.gameObject.activeSelf)
                {
                    existing.gameObject.SetActive(true);
                    return existing;
                }
            }

            if (coinTemplate == null)
            {
                return null;
            }

            Image img = Instantiate(coinTemplate, flyLayer != null ? flyLayer : transform);
            img.name = "FlyCoin";
            GameObject go = img.gameObject;
            go.layer = gameObject.layer;
            go.SetActive(true);
            RectTransform rt = img.rectTransform;
            rt.sizeDelta = new Vector2(86f, 86f);
            if (coinSprite != null)
            {
                img.sprite = coinSprite;
            }

            img.preserveAspect = true;
            img.raycastTarget = false;
            _coinPool.Add(img);
            return img;
        }

        // ---------- Tiện ích ----------

        private void SetCoinText(int value)
        {
            _shownCoins = value;
            if (coinText != null)
            {
                coinText.SetText("{0}", value);
            }
        }

        private void KillAllTweens()
        {
            _intro?.Kill();
            _intro = null;
            _claim?.Kill();
            _claim = null;
            _double?.Kill();
            _double = null;
            _raysSpin?.Kill();
            _raysSpin = null;
            _rewardPunch?.Kill();
            _rewardPunch = null;
            _coinPillPunch?.Kill();
            _coinPillPunch = null;

            for (int i = 0; i < _starPunches.Length; i++)
            {
                _starPunches[i]?.Kill();
                _starPunches[i] = null;
            }

            while (_coinSpins.Count > 0)
            {
                int last = _coinSpins.Count - 1;
                Tween spin = _coinSpins[last];
                _coinSpins.RemoveAt(last);
                spin?.Kill();
            }
        }

        private void DeactivateCoinPool()
        {
            for (int i = 0; i < _coinPool.Count; i++)
            {
                if (_coinPool[i] != null)
                {
                    _coinPool[i].gameObject.SetActive(false);
                }
            }
        }

        private static Tween Pop(RectTransform rt, float duration, float overshoot)
        {
            if (rt == null)
            {
                return DOVirtual.DelayedCall(0f, () => { });
            }

            return rt.DOScale(1f, duration).SetEase(Ease.OutBack, overshoot);
        }

        private static void SetScale(RectTransform rt, float scale)
        {
            if (rt != null)
            {
                rt.localScale = Vector3.one * scale;
            }
        }

#if UNITY_EDITOR
        /// <summary>Editor: Dựng sẵn object con mẫu cho coin bay. Chạy 1 lần rồi lưu scene / prefab.</summary>
        [ContextMenu("Dựng sẵn object con")]
        public void EditorBuild()
        {
            coinTemplate = EditorChildren.Child<Image>(flyLayer != null ? flyLayer : transform, "FlyCoinTemplate", false);
            coinTemplate.raycastTarget = false;
        }
#endif
    }
}
