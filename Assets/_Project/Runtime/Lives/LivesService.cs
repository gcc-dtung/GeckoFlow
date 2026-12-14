using System;
using SnackyGo.Core.Contracts;
using SnackyGo.Core.Foundation;

namespace SnackyGo.Features.Lives
{
    /// <summary>
    /// Tim ngoài màn chơi: tối đa <see cref="Max"/>, hồi 1 tim sau mỗi <c>refillSeconds</c> theo giờ tin cậy (<see cref="IClock"/>).
    /// Nghe <see cref="LevelFailedEvent"/> để trừ 1 tim. GameBootstrap tạo một instance.
    /// </summary>
    public sealed class LivesService
    {
        private readonly ISaveService _save;
        private readonly IClock _clock;
        private readonly LivesSave _data;
        private readonly LivesModel _model;

        public LivesService(ISaveService save, IClock clock, int max, int refillSeconds)
        {
            _save = save ?? throw new ArgumentNullException(nameof(save));
            _clock = clock;
            _data = save.Get<LivesSave>(LivesSave.Key);
            _model = new LivesModel(max, refillSeconds, _data.lives < 0 ? max : _data.lives, _data.refillStart);
            EventBus<LevelFailedEvent>.Subscribe(OnLevelFailed);
            if (_clock != null)
            {
                _clock.Synced += Refresh;
            }

            Refresh();
        }

        /// <summary>Số tim hoặc đồng hồ hồi đổi.</summary>
        public event Action Changed;

        public int Max => _model.Max;

        public int Current
        {
            get
            {
                Refresh();
                return _model.Lives;
            }
        }

        public bool IsFull => Current >= Max;

        public bool CanPlay => Current > 0;

        public int SecondsToNext
        {
            get
            {
                Refresh();
                return _model.SecondsToNext(Now);
            }
        }

        private long Now => _clock != null ? _clock.UtcNowSeconds : DateTimeOffset.UtcNow.ToUnixTimeSeconds();

        /// <summary>Trừ 1 tim (thua, bỏ màn).</summary>
        public void Consume()
        {
            if (_model.TryConsume(Now))
            {
                Persist();
            }
        }

        /// <summary>Cộng tim (quảng cáo).</summary>
        public void Add(int amount)
        {
            _model.Add(amount, Now);
            Persist();
        }

        /// <summary>Nạp đầy (trả coin).</summary>
        public void RefillFull()
        {
            Add(Max);
        }

        /// <summary>Cheat: đặt thẳng số tim.</summary>
        public void DebugSet(int lives)
        {
            _model.DebugSet(lives, Now);
            Persist();
        }

        /// <summary>Cheat: tua đồng hồ hồi.</summary>
        public void DebugSkip(int seconds)
        {
            _model.DebugSkip(seconds);
            Refresh();
            Changed?.Invoke();
        }

        /// <summary>"mm:ss" hoặc "h:mm:ss".</summary>
        public static string FormatTime(int seconds)
        {
            TimeSpan t = TimeSpan.FromSeconds(Math.Max(0, seconds));
            return t.TotalHours >= 1 ? $"{(int)t.TotalHours}:{t.Minutes:00}:{t.Seconds:00}" : $"{t.Minutes:00}:{t.Seconds:00}";
        }

        private void OnLevelFailed(LevelFailedEvent _)
        {
            Consume();
        }

        private void Refresh()
        {
            if (_model.Refresh(Now))
            {
                Persist();
            }
        }

        private void Persist()
        {
            _data.lives = _model.Lives;
            _data.refillStart = _model.RefillStart;
            _save.MarkDirty();
            Changed?.Invoke();
        }
    }
}
